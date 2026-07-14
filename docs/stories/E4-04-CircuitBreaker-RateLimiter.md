# E4-04: Circuit Breaker + Rate Limiter (Should)

**Como** SRE (Felipe) **quero** filtros `UseCircuitBreaker` e `UseRateLimiter` opcionais **para** proteger downstream quando falhas consecutivas indicam problema sistêmico, evitando avalanche de tentativas.

- **Épico pai:** E4 — Pipeline de Middleware e Filtros
- **Pontos:** 5
- **Prioridade:** Should
- **depends_on:** E4-02

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Circuit breaker e rate limiter
  Como um SRE
  Quero circuit breaker e rate limiter opcionais
  Para que downstream protegido em cascata de falhas

  Scenario: Circuit breaker abre após Threshold falhas consecutivas
    Given UseCircuitBreaker com Threshold=5, Cooldown=30s
    And 5 falhas consecutivas TransientMessagingException
    When a 6ª mensagem chega
    Then o circuito está Open
    E a mensagem é imediatamente nack(requeue=true)
    E logs Warning "Circuit open"

  Scenario: Half-open após Cooldown permite probe
    Given circuito Open há 31s
    When a próxima mensagem chega
    Then o circuito transita para Half-Open
    E uma única mensagem é permitida
    E se success, circuito vai para Closed
    E se failure, circuito volta para Open com novo Cooldown

  Scenario: Estado do circuito compartilhado entre consumers do mesmo endpoint
    Given dois consumers do endpoint "order-created"
    When um consumer abre o circuito
    Then o outro consumer também enxerga Open
    E estado é mantido em IMetricsState compartilhado via DI (Singleton)

  Scenario: Rate limiter limita throughput a N msg/s
    Given UseRateLimiter com Rate=100 msg/s
    When 200 mensagens chegam em 1s
    Then no máximo 100 são processadas
    E as outras 100 são adiadas via ack/requeue ou enqueue no IRateLimiter
    E métrica cp.ratelimit.throttled += 100

  Scenario: Circuit breaker métricas emitidas
    Given circuito transitando Open → Half-Open → Closed
    When as transições ocorrem
    Then métricas cp.circuitbreaker.state (gauge) e cp.circuitbreaker.open.count são emitidas
```

## Tasks técnicas

- [ ] Implementar `CircuitBreakerFilter : IConsumeFilter` com estados Closed/Open/HalfOpen
- [ ] Implementar `CircuitBreakerOptions` (Threshold, Cooldown, FailureWindow)
- [ ] Estado compartilhado via `ICircuitBreakerState` Singleton em DI (keyed por endpoint)
- [ ] Implementar `RateLimiterFilter : IConsumeFilter` (Token bucket)
- [ ] Definir `RateLimiterOptions` (Rate, Burst, Strategy=Requeue|Defer)
- [ ] Métricas: `cp.circuitbreaker.state` (gauge), `cp.circuitbreaker.open.count`, `cp.ratelimit.throttled`
- [ ] Documentar integração opcional com Polly `IPolicyAdapter`
- [ ] Testes BDD `CircuitBreakerOpenHalfOpen.feature` em InMemory

## Definition of Done

- [ ] Especificação BDD verde em InMemory
- [ ] Estado do breaker verificável via métrica exposta
- [ ] Documentado como Should (não default em pipeline)
- [ ] Cobertura ≥ 80%
- [ ] CHANGELOG atualizado