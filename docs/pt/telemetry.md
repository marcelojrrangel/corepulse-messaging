# Telemetria

CorePulse fornece instrumentação OpenTelemetry nativa para tracing distribuído e métricas.

## Configuração

```csharp
builder.Services.AddCorePulseTelemetry(options =>
{
    options.OtlpEndpoint = "http://localhost:4317";
    options.PrometheusEndpoint = "/metrics";
});
```

## Spans

| Span | Fonte | Operação |
|------|-------|----------|
| `{destino} publish` | `CorePulse.Messaging` | Publicando um IEvent |
| `{destino} send` | `CorePulse.Messaging` | Enviando um ICommand |
| `{destino} process` | `CorePulse.Messaging` | Consumindo uma mensagem |
| `outbox.dispatch` | `CorePulse.Outbox` | Despachando do outbox |

## Métricas

| Métrica | Tipo | Descrição |
|---------|------|-----------|
| `messaging.produced.count` | Counter | Mensagens produzidas |
| `messaging.consumed.count` | Counter | Mensagens consumidas |
| `messaging.dlq.count` | Counter | Mensagens enviadas para DLQ |
| `messaging.retry.count` | Counter | Tentativas de retry |
| `messaging.duration` | Histogram | Duração do processamento (ms) |
| `cp.outbox.backlog` | UpDownCounter | Tamanho da fila de outbox |
