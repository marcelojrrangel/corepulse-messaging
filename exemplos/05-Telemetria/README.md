# 05 — Telemetria (OpenTelemetry + Jaeger + Prometheus + Dashboard)

Demonstra **tracing distribuído** com Jaeger, **métricas** com Prometheus e **Dashboard** com dados em tempo real.

## O que este exemplo mostra

| Recurso | Como |
|---------|------|
| **OpenTelemetry Tracing** | `AddCorePulseTelemetry()` — spans de publish/consume/settle |
| **Jaeger UI** | Traces visualizados em http://localhost:16686 |
| **Prometheus** | Métricas scrape em /metrics → http://localhost:9090 |
| **Dashboard** | Blazor Server com métricas em tempo real |
| **Logging estruturado** | `AddOpenTelemetry()` no logging → OTLP exporter |

## Como testar

```bash
# Subir tudo (app + RabbitMQ + Jaeger + Prometheus)
docker compose -f exemplos/05-Telemetria/docker-compose.yml up -d

# Enviar pedidos (gera traces)
for i in $(seq 1 5); do
  curl -X POST http://localhost:8080/orders \
    -H "Content-Type: application/json" \
    -d "{\"orderId\":\"$(uuidgen)\",\"customerName\":\"Customer $i\",\"total\":$((i * 10)).99}"
done

# Ver traces no Jaeger
open http://localhost:16686

# Ver métricas no Prometheus
open http://localhost:9090

# Dashboard do CorePulse
open http://localhost:8080/corepulse

# Scrape manual de métricas
curl http://localhost:8080/metrics
```

## Fluxo traceado

```
POST /orders
  → MessageBus.Publish (span: publish)
    → RabbitMQ.Producer.BasicPublish (span: rabbitmq.publish)
  → ConsumerHost.ProcessMessage (span: consume)
    → OrderCreatedConsumer.Consume (span: settle.ack)
```

## Spans gerados pelo CorePulse

| Span | Atributos |
|------|-----------|
| `publish` | messaging.destination.name, messaging.message.id |
| `consume` | messaging.destination.name, messaging.message.id |
| `settle` | messaging.settlement.kind (ack/nack) |
| `retry` | messaging.retry.attempt |
| `dlq` | messaging.dlq.reason |

## CLI

```bash
# Doctor — verifica configuração
dotnet run --project src/CorePulse.Tools.Cli -- doctor

# Info — mostra versão e ambiente
dotnet run --project src/CorePulse.Tools.Cli -- info

# Metrics — exibe métricas do servidor
dotnet run --project src/CorePulse.Tools.Cli -- metrics --url http://localhost:8080
```