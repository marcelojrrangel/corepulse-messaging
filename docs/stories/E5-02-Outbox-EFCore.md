# E5-02: Provedor EF Core (SqlServer + Postgres com SKIP LOCKED/READPAST)

**Como** SRE (Felipe) **quero** provedor `EFCoreOutboxStorage` rodando em SqlServer e Postgres com locking estratégico (`SKIP LOCKED` / `READPAST`) **para** permitir múltiplas instâncias do dispatcher sem duplicação de dispatch.

- **Épico pai:** E5 — Outbox Pattern
- **Pontos:** 8
- **Prioridade:** Must
- **depends_on:** E5-01

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: EF Core Outbox provider
  Como um SRE
  Quero EF Core provider com locking SKIP LOCKED/READPAST
  Para que dispatchers concorrentes não dupliquem

  Scenario: Lease em Postgres usa SKIP LOCKED
    Given um container Postgres via Testcontainers
    And tabela cp_outbox_messages com 100 rows pending
    When 2 instâncias chamam LeaseAsync(batchSize=50) simultaneamente
    Then cada uma recebe 50 rows disjuntas
    E nenhuma row_overlap
    E query SQL contém "FOR UPDATE SKIP LOCKED"

  Scenario: Lease em SqlServer usa READPAST + UPDLOCK
    Given um container SqlServer via Testcontainers
    And tabela cp_outbox_messages com 100 rows pending
    When 2 instâncias chamam LeaseAsync(batchSize=50) simultaneamente
    Then cada uma recebe 50 disjuntas
    E query SQL contém "WITH (UPDLOCK, READPAST)"

  Scenario: Enqueue no mesmo DbContext transacional
    Given um user DbContext abrindo transação para atualizar `Order`
    When outbox.EnqueueAsync(msg, tx) é invocado antes do SaveChanges
    Then o SaveChanges efetiva Order + OutboxMessage atomicamente
    E em rollback, ambas inserções desfeitas

  Scenario: Migration cria schema em ambos providers
    Given migrations SqlServer e Postgres
    When `dotnet ef database update` executa em cada provider
    Then tabela cp_outbox_messages com indexes criada
    E tipos JSONB (Postgres) e NVARCHAR(MAX) (SqlServer) aplicados

  Scenario: Race Multi-instance dispatcher sem duplicate
    Given 2 instâncias dispatcher em containers separados
    When 1000 mensagens são enqueued
    Then cada mensagem é dispatchada exatamente 1 vez
    E Inbox (ver E6) confirma 1000 deliveries únicos
```

## Tasks técnicas

- [ ] Criar projeto `src/CorePulse.Storage.EFCore` (net10.0; net8.0)
- [ ] Implementar `CorePulseDbContext` com DbSet<OutboxMessage> e `ApplyCorePulseOutbox()` extension
- [ ] Implementar `EFCoreOutboxStorage : IOutboxStorage`
- [ ] Implementar `LeaseAsync` Postgres com `FOR UPDATE SKIP LOCKED` via raw SQL (`FromSqlInterpolated`)
- [ ] Implementar `LeaseAsync` SqlServer com `WITH (UPDLOCK, READPAST)` via `FromSqlInterpolated` + provider detection
- [ ] Gerar migrations separadas `Migrations/SqlServer` e `Migrations/Postgres`
- [ ] Implementar `EnqueueAsync` aceitando `IDbTransaction` (transação EF Core em curso)
- [ ] Implementar extensions `AddOutbox<EFCoreOutboxStorage>(Action<OutboxOptions>)` e `UseSqlServer/UseNpgsql`
- [ ] Testes Testcontainers: multi-container dispatcher, race detection

## Definition of Done

- [ ] Migrations aplicáveis em ambos providers sem	Cição manual
- [ ] Testcontainers specs `OutboxMultiInstanceNoDuplication.feature` verdes
- [ ] SKIP LOCKED / READPAST verificado em logs SQL
- [ ] Cobertura ≥ 80%
- [ ] CHANGELOG atualizado