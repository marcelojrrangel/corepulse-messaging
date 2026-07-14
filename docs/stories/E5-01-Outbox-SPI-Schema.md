# E5-01: IOutboxStorage SPI + Schema cp_outbox_messages

**Como** arquiteto (Ricardo) **quero** definir `IOutboxStorage` como port agnóstico de storage e o schema relacional `cp_outbox_messages` **para** que provedores EF Core e Marten implementem o mesmo contrato transacional sem acoplar Core a um storage concreto (ADR-003).

- **Épico pai:** E5 — Outbox Pattern
- **Pontos:** 5
- **Prioridade:** Must
- **depends_on:** E1-04

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: SPI de Outbox storage
  Como um arquiteto
  Quero port IOutboxStorage e schema padrão
  Para que provedores implementem o mesmo contrato transacional

  Scenario: EnqueueAsync persiste no mesmo IDbTransaction
    Given uma transação aberta no DbContext
    When storage.EnqueueAsync(msg, tx, ct) é invocado
    Then a linha é inserida em cp_outbox_messages
    E o commit da transação publica também a row
    E um rollback remove a row (rollback partiu do chamador)

  Scenario: LeaseAsync retorna batch sem duplicar entre instâncias
    Given 2 instâncias do dispatcher polling
    When ambos chamam LeaseAsync(batchSize=100)
    Then cada um recebe até 100 rows disjuntas
    E nenhuma row aparece em ambos resultados

  Scenario: MarkDispatchedAsync atualiza state e dispatched_at
    Given uma row LeaseAsync'd
    When MarkDispatchedAsync(msg) é invocado
    Then state = 1 (dispatched)
    E dispatched_at = DateTime.UtcNow (tolerância 1s)
    E dispatch_attempts não é alterado neste método

  Scenario: IncrementAttempt registra last_error
    Given uma row lease falhando dispatch
    When IncrementAttemptAsync(msg, "broker timeout") é chamado
    Then dispatch_attempts += 1
    E last_error = "broker timeout"

  Scenario: MarkDead após max_attempts
    Given uma row com dispatch_attempts == max_attempts
    When MarkDeadAsync(msg) é invocado
    Then state = 2 (dead)
    E a row fica imutável para inspecão/replay
    E uma fila de DLQ outbox paralela é populada

  Scenario: PurgeAsync remove rows expiradas
    Given rows com created_at <= DateTime.UtcNow - retention(7d)
    When PurgeAsync(olderThan) é invocado
    Then apenas rows state=1 (dispatched) são removidas
    E rows state=0 ou state=2 permanecem
    E retorna o número de rows removidas
```

## Tasks técnicas

- [ ] Declarar `IOutboxStorage` em Core com `EnqueueAsync`, `LeaseAsync`, `MarkDispatchedAsync`, `IncrementAttemptAsync`, `MarkDeadAsync`, `PurgeAsync`
- [ ] Declarar `OutboxMessage` record (id, message_id, correlation_id, endpoint, type, payload, headers, created_at, dispatched_at, dispatch_attempts, last_error, state, scheduled_for)
- [ ] Declarar `OutboxState` enum (Pending=0, Dispatched=1, Dead=2)
- [ ] Definir schema padrão `cp_outbox_messages` em SQL (Postgres + SqlServer variantes em migrations)
- [ ] Definir indexes `(state, dispatched_at)`, `(message_id)`, `(created_at)`, `(scheduled_for)`
- [ ] Declarar `OutboxOptions` (PollInterval, BatchSize, MaxConcurrency, Retention, MaxAttempts, DbContextType)
- [ ] Documentar ADR-003 no xmldoc
- [ ] Testes unitários com fake storage verificando todos cenários

## Definition of Done

- [ ] Interface compilável em netstandard2.0 (via IDbTransaction)
- [ ] Schema SQL verificado em migrations scripts (separadas por provider)
- [ ] Cobertura ≥ 90%
- [ ] CHANGELOG atualizado