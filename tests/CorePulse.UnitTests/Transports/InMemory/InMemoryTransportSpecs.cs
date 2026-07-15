using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Core.Serialization;
using CorePulse.Diagnostics;
using CorePulse.Events;
using CorePulse.Primitives;
using CorePulse.Serialization;
using CorePulse.Transports;
using CorePulse.Transports.InMemory;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Transports.InMemory;

public sealed record InMemoryEvent(string Payload) : Message, IEvent;

public class InMemoryTransportSpecs
{
    [Fact]
    public async Task Publish_consume_basico_sem_latencia()
    {
        var clock = new VirtualClock();
        var transport = new InMemoryTransport(new SystemTextJsonSerializer(), new InMemoryOptions { Latency = TimeSpan.Zero }, clock);
        await transport.StartAsync();
        var producer = await transport.CreateProducerAsync();
        var endpoint = new EndpointSpec { Name = "orders", Kind = EndpointKind.Event };
        var channel = (InMemoryConsumerChannel)await transport.CreateConsumerAsync(endpoint);

        DeliveredMessage? consumed = null;
        channel.OnMessage.AddHandler(async msg =>
        {
            consumed = msg;
            await channel.AcknowledgeAsync(msg.Tag);
        });

        var evt = new InMemoryEvent("hello");
        var ctx = new SimplePublishCtx<InMemoryEvent>(evt, endpoint);
        await producer.PublishAsync(ctx, CancellationToken.None);

        await channel.DeliverOnceAsync(CancellationToken.None);

        consumed.Should().NotBeNull();
        consumed!.Tag.Value.Should().StartWith("imem-");
        consumed.Endpoint.Name.Should().Be("orders");
    }

    [Fact]
    public async Task VirtualClock_avanca_o_tempo_disparando_agendamentos()
    {
        var clock = new VirtualClock(initial: new DateTimeOffset(2026, 7, 14, 12, 0, 0, TimeSpan.Zero));
        var fired = false;
        clock.Scheduler.ScheduleAfter(TimeSpan.FromSeconds(10), () => fired = true);

        clock.PendingCount.Should().Be(1);
        fired.Should().BeFalse();

        clock.Advance(TimeSpan.FromSeconds(5));
        fired.Should().BeFalse();

        clock.Advance(TimeSpan.FromSeconds(5));
        fired.Should().BeTrue();
        clock.PendingCount.Should().Be(0);
    }

    [Fact]
    public async Task VirtualClock_DelayUntil_completa_apenas_apos_advance()
    {
        var clock = new VirtualClock();
        var t0 = clock.Now;
        var target = t0 + TimeSpan.FromSeconds(30);

        var task = clock.DelayUntil(target);
        task.IsCompleted.Should().BeFalse();

        clock.Advance(TimeSpan.FromSeconds(30));
        task.IsCompleted.Should().BeTrue();
    }

    [Fact]
    public async Task VirtualScheduler_respeita_ordem_de_disparo_por_instante()
    {
        var clock = new VirtualClock(initial: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var fired = new List<string>();
        clock.Scheduler.ScheduleAt(clock.Now + TimeSpan.FromSeconds(10), () => fired.Add("second"));
        clock.Scheduler.ScheduleAt(clock.Now + TimeSpan.FromSeconds(5), () => fired.Add("first"));

        clock.Advance(TimeSpan.FromSeconds(20));

        fired.Should().Equal(new[] { "first", "second" });
    }

    [Fact]
    public async Task Fault_injection_transient_lanca_e_decrementa()
    {
        var clock = new VirtualClock();
        var transport = new InMemoryTransport(new SystemTextJsonSerializer(), clock: clock);
        await transport.StartAsync();
        var producer = await transport.CreateProducerAsync();
        var endpoint = new EndpointSpec { Name = "faults", Kind = EndpointKind.Event };
        var channel = (InMemoryConsumerChannel)await transport.CreateConsumerAsync(endpoint);

        var fault = new TransientThrower(typeof(DeliveredMessage), maxTimes: 2);
        transport.AddFault(fault);

        var evt = new InMemoryEvent("boom");
        var ctx = new SimplePublishCtx<InMemoryEvent>(evt, endpoint);
        await producer.PublishAsync(ctx, CancellationToken.None);

        var before = fault.RemainingFaults;
        before.Should().Be(2);

        await channel.DeliverOnceAsync(CancellationToken.None);
        fault.RemainingFaults.Should().Be(1);
    }

    [Fact]
    public async Task InMemoryQueue_move_para_DLQ()
    {
        var endpoint = new EndpointSpec { Name = "orders", Kind = EndpointKind.Event };
        var queue = new InMemoryQueue(endpoint);
        var msg = new DeliveredMessage(Array.Empty<byte>(), Headers.Empty, new DeliveryTag("t", 1L), endpoint);

        queue.Enqueue(msg);
        queue.BacklogCount.Should().Be(1);

        var dequeued = queue.Dequeue();
        queue.MoveToDlq(dequeued!);

        queue.DlqCount.Should().Be(1);
        queue.BacklogCount.Should().Be(0);
    }

    [Fact]
    public async Task TopologyPlanner_DeclareEndpoint_idempotente_e_DLQ()
    {
        var transport = new InMemoryTransport(new SystemTextJsonSerializer());
        var planner = await transport.CreateTopologyPlannerAsync();
        var endpoint = new EndpointSpec { Name = "orders", Kind = EndpointKind.Event };

        await planner.DeclareEndpointAsync(endpoint);
        var act = async () => await planner.DeclareEndpointAsync(endpoint);
        await act.Should().NotThrowAsync();

        await planner.DeclareDlqAsync(endpoint);

        transport.GetQueue("orders_error").Should().NotBeNull();
    }

    [Fact]
    public async Task TopologyPlanner_conflict_throws()
    {
        var transport = new InMemoryTransport(new SystemTextJsonSerializer());
        var planner = await transport.CreateTopologyPlannerAsync();

        await planner.DeclareEndpointAsync(new EndpointSpec { Name = "orders", Kind = EndpointKind.Event });
        var act = async () => await planner.DeclareEndpointAsync(new EndpointSpec { Name = "orders", Kind = EndpointKind.Command });

        await act.Should().ThrowAsync<TopologyConflictException>();
    }

    private sealed class SimplePublishCtx<T> : IPublishContext<T> where T : Message, IEvent
    {
        public SimplePublishCtx(T message, EndpointSpec dest) { Message = message; Destination = dest; Endpoint = dest; MessageId = message.MessageId; CorrelationId = message.CorrelationId; Headers = message.Headers; }
        public T Message { get; }
        public EndpointSpec Destination { get; }
        public EndpointSpec Endpoint { get; }
        public MessageId MessageId { get; }
        public CorrelationId CorrelationId { get; }
        public Headers Headers { get; private set; }
        public CancellationToken CancellationToken { get; }
        public void SetHeader(string key, string value)
        {
            var b = new HeadersBuilder();
            foreach (var kv in Headers) b.Add(kv.Key, kv.Value);
            Headers = b.Add(key, value).Build();
        }
    }
}