# E2-03: RabbitMQ Consumer (Prefetch, Ack/Nack, Reconexão)

**Como** SRE (Felipe) **quero** um consumer RabbitMQ com prefetch controlado, ack/nack correto e reconexão automática **para** sustentar throughput alto (≥5000 msg/s) sem perder mensagens em falhas transitórias.

- **Épico pai:** E2 — Transporte RabbitMQ
- **Pontos:** 8
- **Prioridade:** Must
- **depends_on:** E2-02

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Consumer RabbitMQ robusto
  Como um SRE
  Quero consumer pool com prefetch, ack/nack e reconexão
  Para que o throughput seja estável em falhas transitórias

  Scenario: Consumer com prefetch=64 sustenta throughput alto
    Given um consumer pool com MaxConcurrentConsumers=8 e PrefetchCount=64
    When 5000 mensagens OrderCreated são publicadas
    Then todas são consumidas em P95 < 20ms por mensagem
    E nenhuma mensagem é perdida

  Scenario: Handler success → BasicAck
    Given um consumer com IConsumer<OrderCreated> que retorna Task.CompletedTask
    When uma mensagem é entregue
    Then o handler é invocado
    And o channel invoca BasicAck(deliveryTag) ao final

  Scenario: Handler lança BusinessDomainException → BasicNack(requeue=false)
    Given um consumer que lança BusinessDomainException sempre
    When a mensagem é entregue
    Then após esgotar retries do pipeline, BasicNack(requeue=false) é invocado
    E a mensagem é roteada para a DLX (ver E2-04)

  Scenario: Crash do canal dispara reconexão automática
    Given um consumer ativo
    When o canal é fechado abruptamente (simulação de queda)
    Then AutomaticRecovery reconecta em até 5s
    E a topologia é redeclarada
    E consumo recomeça sem mensagens perdidas (redelivered by broker)

  Scenario: Graceful drain em shutdown
    Given um consumer com 10 mensagens inflight
    When ApplicationStopping é sinalizado
    Then o host aguarda até 30s pela conclusão
    E após timeout, mensagens restantes recebem Nack(requeue=true)

  Scenario: Prefetch bounded evita OOM
    Given um consumer com PrefetchCount=10
    When produtor envia 1000 msg em rajada
    Then o canal nunca prefetech mais que 10 simultâneas
    E memória do host permanece < 100MB adicional
```

## Tasks técnicas

- [ ] Implementar `RabbitMqConsumerChannel : IConsumerChannel` com `EventingBasicConsumer`
- [ ] Implementar `ConsumerPool` controlando `MaxConcurrentConsumers` (default `Environment.ProcessorCount * 2`)
- [ ] Implementar `PrefetchCount` configurável (default 64)
- [ ] Implementar `BasicAck` após handler success + inbox gravado (coordena com E6-02)
- [ ] Implementar `BasicNack(requeue=false)` em poison (após pipeline ExhaustedRetries)
- [ ] Implementar `BasicNack(requeue=true)` em shutdown drain timeout
- [ ] Configurar `AutomaticRecoveryEnabled=true` + `TopologyRecoveryEnabled=true`
- [ ] Implementar backoff exponencial de reconexão de canal
- [ ] Implementar `GracefulDrain` via `IHostApplicationLifetime.ApplicationStopping`
- [ ] Implementar `Channel<T>` interno bounded (`BoundedChannelOptions` capacity = prefetch)
- [ ] Testes Testcontainers: throughput bash, kill/restart container, graceful shutdown

## Definition of Done

- [ ] Benchmark CI demonstra ≥5000 msg/s (NFR-02) e P95 <20ms (NFR-04)
- [ ] Reconexão testada em container kill/restart
- [ ] Graceful drain testado com `IHostApplicationLifetime`
- [ ] Sem deadlock em shutdown (testado com timeout)
- [ ] Cobertura ≥ 80%
- [ ] CHANGELOG atualizado