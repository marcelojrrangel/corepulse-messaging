# E6-02: Inbox Filter no Pipeline de Consume (Dedup)

**Como** QA BDD (Beatriz) **quero** um filtro `UseInbox` no pipeline de consume que consulta inbox antes do handler e marca após success **para** que mensagens repetidas (mesmo MessageId) em at-least-once sejam processadas uma única vez (exactly-once-effect).

- **Épico pai:** E6 — Inbox/Idempotência
- **Pontos:** 5
- **Prioridade:** Must
- **depends_on:** E6-01

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Inbox dedup filter
  Como uma qa engineer
  Quero filtro UseInbox no pipeline de consume
  Para que mensagens repetidas sejam processadas 1x

  Scenario: Mensagem publicada 3x → handler chamado 1x
    Given um consumer OrderCreatedConsumer registrado
    And UseInbox no pipeline
    When a mensagem OrderCreated com MessageId "abc-123" é entregue 3x
    Then o handler é chamado exatamente 1x
    E a métrica "messaging.consumed.count" = 1
    E cp_inbox_messages tem 1 row (abc-123, order-created)

  Scenario: Handler falha → Inbox não marca e permite reprocessar
    Given um handler que lança TransientMessagingException 2x depois success
    And UseInbox
    When as 3 tentativas ocorrem (via retry filter)
    Then o handler é chamado 3x (retry normal)
    E APENAS após success, inbox é marcada
    E redeliveries subsequentes do broker encontram inbox e short-circuit

  Scenario: Poison não marca inbox permitindo replay após fix
    Given um handler que lança PoisonMessageException
    And UseInbox
    When a mensagem é entregue
    Then inbox NÃO é marcada
    E a mensagem vai para DLQ
    E após fix, replay (CLI E8-01) reprocessa como se fosse first time

  Scenario: Pub/sub com 2 consumers idempotentes independentes
    Given consumers OrderConsumer e AuditConsumer no mesmo endpoint "order-created"
    And UseInbox
    When a mesma mensagem é entregue para os dois
    Then cada consumer processa 1x
    E inbox tem 2 rows (abc-123, order-created, OrderConsumer) e (abc-123, order-created, AuditConsumer)

  Scenario: Inbox hit gera log info e span event
    Given uma mensagem repetida detectada pela inbox
    When o filtro short-circuit
    Then log Information "Inbox hit, skipping" com scope (MessageId, Endpoint)
    E span process recebe atributo x-cp-inbox-hit=true
```

## Tasks técnicas

- [ ] Implementar `InboxFilter : IConsumeFilter` em Core
- [ ] Ordem default no pipeline: após Telemetry, antes de Retry/Redelivery (ver E4-01))
- [ ] Verificação `AlreadyHandledAsync(MessageId, Endpoint)` antes de chamar next
- [ ] Em hit: short-circuit (não chama next), log Information, span attribute `x-cp-inbox-hit=true`
- [ ] Em success do handler: chamar `MarkHandledAsync(MessageId, Endpoint)` (no mesmo tx se suportado)
- [ ] Em failure: NÃO marcar (permite retry/redelivery)
- [ ] Implementar `EFCoreInboxStorage` no projeto Storage.EFCore (reusar DbContext)
- [ ] Implementar `MartenInboxStorage` no Storage.Marten
- [ ] Extension `AddInbox<TStorage>(Action<InboxOptions>)`
- [ ] Propagar `ConsumerId` (default NULL; definir quando aplicável)
- [ ] Testes BDD `InboxIdempotency.feature` (3x → 1x), `InboxMultiConsumer.feature`

## Definition of Done

- [ ] Specs BDD verdes em InMemory + Testcontainers
- [ ] Exatamente 1 execução demonstrada em stress test (1000 deliveries → 1 call)
- [ ] Cobertura ≥ 90%
- [ ] Documentado "handler deve ser idempotente ao nível de efeito"
- [ ] CHANGELOG atualizado