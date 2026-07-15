---
_layout: landing
---

# CorePulse

**CorePulse** is an open-source .NET messaging framework with transport-agnostic design, Outbox/Inbox patterns, native OpenTelemetry, CLI tools, and a Blazor dashboard.

| Feature | Status |
|---------|--------|
| Transports | RabbitMQ, InMemory |
| Outbox Storage | EF Core (Postgres/SqlServer), Marten |
| Inbox | EF Core with idempotency |
| Pipeline | Retry, Circuit Breaker, Rate Limiter, Redelivery, DLQ |
| Telemetry | OpenTelemetry spans, metrics (Prometheus/OTLP), W3C traceparent/baggage |
| CLI | `dotnet corepulse` — doctor, metrics, outbox, new consumer/producer |
| Dashboard | Blazor RCL — timeline, outbox backlog, DLQ, metrics |

## Quick Links

- [Getting Started (EN)](/en/quickstart.html)
- [Começando (PT-BR)](/pt/quickstart.html)
- [API Reference](/api/)
