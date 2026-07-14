# E5-03: Provedor Marten (Postgres doc store)

**Como** arquiteto (Ricardo) **quero** provedor `MartenOutboxStorage` sobre Marten/Postgres usando `DocumentSession` **para** que times que adotam Marten como stack persistam outbox/inbox no mesmo commit transacional de eventos.

- **Épico pai:** E5 — Outbox Pattern
- **Pontos:** 5
- **Prioridade:** Should
- **depends_on:** E5-01

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Marten Outbox provider
  Como um arquiteto
  Quero Marten provider para outbox
  Para que times Marten persistam outbox no mesmo commit de eventos

  Scenario: EnqueueAsync no mesmo DocumentSession transactional
    Given um DocumentSession aberto para aggregate Order
    When session.Events.Append(orderId, orderEvent) e outbox.EnqueueAsync(msg, tx) são chamados
    Then SaveChangesAsync efetiva ambos atomicamente
    E em caso de falha, ambos rollback

  Scenario: Lease via SKIP LOCKED na tabela cp.outbox_messages
    Given um container Postgres com schema cp criado
    When LeaseAsync(batchSize=50) é invocado
    Then query SQL contém "FOR UPDATE SKIP LOCKED"
    E rows retornadas são exclusivas entre instâncias

  Scenario: Schema cp criado ao iniciar
    Given primeira inicialização do MartenOutboxStorage
    When ensure schema é invocado
    Then schema "cp" é criado no Postgres
    E tabela cp.outbox_messages com indexes existe

  Scenario: Handler Marten integration
    Given um consumer OrderConsumer using DocumentSession
    When Consume(ctx) chama session.Events.Append e outbox.EnqueueAsync
    Then o commit é transacional (mesma NpgsqlConnection)
```

## Tasks técnicas

- [ ] Criar projeto `src/CorePulse.Storage.Marten` (net10.0; net8.0)
- [ ] Adicionar dep `Marten` 7.x
- [ ] Implementar `MartenOutboxStorage : IOutboxStorage`
- [ ] Mapear `OutboxMessage` como documento JSONB em schema `cp`
- [ ] Implementar lease via raw SQL sobre a tabela cp.outbox_messages (`FOR UPDATE SKIP LOCKED`)
- [ ] Integrar `IDocumentSession` para transações compartilhadas com eventos
- [ ] Implementar schema bootstrap no startup
- [ ] Extension `AddOutbox<MartenOutboxStorage>()`
- [ ] Testes Testcontainers Postgres

## Definition of Done

- [ ] Transação compartilhada com eventos validada
- [ ] Schema cp criado automaticamente
- [ ] Cobertura ≥ 80%
- [ ] Documentar trade-offs doc vs tabela relacional
- [ ] CHANGELOG atualizado