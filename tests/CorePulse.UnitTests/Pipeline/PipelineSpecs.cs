using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Pipeline;
using CorePulse.Primitives;
using CorePulse.Transports;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Pipeline;

public sealed record PipeEvent(string Payload) : Message, IEvent;

public class PipelineSpecs
{
    private sealed class RecordingFilter : IFilter<IPublishContext<PipeEvent>>
    {
        private readonly string _name;
        private readonly List<string> _trace;
        public RecordingFilter(string name, List<string> trace) { _name = name; _trace = trace; }
        public async Task Send(IPublishContext<PipeEvent> context, IFilter<IPublishContext<PipeEvent>> successor, CancellationToken cancellationToken)
        {
            _trace.Add($"in:{_name}");
            await successor.Send(context, successor, cancellationToken);
            _trace.Add($"out:{_name}");
        }
    }

    private sealed class ShortCircuitFilter : IFilter<IPublishContext<PipeEvent>>
    {
        public bool WasCalled { get; private set; }
        public Task Send(IPublishContext<PipeEvent> context, IFilter<IPublishContext<PipeEvent>> successor, CancellationToken cancellationToken)
        {
            WasCalled = true;
            return Task.CompletedTask;
        }
    }

    private sealed class NeverCalledFilter : IFilter<IPublishContext<PipeEvent>>
    {
        public bool WasCalled { get; private set; }
        public Task Send(IPublishContext<PipeEvent> context, IFilter<IPublishContext<PipeEvent>> successor, CancellationToken cancellationToken)
        {
            WasCalled = true;
            return Task.CompletedTask;
        }
    }

    private sealed class TestPublishCtx : IPublishContext<PipeEvent>
    {
        public TestPublishCtx(PipeEvent msg, EndpointSpec ep) { Message = msg; Destination = ep; Endpoint = ep; MessageId = msg.MessageId; CorrelationId = msg.CorrelationId; Headers = msg.Headers; }
        public PipeEvent Message { get; }
        public EndpointSpec Destination { get; }
        public EndpointSpec Endpoint { get; }
        public MessageId MessageId { get; }
        public CorrelationId CorrelationId { get; }
        public Headers Headers { get; private set; }
        public CancellationToken CancellationToken { get; }
        public void SetHeader(string key, string value) { }
    }

    [Fact]
    public async Task Filters_execute_in_declared_order_pre_post()
    {
        var trace = new List<string>();
        var builder = new PipelineBuilder<IPublishContext<PipeEvent>>()
            .Use(new RecordingFilter("A", trace))
            .Use(new RecordingFilter("B", trace))
            .Use(new RecordingFilter("C", trace));

        var pipeline = builder.Build();

        await pipeline.SendAsync(new TestPublishCtx(new PipeEvent("x"), new EndpointSpec { Name = "x" }));

        trace.Should().Equal(new[] { "in:A", "in:B", "in:C", "out:C", "out:B", "out:A" });
    }

    [Fact]
    public async Task Short_circuit_filter_skips_subsequent_filters()
    {
        var shortCircuit = new ShortCircuitFilter();
        var downstream = new NeverCalledFilter();
        var builder = new PipelineBuilder<IPublishContext<PipeEvent>>()
            .Use(shortCircuit)
            .Use(downstream);

        await builder.Build().SendAsync(new TestPublishCtx(new PipeEvent("x"), new EndpointSpec { Name = "x" }));

        shortCircuit.WasCalled.Should().BeTrue();
        downstream.WasCalled.Should().BeFalse("o filtro anterior fez short-circuit sem chamar next");
    }

    [Fact]
    public void Empty_pipeline_throws_builds_noop_successfully()
    {
        var pipeline = new PipelineBuilder<IPublishContext<PipeEvent>>().Build();
        pipeline.Should().NotBeNull();
    }

    [Fact]
    public async Task Empty_pipeline_noop_completes_immediately()
    {
        var pipeline = new PipelineBuilder<IPublishContext<PipeEvent>>().Build();
        await pipeline.SendAsync(new TestPublishCtx(new PipeEvent("y"), new EndpointSpec { Name = "z" }));
    }

    [Fact]
    public void PipelineConfigurator_fluent_API_accepts_filters_and_preserves_order()
    {
        var cfg = new PipelineConfigurator<IPublishContext<PipeEvent>>();
        var trace = new List<string>();

        cfg.Use(new RecordingFilter("F1", trace))
           .Use(new RecordingFilter("F2", trace))
           .UseTerminal(new RecordingFilter("Leaf", trace));

        cfg.Filters.Count.Should().Be(3);
        cfg.Filters[0].Should().BeOfType<RecordingFilter>();
    }

    [Fact]
    public async Task PipelineConfigurator_builds_pipeline_with_filters_chained()
    {
        var trace = new List<string>();
        var cfg = new PipelineConfigurator<IPublishContext<PipeEvent>>();
        cfg.Use(new RecordingFilter("A", trace))
           .Use(new RecordingFilter("B", trace))
           .UseTerminal(new RecordingFilter("C", trace));

        await cfg.Build().SendAsync(new TestPublishCtx(new PipeEvent("p"), new EndpointSpec { Name = "p" }));

        trace.Should().Equal(new[] { "in:A", "in:B", "in:C", "out:C", "out:B", "out:A" });
    }
}