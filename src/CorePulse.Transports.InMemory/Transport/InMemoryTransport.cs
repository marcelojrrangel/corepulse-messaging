using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Diagnostics;
using CorePulse.Events;
using CorePulse.Primitives;
using CorePulse.Serialization;
using CorePulse.Transports;
using MessageHeaders = CorePulse.Primitives.Headers;

namespace CorePulse.Transports.InMemory
{
    /// <summary>
    /// Implementação InMemory de <see cref="ITransport"/>. Crítico para testes determinísticos:
    /// usa <see cref="ITestClock"/> em vez de Task.Delay; suporta fault injection
    /// e DLQ virtual por endpoint.
    /// </summary>
    public sealed class InMemoryTransport : ITransport
    {
        public string Name => "in-memory";
        public ITransportCapabilities Capabilities { get; } = new InMemoryCapabilities();

        private readonly InMemoryOptions _options;
        private readonly ITestClock _clock;
        internal readonly ISerializer _serializer;
        private readonly ConcurrentDictionary<string, InMemoryQueue> _queues = new ConcurrentDictionary<string, InMemoryQueue>(StringComparer.Ordinal);
        private readonly List<IFaultInjector> _faults = new List<IFaultInjector>();
        private int _deliveryTagSeq;

        /// <summary>Constrói um transporte InMemory.</summary>
        public InMemoryTransport(ISerializer serializer, InMemoryOptions? options = null, ITestClock? clock = null)
        {
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            _options = options ?? new InMemoryOptions();
            _clock = clock ?? SystemClock.Instance;
        }

        public Task StartAsync(CancellationToken cancellationToken = default) { return Task.CompletedTask; }
        public Task StopAsync(CancellationToken cancellationToken = default) { return Task.CompletedTask; }

        public Task<IProducer> CreateProducerAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IProducer>(new InMemoryProducer(this));
        }

        public Task<IConsumerChannel> CreateConsumerAsync(EndpointSpec endpoint, CancellationToken cancellationToken = default)
        {
            var queue = GetOrAddQueue(endpoint);
            var channel = new InMemoryConsumerChannel(endpoint, queue, _options, _faults, _clock);
            return Task.FromResult<IConsumerChannel>(channel);
        }

        /// <summary>Entrega UMA mensagem pendente do endpoint ao handler do canal (helper de TestHarness).</summary>
        public async Task DeliverOneAsync(IConsumerChannel channel, CancellationToken cancellationToken = default)
        {
            if (channel is InMemoryConsumerChannel mem) await mem.DeliverOnceAsync(cancellationToken);
        }

