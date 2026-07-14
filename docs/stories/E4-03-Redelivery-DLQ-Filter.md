# E4-03: Redelivery + DLQ Filter

**Como** SRE (Felipe) **quero** um filtro `UseRedelivery` que agenda re-entrega com delay (Delayed Exchange RabbitMQ / scheduler InMemory) e um filtro `UseDlq` que encaminha para DLQ após esgotar retries **para** diferenciar retry in-memory (transitório) de redelivery (cross-restart) e centralizar a política de poison/DLQ.

- **Épico pai:** E4 — Pipeline de Middleware e Filtros
- **Pontos:** 8
- **Prioridade:** Must
- **depends_on:** E4-02, E2-04

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Redelivery e roteamento DLQ
  Como um SRE
  Quero redelivery agendado e um filtro central de DLQ
  Para que retry cruzando restarts seja distinto de retry in-memory

  Scenario: Redelivery via Delayed Exchange no RabbitMQ
    Given UseRedelivery com delays [10s, 30s, 2min]
    And RabbitMQ transport
    When uma mensagem falha 3x consecutivas no retry in-memory
    Then uma re-entrega é agendada com delay 10s na Delayed Exchange
    E a mensagem recircula com RedeliveryCount=1
    E Inbox ainda reconhece a MessageId (não duplica handler)

  Scenario: Após MaxRedeliveries → DLQ
    Given UseRedelivery delays [10s, 30s, 2min] (3 max)
    When todas falham em cada re-entrega
    Then após a 3ª re-entrega sem success
    E a mensagem é roteada para {queue}_error

  Scenario: Transporte sem SupportsDeferredDelivery fallback para outbox-scheduled
    Given InMemory transport (SupportsDeferredDelivery=true simulado) ou transport incapaz
    When UseRedelivery é invocado
    Then a re-entrega é agendada via IOutboxStorage com ScheduledFor=DateTime.UtcNow+delay
    E o Dispatcher respeita ScheduledFor

  Scenario: UseDlq filtro roteia poison para DLQ
    Given UseDlq filter no pipeline de consume
    When PoisonMessageException é lançada
    Then o filtro captura e roteia para endpoint DLQ
    E não invoca handler novamente

  Scenario: RedeliveryCount exposto no contexto
    Given uma mensagem com 2 redeliveries prévios
    When o handler executa
    Then ctx.RedeliveryCount = 2
    E ctx.Headers["x-cp-redelivery-count"] = "2"
```

## Tasks técnicas

- [ ] Implementar `RedeliveryFilter : IConsumeFilter`
- [ ] Implementar `DlqFilter : IConsumeFilter` que captura poison/exhausted e envia para `{endpoint}_error`
- [ ] Definir `RedeliveryPolicy` com lista de delays customizable
- [ ] Suporte a RabbitMQ Delayed Exchange Plugin (`x-delayed-message`)
- [ ] InMemory redelivery via scheduler do `ITestClock`
- [ ] Integrar com `ITransportCapabilities.SupportsDeferredDelivery` (fallback outbox scheduled)
- [ ] Adicionar `IConsumeContext.RedeliveryCount` + header `x-cp-redelivery-count`
- [ ] Métricas `messaging.redelivery.count`, `messaging.dlq.count`
- [ ] Testes BDD `RedeliveryDelayed.feature`, `PoisonImmediateDlq.feature`

## Definition of Done

- [ ] Specs BDD verdes em InMemory + RabbitMQ (Testcontainers)
- [ ] Categories de erro respeitadas (poison bypass)
- [ ] Cobertura ≥ 80%
- [ ] Métricas conforme E7-02
- [ ] CHANGELOG atualizado