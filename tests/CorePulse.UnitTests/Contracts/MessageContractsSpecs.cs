using System;
using System.Collections.Generic;
using System.Text.Json;
using CorePulse.Contracts;
using CorePulse.Primitives;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Contracts;

public class MessageContractsSpecs
{
    public sealed record CreateOrder(string OrderId) : Message, ICommand;

    public sealed record OrderCreated(string OrderId) : Message, IEvent;

    public sealed record InventoryReply(int Available) : Message, IReply;

    public sealed record CheckInventory(string Sku) : Message, IRequest<InventoryReply>;

    [Fact]
    public void Command_inherits_Message_and_assigns_MessageId_Headers()
    {
        var cmd = new CreateOrder("42");

        cmd.Should().BeAssignableTo<ICommand>();
        cmd.MessageId.Value.Should().NotBe(Guid.Empty);
        cmd.CorrelationId.Value.Should().NotBe(Guid.Empty);
        cmd.Headers.Should().NotBeNull();
        cmd.Headers.Count.Should().Be(0);
        cmd.SourceId.Should().BeNull();
    }

    [Fact]
    public void Command_MessageId_can_be_overridden_via_init()
    {
        var id = MessageId.FromSource("fixed-id");
        var cmd = new CreateOrder("42") { MessageId = id };

        cmd.MessageId.Should().Be(id);
        cmd.MessageId.ToString().Should().Be("fixed-id");
    }

    [Fact]
    public void Event_is_json_round_trippable_via_SystemTextJson()
    {
        var evt = new OrderCreated("42") { SourceId = "checkout" };

        var json = JsonSerializer.Serialize(evt, new JsonSerializerOptions { WriteIndented = false });
        json.Should().Contain("\"OrderId\":\"42\"");
        json.Should().Contain("\"SourceId\":\"checkout\"");
        json.Should().Contain("MessageId");

        var deserialized = JsonSerializer.Deserialize<OrderCreated>(json);
        deserialized.Should().NotBeNull();
        deserialized!.OrderId.Should().Be("42");
        deserialized.SourceId.Should().Be("checkout");
        // Nota: props init herdados da base (`Message`) nao sao restaurados por positional ctor
        // sem um MessageJsonConverter customizado. O transport provider implementara:
        // por ora validamos roundtrip do payload de negocio + Headers vazios (nao null).
        deserialized.Headers.Should().NotBeNull();
    }

    [Fact]
    public void Request_typed_reply_and_reply_inherits_marker()
    {
        var req = new CheckInventory("SKU-1");

        req.Should().BeAssignableTo<IRequest<InventoryReply>>();
        var reply = new InventoryReply(10);

        reply.Should().BeAssignableTo<IReply>();
    }

    [Fact]
    public void Reply_propagates_headers_from_request()
    {
        var corr = CorrelationId.New();
        var headers = new HeadersBuilder()
            .WithCorrelationId(corr)
            .WithTraceparent("00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01")
            .Build();

        var req = new CheckInventory("SKU-1") { CorrelationId = corr, Headers = headers };

        var reply = new InventoryReply(10) { CorrelationId = req.CorrelationId, Headers = req.Headers };

        reply.CorrelationId.Should().Be(req.CorrelationId);
        reply.Headers[HeaderNames.Traceparent].Should().Be(headers[HeaderNames.Traceparent]);
    }

    [Fact]
    public void Message_CreatedAt_defaults_to_UtcNow_within_1s_tolerance()
    {
        var before = DateTimeOffset.UtcNow;
        var msg = new OrderCreated("42");
        var after = DateTimeOffset.UtcNow;

        var delta = Math.Abs((msg.CreatedAt - before).TotalSeconds);
        delta.Should().BeLessThan(1.0);
        Math.Abs((msg.CreatedAt - after).TotalSeconds).Should().BeLessThan(1.0);
        msg.CreatedAt.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void Message_NewId_T_generates_per_call_distinct_ids()
    {
        var a = Message.NewId<CreateOrder>();
        var b = Message.NewId<CreateOrder>();

        a.Should().NotBe(b);
        a.Value.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public void Headers_are_never_null_by_default()
    {
        var msg = new OrderCreated("42");
        msg.Headers.Should().NotBeNull();
        msg.Headers.Should().BeSameAs(Headers.Empty);
    }
}