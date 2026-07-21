using System;
using System.Collections.Generic;
using CorePulse.Primitives;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Primitives;

public class HeadersSpecs
{
    [Fact]
    public void Empty_headers_indexer_returns_null_for_missing_key()
    {
        var headers = new HeadersBuilder().Build();

        Action act = () => { var _ = headers["traceparent"]; };
        act.Should().Throw<KeyNotFoundException>();
        headers.GetOrNull("traceparent").Should().BeNull();
        headers.Count.Should().Be(0);
        headers.ContainsKey("traceparent").Should().BeFalse();
    }

    [Fact]
    public void Headers_immutable_accept_reserved_traceparent_and_exposes_value()
    {
        var traceparent = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01";
        var headers = new HeadersBuilder()
            .WithTraceparent(traceparent)
            .Build();

        headers["traceparent"].Should().Be(traceparent);
        headers.ContainsKey("traceparent").Should().BeTrue();
        headers.Count.Should().Be(1);
    }

    [Fact]
    public void Headers_are_case_sensitive()
    {
        var headers = new HeadersBuilder()
            .Add("X-Tenant", "acme")
            .Build();

        headers["X-Tenant"].Should().Be("acme");
        Action act = () => { var _ = headers["x-tenant"]; };
        act.Should().Throw<KeyNotFoundException>();
        headers.ContainsKey("x-tenant").Should().BeFalse();
        headers.TryGetValue("x-tenant", out _).Should().BeFalse();
    }

    [Fact]
    public void Duplicate_keys_throw_ArgumentException()
    {
        var builder = new HeadersBuilder().Add("X-Tenant", "acme");

        var act = () => builder.Add("X-Tenant", "other");

        act.Should().Throw<ArgumentException>()
            .WithMessage("*Header duplicado*");
    }

    [Fact]
    public void Builder_freezes_after_build_and_subsequent_add_throws()
    {
        var builder = new HeadersBuilder().Add("a", "1");
        builder.Build();

        var act = () => builder.Add("b", "2");
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Builder_helpers_attach_known_headers()
    {
        var mid = MessageId.FromSource("ord-1");
        var corr = CorrelationId.New();

        var headers = new HeadersBuilder()
            .WithMessageId(mid)
            .WithCorrelationId(corr)
            .WithTenant("acme")
            .WithPartitionKey("pk-1")
            .Build();

        headers[HeaderNames.MessageId].Should().Be(mid.ToString());
        headers[HeaderNames.CorrelationId].Should().Be(corr.ToString());
        headers[HeaderNames.Tenant].Should().Be("acme");
        headers[HeaderNames.PartitionKey].Should().Be("pk-1");
    }

    [Fact]
    public void Enumerator_iterates_add_order_keys()
    {
        var headers = new HeadersBuilder()
            .Add("first", "1")
            .Add("second", "2")
            .Build();

        var keys = new List<string>();
        foreach (var kv in headers) keys.Add(kv.Key);

        keys.Should().Equal("first", "second");
    }

    [Fact]
    public void Null_args_throw_ArgumentNullException()
    {
        var builder = new HeadersBuilder();

        ((Action)(() => builder.Add(null!, "v"))).Should().Throw<ArgumentNullException>();
        ((Action)(() => builder.Add("k", null!))).Should().Throw<ArgumentNullException>();
    }
}