        public Task<ITopologyPlanner> CreateTopologyPlannerAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult<ITopologyPlanner>(new InMemoryTopologyPlanner(this));
        }

        public void AddFault(IFaultInjector fault)
        {
            if (fault is null) throw new ArgumentNullException(nameof(fault));
            _faults.Add(fault);
        }

        internal ITestClock Clock => _clock;
        internal InMemoryOptions Options => _options;

        internal InMemoryQueue GetOrAddQueue(EndpointSpec endpoint)
            => _queues.GetOrAdd(endpoint.Name, _ => new InMemoryQueue(endpoint));

        internal InMemoryQueue? GetQueue(string name)
            => _queues.TryGetValue(name, out var q) ? q : null;

        internal IReadOnlyDictionary<string, InMemoryQueue> QueuesSnapshot
            => new Dictionary<string, InMemoryQueue>(_queues, StringComparer.Ordinal);

        internal void Deliver(EndpointSpec destination, DeliveredMessage msg)
            => GetOrAddQueue(destination).Enqueue(msg);

        internal DeliveryTag NextDeliveryTag()
        {
            var seq = Interlocked.Increment(ref _deliveryTagSeq);
            return new DeliveryTag($"imem-{seq}", seq);
        }

        internal Exception? CheckFault(EndpointSpec endpoint, Type messageType)
        {
            foreach (var f in _faults)
            {
                var ex = f.GetException(endpoint, messageType);
                if (ex is not null) return ex;
            }
            return null;
        }

        internal static string DlqName(EndpointSpec endpoint) => $"{endpoint.Name}_error";
    }

    internal sealed class InMemoryCapabilities : TransportCapabilities
    {
        public override bool SupportsPublisherConfirms => true;
        public override bool SupportsDeferredDelivery => true; // virtual scheduler
        public override bool SupportsPubSub => true;
        public override long MaxMessageSizeBytes => 16 * 1024 * 1024;
    }

    internal sealed class InMemoryProducer : IProducer
    {
        private readonly InMemoryTransport _transport;

        public InMemoryProducer(InMemoryTransport transport) { _transport = transport; }

        public Task<DeliveryReceipt> PublishAsync<TEvent>(IPublishContext<TEvent> context, CancellationToken cancellationToken) where TEvent : Message, IEvent
        {
            var endpoint = context.Destination ?? context.Endpoint;
            var tag = _transport.NextDeliveryTag();
            var body = _transport._serializer.Serialize(context.Message);
            var delivered = new DeliveredMessage(body, context.Headers, tag, endpoint, redeliveryCount: 0);
            _transport.Deliver(endpoint, delivered);
            return Task.FromResult(new DeliveryReceipt(tag, confirmed: true));
        }

        public Task<DeliveryReceipt> SendAsync<TCommand>(ISendContext<TCommand> context, CancellationToken cancellationToken) where TCommand : Message, ICommand
        {
            var endpoint = context.Destination ?? context.Endpoint;
            var tag = _transport.NextDeliveryTag();
            var body = _transport._serializer.Serialize(context.Message);
            var delivered = new DeliveredMessage(body, context.Headers, tag, endpoint, redeliveryCount: 0);
            _transport.Deliver(endpoint, delivered);
            return Task.FromResult(new DeliveryReceipt(tag, confirmed: true));
        }

        public Task<DeliveryReceipt> PublishRawAsync(Type messageType, byte[] payload, Headers headers, EndpointSpec destination, CancellationToken cancellationToken)
        {
            var tag = _transport.NextDeliveryTag();
            var delivered = new DeliveredMessage(payload, headers, tag, destination, redeliveryCount: 0);
            _transport.Deliver(destination, delivered);
            return Task.FromResult(new DeliveryReceipt(tag, confirmed: true));
        }
    }

    internal sealed class InMemoryConsumerChannel : IConsumerChannel
    {
        public EndpointSpec Endpoint { get; }
        public AsyncEvent<DeliveredMessage> OnMessage { get; } = new AsyncEvent<DeliveredMessage>();

        private readonly InMemoryQueue _queue;
        private readonly InMemoryOptions _options;
        private readonly List<IFaultInjector> _faults;
        private readonly ITestClock _clock;
        private readonly HashSet<DeliveryTag> _nackedTags = new();
        private DeliveredMessage? _lastDelivered;
        private int _consumed;

        public InMemoryConsumerChannel(EndpointSpec endpoint, InMemoryQueue queue, InMemoryOptions options, List<IFaultInjector> faults, ITestClock clock)
        {
            Endpoint = endpoint;
            _queue = queue;
            _options = options;
            _faults = faults;
            _clock = clock;
        }

        public int ConsumedCount => Volatile.Read(ref _consumed);

        public Task StartAsync(CancellationToken cancellationToken = default) { return Task.CompletedTask; }
        public Task StopAsync(CancellationToken cancellationToken = default) { return Task.CompletedTask; }

        public Task AcknowledgeAsync(DeliveryTag tag, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task NackAsync(DeliveryTag tag, bool requeue, string? reason = null, CancellationToken cancellationToken = default)
        {
            var msg = _lastDelivered;
            if (msg is null) return Task.CompletedTask;

            lock (_nackedTags)
            {
                if (!_nackedTags.Add(tag))
                    return Task.CompletedTask;
            }

            if (requeue)
            {
                var redelivered = new DeliveredMessage(msg.Body, msg.Headers, msg.Tag, msg.Endpoint,
                    redeliveryCount: msg.RedeliveryCount + 1, receivedAt: _clock.Now);
                _queue.Enqueue(redelivered);
            }
            else
            {
                _queue.MoveToDlq(msg);
            }
            return Task.CompletedTask;
        }

        /// <summary>Entrega UMA mensagem do backlog ao handler (chama OnMessage). Usado pelo host.</summary>
        public async Task DeliverOnceAsync(CancellationToken cancellationToken)
        {
            var msg = _queue.Dequeue();
            if (msg is null) return;
            Interlocked.Increment(ref _consumed);

            // Injeta falha antes de disparar OnMessage (simula transient/poison no transporte).
            var faultEx = FindFault(msg);
            if (faultEx is not null)
            {
                // Aumenta redeliveryCount e reagenda para imediato (requeue).
                var redelivered = new DeliveredMessage(msg.Body, msg.Headers, msg.Tag, msg.Endpoint, redeliveryCount: msg.RedeliveryCount + 1, receivedAt: _clock.Now);
                _queue.Enqueue(redelivered);
                return;
            }

            _lastDelivered = msg;
            await OnMessage.InvokeAsync(msg);
            _lastDelivered = null;
        }

        private Exception? FindFault(DeliveredMessage msg)
        {
            // Sem access direto ao Type — fault injector recebe Endpoint eMessageType inferido via Headers.
            // Na historia E3-01 final resolveremos via mensagemType known; por ora lampar via remaining counter.
            foreach (var f in _faults)
            {
                if (f.RemainingFaults <= 0) continue;
                // use endpoint name e type herdado do body textual.
                var ex = f.GetException(msg.Endpoint, typeof(DeliveredMessage));
                if (ex is not null) return ex;
            }
            return null;
        }

        public ValueTask DisposeAsync() { return default; }
    }

    internal sealed class InMemoryTopologyPlanner : ITopologyPlanner
    {
        private readonly InMemoryTransport _transport;
        private readonly Dictionary<string, EndpointKind> _declared = new Dictionary<string, EndpointKind>(StringComparer.Ordinal);

        public InMemoryTopologyPlanner(InMemoryTransport transport) { _transport = transport; }

        public Task DeclareEndpointAsync(EndpointSpec spec, CancellationToken cancellationToken = default)
        {
            if (_declared.TryGetValue(spec.Name, out var existing) && existing != spec.Kind)
            {
                throw new TopologyConflictException(spec.Name, $"Endpoint '{spec.Name}' já declarado como {existing}, conflita com {spec.Kind}.");
            }
            _declared[spec.Name] = spec.Kind;
            _transport.GetOrAddQueue(spec); // pre-cria queue
            return Task.CompletedTask;
        }

        public Task DeclareDlqAsync(EndpointSpec spec, CancellationToken cancellationToken = default)
        {
            var dlq = new EndpointSpec { Name = InMemoryTransport.DlqName(spec), Kind = EndpointKind.DeadLetter, Persistent = false, Temporary = true };
            _transport.GetOrAddQueue(dlq);
            return Task.CompletedTask;
        }

        public Task DeleteEndpointAsync(EndpointSpec spec, bool includeDlq = true, CancellationToken cancellationToken = default)
        {
            _declared.Remove(spec.Name);
            if (includeDlq)
            {
                _ = _transport.GetQueue($"{spec.Name}_error");
            }
            return Task.CompletedTask;
        }
    }
}