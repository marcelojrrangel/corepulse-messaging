# E4-02: Retry Filter (Exponencial + Jitter)

**Como** SRE (Felipe) **quero** um filtro `UseRetry` com política exponencial + jitter respeitando categorias de exceção (transient vs poison vs business) **para** tolerar falhas transitórias sem reprocessar mensagens já envenenadas.

- **Épico pai:** E4 — Pipeline de Middleware e Filtros
- **Pontos:** 5
- **Prioridade:** Must
- **depends_on:** E4-01

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Retry filter exponencial com jitter
  Como um SRE
  Quero retry com backoff exponencial + jitter respeitando categorias
  Para que transient seja tolerado e poison não retente

  Scenario: TransientException tenta até MaxAttempts
    Given UseRetry com Exponential(50ms base, 5s cap, MaxAttempts=5) Jitter(0.2)
    And um consumer que lança TransientMessagingException 4 vezes depois success
    When a mensagem é consumida
    Then o handler é invocado 5x (4 falhas + 1 success)
    E a 5ª executou com atraso entre 50ms*2^4 e cap+20%

  Scenario: Poison bypassa retry imediatamente
    Given UseRetry com MaxAttempts=5
    And um consumer que lança PoisonMessageException
    When a mensagem é consumida
    Then o handler é invocado 1x (sem retry)
    E Nack(requeue=false) é invocado
    E a mensagem vai para DLQ (ver E2-04)

  Scenario: BusinessDomainException não retenta por default
    Given UseRetry com MaxAttempts=5
    And um consumer que lança BusinessDomainException
    When a mensagem é consumida
    Then o handler é invocado 1x
    E a mensagem vai para DLQ
    E logs言情 Warning level "Business exception DLQ"

  Scenario: Jitter evita thundering herd
    Given UseRetry Jitter(0.5)
    When 100 mensagens simultâneas falham em transient
    Then os delays de retry variam entre 80-120% do valor base
    E nenhum agrupamento síncrono de re-tentativas

  Scenario: IExceptionClassifier permite customização
    Given um classifier que trata SqlException.Number=1205 como Transient
    When uma SqlException 1205 é lançada em handler
    Then a categoria é TransientMessagingException
    E retry ocorre

  Scenario: Após MaxAttempts → DLQ
    Given MaxAttempts=3 e transient persistente
    When 3 tentativas falham
    Then nack(requeue=false) ao final
    E header x-cp-retry-attempts = 3
    E métrica messaging.retry.count += 3
```

## Tasks técnicas

- [ ] Implementar `RetryFilter : IConsumeFilter` em `Core`
- [ ] Definir `RetryPolicy` (Constant, Exponential, Custom) com builder fluente
- [ ] Implementar jitter default (Random 10-20% do delay)
- [ ] Implementar `IExceptionClassifier` interface + `DefaultExceptionClassifier`
- [ ] Respeitar `PoisonMessageException` (bypass) e `BusinessDomainException` (no-retry)
- [ ] Contabilizar tentativas em `IConsumeContext` extensível (`ConsumeContextExtensions.RetryCount`)
- [ ] Definir header `x-cp-retry-attempts` e métrica `messaging.retry.count` (counter)
- [ ] Polir com `ITestClock` no InMemory para delays determinísticos
- [ ] Testes BDD `RetryExponentialJitter.feature` no InMemory + container

## Definition of Done

- [ ] Spec `RetryExponentialJitter.feature` verde em InMemory
- [ ] Especificação de delays validada (bounds respeitados)
- [ ] Cobertura ≥ 90%
- [ ] Métricas emitidas conforme E7-02
- [ ] CHANGELOG atualizado