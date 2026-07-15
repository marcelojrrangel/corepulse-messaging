# Telemetry

CorePulse provides native OpenTelemetry instrumentation for distributed tracing and metrics.

## Setup

```csharp
builder.Services.AddCorePulseTelemetry(options =>
{
    options.OtlpEndpoint = "http://localhost:4317";
    options.PrometheusEndpoint = "/metrics";
});
```

## Traces

| Span | Source | Operation |
|------|--------|-----------|
| `{destination} publish` | `CorePulse.Messaging` | Publishing an IEvent |
| `{destination} send` | `CorePulse.Messaging` | Sending an ICommand |
| `{destination} process` | `CorePulse.Messaging` | Consuming a message |
| `outbox.dispatch` | `CorePulse.Outbox` | Dispatching from outbox |

## Metrics

| Metric | Type | Description |
|--------|------|-------------|
| `messaging.produced.count` | Counter | Messages produced |
| `messaging.consumed.count` | Counter | Messages consumed |
| `messaging.dlq.count` | Counter | Messages sent to DLQ |
| `messaging.retry.count` | Counter | Retry attempts |
| `messaging.duration` | Histogram | Processing duration (ms) |
| `messaging.inflight.count` | UpDownCounter | Concurrent in-flight messages |
| `cp.outbox.dead.count` | Counter | Outbox messages marked dead |
| `cp.outbox.backlog` | UpDownCounter | Outbox backlog size |
| `cp.outbox.dispatch.duration` | Histogram | Outbox dispatch duration (ms) |

## Propagation

CorePulse supports W3C Trace Context propagation:

- **traceparent** — injected in publish/send, extracted in consume
- **tracestate** — propagated when present
- **baggage** — propagated via W3C Baggage format
