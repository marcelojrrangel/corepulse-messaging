# E5-04: OutboxDispatcherService (IHostedService) + Retention Cleanup

**Como** SRE (Felipe) **quero** um `OutboxDispatcherService` como `IHostedService` rodando polling loop com `SKIP LOCKED/READPAST` + job paralelo de retention cleanup **para** garantir at-least-once sem perder mensagens em crash entre commit e dispatch.

- **Épico pai:** E5 — Outbox Pattern
- **Pontos:** 8
- **Prioridade:** Must
- **depends_on:** E5-02

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Outbox dispatcher + retention
  Como um SRE
  Quero dispatcher IHostedService + retention cleanup
  Para que outbox seja entregue mesmo após crash

  Scenario: Dispatcher recupera rows pending e publica
    Given outbox com 10 rows state=0
    When OutboxDispatcherService.StartAsync
    Then cada row é lease'd, transport.PublishAsync, MarkDispatched
    E ao final, todas state=1
    E spans outbox.enqueue e outbox.dispatch gerados

  Scenario: Crash entre commit e dispatch - recovery verde
    Given outbox com row persistida
    When o processo é morto antes do MarkDispatched
    Then em restart, o dispatcher re-levanta a row
    E a mensagem é re-publicada (at-least-once)
    E Inbox (ver E6) no consumer dedupe

  Scenario: Dispatcher paralelo respeita MaxConcurrency
    Given outbox com 100 rows e MaxConcurrency=8
    When dispatcher roda
    Then no máximo 8 publicações simultâneas
    E tempo total é inversamente proporcional a MaxConcurrency

  Scenario: Polling interval respeitado quando vazio
    Given outbox vazio
    When o loop completa sem rows
    Then espera PollInterval (250ms default) antes de novo lease
    E CPU não satura (polling adaptativo opcional)

  Scenario: Retention cleanup remove expiradas
    Given outbox com rows dispatched há 8 dias
    When RetentionCleanup job roda (24h default)
    Then rows state=1 com created_at <= UtcNow-7d são removidas
    E rows state=0 e state=2 permanecem
    E retorna count removido

  Scenario: Dispatch_attempts max → MarkDead
    Given uma row onde transport.PublishAsync lança exception sempre
    When dispatch_attempts chega a max_attempts (default 5)
    Then state = 2 (dead)
    E last_error registrado com a última exception
    E métrica outbox.dead.count += 1
    E CLI pode inspecionar/replay (ver E8-01)

  Scenario: Graceful shutdown não perde row leased
    Given dispatcher com 10 rows em flight no ApplicationStopping
    When StopAsync é invocado
    Then aguarda conclusão ou após timeout, libera leases (rollback)
    E rows liberadas voltam a state=0 para nova tentativa
```

## Tasks técnicas

- [ ] Implementar `OutboxDispatcherService : IHostedService` em Core
- [ ] Loop: `LeaseAsync(BatchSize)` → `Parallel.ForEachAsync(batch, MaxConcurrency)` → publish → MarkDispatched/IncrementAttempt
- [ ] Polling adaptativo opcional (PollInterval dobra quando vazio, reset em rows encontradas)
- [ ] Implementar `RetentionCleanupService : IHostedService` (roda diário, chama `storage.PurgeAsync(UtcNow - retention)`)
- [ ] Spans `outbox.lease`, `outbox.dispatch`, `outbox.purge` (colabora E7-01)
- [ ] Métricas `cp.outbox.backlog`, `cp.outbox.dead.count`, `cp.outbox.dispatch.duration`
- [ ] Graceful shutdown via `IHostApplicationLifetime.ApplicationStopping` (libera leases)
- [ ] Configurar `Retry` interno para falhas de DB (sem DLQ em infra indisponível)
- [ ] Testes BDD `OutboxCrashRecovery.feature` em InMemory + `OutboxRetentionCleanup.feature` em Testcontainers

## Definition of Done

- [ ] Spec `OutboxCrashRecovery.feature` verde (kill processo entre commit e dispatch)
- [ ] Multi-instância sem duplicação (deps E5-02)
- [ ] Retention testada em Testcontainers com clock avanço
- [ ] Graceful shutdown não perde rows
- [ ] Cobertura ≥ 80%
- [ ] CHANGELOG atualizado