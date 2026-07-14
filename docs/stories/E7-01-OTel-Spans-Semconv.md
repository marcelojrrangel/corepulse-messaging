# E7-01: ActivitySources + Spans SemConv (create/send/receive/process/settle)

**Como** SRE (Felipe) **quero** `ActivitySource` "CorePulse.Messaging" e "CorePulse.Outbox" gerando spans com nomes e atributos semconv OTel mensageria (operations create/publish/send/receive/process/settle) **para** que Jaeger/Tempo mostre traces consistentes sem instrumentação manual do adotante.

- **Épico pai:** E7 — OpenTelemetry Nativo
- **Pontos:** 8
- **Prioridade:** Must
- **depends_on:** E4-01, E5-04

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Spans semconv OpenTelemetry
  Como um SRE
  Quero ActivitySources com semconv de mensageria
  Para que traces sejam consistentes no Jaeger

  Scenario: Span "create" ao publicar com nomeação semconv
    Given um ActivityListener hook no ActivitySource "CorePulse.Messaging"
    When bus.Publish(new OrderCreated()) é invocado
    Then um span é criado
    E span.DisplayName = "order-created create"
    E span traceId é único
    E atributos incluem messaging.system, messaging.destination.name="order-created", messaging.operation.type="publish"

  Scenario: Span "send" para ICommand diferente de "publish"
    Given ActivityListener ativo
    When bus.Send(new CreateOrder()) é invocado
    Then span DisplayName = "create-order send"
    E messaging.operation.type = "send"

  Scenario: Span "receive" no consumer com traceId propagado
    Given uma mensagem publicada com traceparent header
    When o consumer a recebe
    Then span "receive" herda o traceId do producer
    E messaging.message.id presente
    E span é child de "publish"

  Scenario: Span "process" com consumer.name e error em falha
    Given um consumer OrderConsumer
    When o handler executa com falha
    Then span "process" herda traceId
    E messaging.consumer.name = "OrderConsumer"
    E atributo exception.* populado
    E status do span = ERROR

  Scenario: Span "settle" com settlement.kind=ack ou nack
    Given uma mensagem processada com success
    When o channel faz Ack
    Then span "settle" com messaging.settlement.kind="ack"
    E após nack DLQ, messaging.settlement.kind="nack"

  Scenario: Span "outbox.dispatch" linka ao "outbox.enqueue"
    Given uma mensagem no outbox e dispatcher rodando
    When outbox.dispatch ocorre
    Then span outbox.dispatch é gerado em ActivitySource "CorePulse.Outbox"
    E SpanLinks contêm o span de outbox.enqueue
    E traceId propagado do producer para o broker via header traceparent
```

## Tasks técnicas

- [ ] Criar projeto `src/CorePulse.Observability.Telemetry` (net10.0; net8.0)
- [ ] Declarar `ActivitySource` constants: "CorePulse.Messaging", "CorePulse.Outbox", "CorePulse.Inbox"
- [ ] Implementar `TelemetryFilter : IPublishFilter, IConsumeFilter, ISendFilter` que cria spans create/publish/receive/process/settle
- [ ] Aplicar stable semconv mensageria: `messaging.system`, `messaging.destination.name`, `messaging.operation.type`, `messaging.message.id`, `messaging.message.size`, `messaging.consumer.name`, `messaging.settlement.kind`, `messaging.destination.partition.id`
- [ ] Implementar SpanLink entre outbox.enqueue e outbox.dispatch
- [ ] Implementar exception recording padrão (`exception.type`, `exception.message`, `exception.stacktrace`)
- [ ] Expor source names como constantes públicas para adotantes `AddSource(...)`
- [ ] Garantir zero SDK dependency no appl se não habilitado (filtered out)
- [ ] Testes com `ActivityListener` em InMemory verificando atributos

## Definition of Done

- [ ] 100% das operações críticas com spans semconv (verificado por teste gherkin)
- [ ] Stable semconv respeitado (sem nomes experimentais)
- [ ] Cobertura ≥ 80%
- [ ] CHANGELOG atualizado
- [ ] ADR-005 referenciado