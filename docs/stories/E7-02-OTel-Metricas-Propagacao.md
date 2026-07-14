# E7-02: Métricas (Meter) + Propagação W3C traceparent/baggage

**Como** SRE (Felipe) **quero** métricas via `System.Diagnostics.Metrics` (`messaging.duration`, `messaging.produced.count`, `messaging.consumed.count`, `messaging.dlq.count`, `cp.outbox.backlog`, `cp.retry.attempts`) e propagação W3C traceparent/baggage em Headers **para** monitorar via Prometheus/Grafana e sustentar tracing distribuído cross-service.

- **Épico pai:** E7 — OpenTelemetry Nativo
- **Pontos:** 5
- **Prioridade:** Must
- **depends_on:** E7-01

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Métricas e propagação W3C
  Como um SRE
  Quero métricas standard e propagação traceparent/baggage
  Para que Grafana e Jaeger funcionem out-of-the-box

  Scenario: Counter messaging.produced.count incrementado em Publish
    Given um MeterListener no Meter "CorePulse.Messaging"
    When bus.Publish() é chamado
    Then o counter messaging.produced.count += 1
    E atributos incluem messaging.system, messaging.destination.name

  Scenario: Histogram messaging.duration registra latência em ms
    Given uma operação publish com 25ms de latência
    When a operação completa
    Then o histogram messaging.duration registra 25 (unit="ms")
    E atributos messaging.operation.type="publish"

  Scenario: Propagação traceparent no producer→consumer
    Given um producer com traceId="A" e spanId="B"
    When Publish é invocado
    Then o header "traceparent" é setado como "00-A-B-01"
    E o consumer extrai o header e cria span filho
    E traceId do consumer = "A"

  Scenario: Baggage propagado entre services
    Given um producer com baggage["tenant"]="acme"
    When Publish é invocado
    Then o header "baggage" = "tenant=acme"
    E o consumer restaura o Baggage.Current
    E valor Baggage.Current.GetBaggage("tenant") = "acme"

  Scenario: Métrica cp.outbox.backlog é UpDownCounter
    Given 10 mensagens no outbox pending
    When dispatcher entrega 3
    Then cp.outbox.backlog decrementa para 7
    E cp.outbox.dispatch.duration registra a latência de cada dispatch

  Scenario: Métricas expostas via Prometheus endpoint
    Given AddCorePulseTelemetry com prometheus exporter em /metrics
    When /metrics é scraped
    Then o response contém linhas tipo "messaging_produced_count_total{...}" em formato Prometheus
    E o Content-Type é text/plain; version=0.0.4
```

## Tasks técnicas

- [ ] Declarar Meter "CorePulse.Messaging" e "CorePulse.Outbox"
- [ ] Implementar counters: `messaging.produced.count`, `messaging.consumed.count`, `messaging.dlq.count`, `messaging.retry.count`, `cp.outbox.dead.count`
- [ ] Implementar histograms: `messaging.duration`, `cp.outbox.dispatch.duration`
- [ ] Implementar UpDownCounter: `messaging.inflight.count`, `cp.outbox.backlog`
- [ ] Implementar propagação headers `traceparent`, `tracestate`, `baggage` em IPublishContext e ISendContext
- [ ] Implementar extração no DeliveredMessage → IConsumeContext.Headers
- [ ] Implementar exporter Prometheus opcional (via OTel SDK AddPrometheusExporter)
- [ ] Testes com MeterListener verificando cada métrica
- [ ] Teste E2E de scrape Prometheus em Hello World

## Definition of Done

- [ ] Testes demonstram todas métricas listadas emitidas
- [ ] Propagação traceparent funcionando producer→consumer em InMemory e RabbitMQ
- [ ] Endpoint Prometheus compatível com formato upstream
- [ ] Cobertura ≥ 80%
- [ ] NFR-08, NFR-09 atendidos
- [ ] CHANGELOG atualizado