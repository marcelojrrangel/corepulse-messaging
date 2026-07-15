using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Clients;
using CorePulse.Diagnostics;
using CorePulse.Outbox;
using CorePulse.Primitives;
using CorePulse.Serialization;
using CorePulse.Transports;

namespace CorePulse.Bus
{
    public sealed class MessageBus : IMessageBus, IAsyncDisposable
    {
        private readonly ITransport _transport;
        private readonly IMessageIdGenerator _idGenerator;
        private readonly IOutboxStorage? _outboxStorage;
        private readonly ISerializer? _serializer;
        private readonly ConcurrentDictionary<string, EndpointSpec> _endpointCache = new();
        private IProducer? _producer;
        private readonly object _producerLock = new();
        private bool _producerCreated;

        public MessageBus(ITransport transport, IMessageIdGenerator idGenerator, IOutboxStorage? outboxStorage = null, ISerializer? serializer = null)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _idGenerator = idGenerator ?? throw new ArgumentNullException(nameof(idGenerator));
            _outboxStorage = outboxStorage;
            _serializer = serializer;
        }

        public async Task Publish<TEvent>(TEvent message, CancellationToken cancellationToken = default)
            where TEvent : Message, IEvent
        {
            using var activity = CorePulseDiagnostics.Messaging.StartActivity("Publish");
            activity?.SetTag("messaging.operation", "publish");
            activity?.SetTag("messaging.message_type", typeof(TEvent).FullName);

            var context = CreatePublishContext(message);

            if (_outboxStorage is not null && _serializer is not null)
            {
                var outboxMessage = new OutboxMessage(
                    Guid.NewGuid(),
                    context.MessageId.ToString(),
                    context.Destination.Name,
                    typeof(TEvent).FullName ?? typeof(TEvent).Name,
                    _serializer.Serialize(context.Message),
                    DateTimeOffset.UtcNow)
                {
                    CorrelationId = context.CorrelationId.ToString(),
                };
                await _outboxStorage.EnqueueAsync(outboxMessage, transaction: null, cancellationToken);
            }
            else
            {
                var producer = await GetOrCreateProducerAsync(cancellationToken);
                await producer.PublishAsync(context, cancellationToken);
            }
        }

        public async Task Send<TCommand>(TCommand message, CancellationToken cancellationToken = default)
            where TCommand : Message, ICommand
        {
            using var activity = CorePulseDiagnostics.Messaging.StartActivity("Send");
            activity?.SetTag("messaging.operation", "send");
            activity?.SetTag("messaging.message_type", typeof(TCommand).FullName);

            var context = CreateSendContext(message);

            if (_outboxStorage is not null && _serializer is not null)
            {
                var outboxMessage = new OutboxMessage(
                    Guid.NewGuid(),
                    context.MessageId.ToString(),
                    context.Destination.Name,
                    typeof(TCommand).FullName ?? typeof(TCommand).Name,
                    _serializer.Serialize(context.Message),
                    DateTimeOffset.UtcNow)
                {
                    CorrelationId = context.CorrelationId.ToString(),
                };
                await _outboxStorage.EnqueueAsync(outboxMessage, transaction: null, cancellationToken);
            }
            else
            {
                var producer = await GetOrCreateProducerAsync(cancellationToken);
                await producer.SendAsync(context, cancellationToken);
            }
        }

        public IRequestClient<TRequest, TReply> CreateRequestClient<TRequest, TReply>(
            RequestClientOptions? options = null,
            CancellationToken cancellationToken = default)
            where TRequest : Message, IRequest<TReply>
            where TReply : Message, IReply
        {
            throw new NotSupportedException("Request/reply not yet implemented. Track at https://github.com/marcelojrrangel/CorePulse/issues");
        }

        public IRequestClient<TRequest> CreateRequestClient<TRequest>(
            RequestClientOptions? options = null,
            CancellationToken cancellationToken = default)
            where TRequest : Message
        {
            throw new NotSupportedException("Request/reply not yet implemented. Track at https://github.com/marcelojrrangel/CorePulse/issues");
        }

        private async Task<IProducer> GetOrCreateProducerAsync(CancellationToken ct)
        {
            if (_producerCreated)
                return _producer!;

            var producer = await _transport.CreateProducerAsync(ct);

            lock (_producerLock)
            {
                if (!_producerCreated)
                {
                    _producer = producer;
                    _producerCreated = true;
                }
            }

            return _producer!;
        }

