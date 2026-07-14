# E6-01: IInboxStorage + Schema cp_inbox_messages (Composite Key)

**Como** QA BDD (Beatriz) **quero** o port `IInboxStorage` e schema `cp_inbox_messages` com chave composta `(MessageId, Endpoint[, ConsumerId])` **para** garantir idempotência efetiva (exactly-once-effect) mesmo em pub/sub com múltiplos consumers.

- **Épico pai:** E6 — Inbox/Idempotência
- **Pontos:** 5
- **Prioridade:** Must
- **depends_on:** E1-04

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: SPI de Inbox storage
  Como uma qa engineer
  Quero IInboxStorage com chave composta
  Para que múltiplos consumers sejam idempotentes independentemente

  Scenario: AlreadyHandledAsync retorna false para primeira chegada
    Given inbox vazio
    When AlreadyHandledAsync(MessageId="abc", endpoint="order-created") é consultado
    Then retorna false
    E a row ainda não existe em cp_inbox_messages

  Scenario: MarkHandledAsync persiste chave composta
    Given inbox vazio
    When MarkHandledAsync("abc", "order-created", tx) é invocado
    Then cp_inbox_messages tem row (message_id=abc, endpoint=order-created, consumer_id=NULL)
    E state=0 (received) imediatamente, state=1 (processed) após tx commit

  Scenario: Mesma MessageId em 2 endpoints não colide
    Given inbox com row (abc, "order-created", NULL)
    When AlreadyHandledAsync("abc", "payment-failed") é consultado
    Then retorna false
    E row não bloqueia idempotência do consumer payment-failed

  Scenario: ConsumerId distingue consumers do mesmo tipo em fila compartilhada
    Given inbox com row (abc, "queue-shared", consumer_id="ConsumerA")
    When AlreadyHandledAsync("abc", "queue-shared", "ConsumerB") é consultado
    Then retorna false (consumerB não foi handled)

  Scenario: PurgeAsync remove rows received há mais que retention
    Given rows com received_at <= UtcNow-7d e state=1
    When PurgeAsync(olderThan) é invocado
    Then apenas rows state=1 expiradas são removidas
    E rows state=0 permanecem (ainda em processamento)

  Scenario: Tolerância a crash antes de MarkHandled
    Given mensagem entregue, handler success, mas crash antes de MarkHandledAsync
    When a mensagem é re-entregue (at-least-once)
    Then handler reprocessa
    E handler deve ser idempotente ao nível de efeito (documentado)
    E MarkHandled dessa vez grava corretamente
```

## Tasks técnicas

- [ ] Declarar `IInboxStorage` em Core: `AlreadyHandledAsync`, `MarkHandledAsync`, `PurgeAsync`
- [ ] Declarar `InboxMessage` record (message_id, endpoint, consumer_id, received_at, processed_at, state)
- [ ] Declarar `InboxState` enum (Received=0, Processed=1)
- [ ] Schema `cp_inbox_messages` com PRIMARY KEY (message_id, endpoint, consumer_id) onde consumer_id NULL tratado por COALESCE/default em SqlServer
- [ ] Index `(received_at)` para purge
- [ ] `InboxOptions` (Retention)
- [ ] Documentar ADR-004 (composite key)
- [ ] Testes unitários com fake storage

## Definition of Done

- [ ] Schema compatível em Postgres + SqlServer (NULL handling)
- [ ] Cobertura ≥ 90%
- [ ] CHANGELOG atualizado
- [ ] ADR-004 referenciado