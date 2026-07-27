using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Primitives;
using CorePulse.Transports;

namespace CorePulse.UnitTests.Helpers;

public sealed class TestConsumeContext<T> : IConsumeContext<T> where T : Message
{
    private Headers _headers;

    public TestConsumeContext(T message, string? endpointName = null)
    {
        Message = message;
        _headers = message.Headers;
        Endpoint = new EndpointSpec { Name = endpointName ?? "test-endpoint" };
        MessageId = message.MessageId;
        CorrelationId = message.CorrelationId;
    }

    public T Message { get; }
    public DateTimeOffset ReceiveTimestamp { get; set; } = DateTimeOffset.UtcNow;
    public int DeliveryAttempt { get; set; }
    public int RedeliveryCount { get; set; }
    public bool IsSettled { get; private set; }
    public EndpointSpec Endpoint { get; set; }
    public MessageId MessageId { get; }
    public CorrelationId CorrelationId { get; }
    public Headers Headers => _headers;
    public CancellationToken CancellationToken { get; set; }

    public void Acknowledge() => IsSettled = true;
    public void Negate(string reason) { }
    public void Fault(Exception exception) { }

    public void SetHeader(string key, string value)
    {
        var b = new HeadersBuilder();
        foreach (var kv in _headers)
            if (!string.Equals(kv.Key, key, StringComparison.Ordinal))
                b.Add(kv.Key, kv.Value);
        _headers = b.Add(key, value).Build();
    }
}