        private PublishContext<TEvent> CreatePublishContext<TEvent>(TEvent message)
            where TEvent : Message, IEvent
        {
            var messageId = _idGenerator.Create();
            var correlationId = CorrelationId.New();
            var endpoint = GetOrAddEndpoint(typeof(TEvent), EndpointKind.Event);

            var headers = new HeadersBuilder()
                .WithMessageId(messageId)
                .WithCorrelationId(correlationId)
                .Build();

            return new PublishContext<TEvent>(message, messageId, correlationId, headers, endpoint, endpoint);
        }

        private SendContext<TCommand> CreateSendContext<TCommand>(TCommand message)
            where TCommand : Message, ICommand
        {
            var messageId = _idGenerator.Create();
            var correlationId = CorrelationId.New();
            var endpoint = GetOrAddEndpoint(typeof(TCommand), EndpointKind.Command);

            var headers = new HeadersBuilder()
                .WithMessageId(messageId)
                .WithCorrelationId(correlationId)
                .Build();

            return new SendContext<TCommand>(message, messageId, correlationId, headers, endpoint, endpoint);
        }

        private EndpointSpec GetOrAddEndpoint(Type messageType, EndpointKind kind)
        {
            var name = ToEndpointName(messageType);
            return _endpointCache.GetOrAdd(name, static (_, arg) => new EndpointSpec
            {
                Name = arg.name,
                Kind = arg.kind,
                Persistent = true,
            }, (name, kind));
        }

        private static string ToEndpointName(Type messageType)
        {
            var name = messageType.Name;
            if (name.EndsWith("Event", StringComparison.Ordinal) && name.Length > 5)
                name = name[..^5];
            return ConvertToKebabCase(name);
        }

        private static string ConvertToKebabCase(string pascalCase)
        {
            if (string.IsNullOrEmpty(pascalCase)) return pascalCase;
            return string.Concat(pascalCase.Select((c, i) =>
                i > 0 && char.IsUpper(c)
                    ? "-" + char.ToLowerInvariant(c).ToString()
                    : char.ToLowerInvariant(c).ToString()));
        }

        public async ValueTask DisposeAsync()
        {
            if (_producer is IDisposable d)
                d.Dispose();
            await Task.CompletedTask;
        }

        private sealed class PublishContext<T> : IPublishContext<T>
            where T : Message
        {
            private readonly Dictionary<string, string> _extraHeaders = new();

            public T Message { get; }
            public EndpointSpec Destination { get; }
            public MessageId MessageId { get; }
            public CorrelationId CorrelationId { get; }
            public Headers Headers { get; private set; }
            public EndpointSpec Endpoint { get; }
            public CancellationToken CancellationToken { get; }

            public PublishContext(T message, MessageId messageId, CorrelationId correlationId, Headers headers, EndpointSpec endpoint, EndpointSpec destination)
            {
                Message = message;
                MessageId = messageId;
                CorrelationId = correlationId;
                Endpoint = endpoint;
                Destination = destination;
                Headers = headers;
            }

            public void SetHeader(string key, string value)
            {
                _extraHeaders[key] = value;
                Headers = RebuildHeaders();
            }

            private Headers RebuildHeaders()
            {
                if (_extraHeaders.Count == 0) return Headers;
                var all = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var k in Headers.Keys) all[k] = Headers.GetOrNull(k)!;
                foreach (var (k, v) in _extraHeaders) all[k] = v;
                return Headers.FromDictionary(all);
            }
        }

        private sealed class SendContext<T> : ISendContext<T>
            where T : Message
        {
            private readonly Dictionary<string, string> _extraHeaders = new();

            public T Message { get; }
            public EndpointSpec? ReplyTo { get; set; }
            public EndpointSpec Destination { get; }
            public MessageId MessageId { get; }
            public CorrelationId CorrelationId { get; }
            public Headers Headers { get; private set; }
            public EndpointSpec Endpoint { get; }
            public CancellationToken CancellationToken { get; }

            public SendContext(T message, MessageId messageId, CorrelationId correlationId, Headers headers, EndpointSpec endpoint, EndpointSpec destination)
            {
                Message = message;
                MessageId = messageId;
                CorrelationId = correlationId;
                Endpoint = endpoint;
                Destination = destination;
                Headers = headers;
            }

            public void SetHeader(string key, string value)
            {
                _extraHeaders[key] = value;
                Headers = RebuildHeaders();
            }

            private Headers RebuildHeaders()
            {
                if (_extraHeaders.Count == 0) return Headers;
                var all = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var k in Headers.Keys) all[k] = Headers.GetOrNull(k)!;
                foreach (var (k, v) in _extraHeaders) all[k] = v;
                return Headers.FromDictionary(all);
            }
        }
    }
}
