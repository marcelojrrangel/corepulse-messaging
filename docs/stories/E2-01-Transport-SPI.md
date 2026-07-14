# E2-01: ITransport SPI (Ports Producer/ConsumerChannel/TopologyPlanner)

**Como** arquiteto (Ricardo) **quero** definir os ports `ITransport`, `IProducer`, `IConsumerChannel`, `ITopologyPlanner` em Core/Abstractions **para** que RabbitMQ, InMemory e futuros Kafka/ASB sejam intercambiáveis sem mudar código de aplicação (ADR-001).

- **Épico pai:** E2 — Transporte RabbitMQ
- **Pontos:** 5
- **Prioridade:** Must
- **depends_on:** E1-04

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: SPI de transporte (ports adapters)
  Como um arquiteto
  Quero ports mínimos para todo transporte implements
  Para que adapters sejam intercambiáveis via DI

  Scenario: ITransport expõe lifecycle e factories de producer/consumer/topology
    Given uma implementação de ITransport registrada em DI
    When CorePulseHost.StartAsync é invocado
    Then ITransport.CreateProducerAsync retorna IProducer
    And ITransport.CreateConsumerAsync(endpoint) retorna IConsumerChannel
    And ITransport.CreateTopologyPlannerAsync retorna ITopologyPlanner
    And Capabilities expõe ITransportCapabilities não-nulo

  Scenario: IProducer.PublishAsync/SendAsync retornam DeliveryReceipt
    Given um IProducer registado
    When PublishAsync(IPublishContext<T>) é chamado
    Then retorna DeliveryReceipt com DeliveryTag não-vazio
    And o receipt expõe IsPersistentConfirmed = true quando suportado

  Scenario: IConsumerChannel dispara OnMessage e espera Ack/Nack
    Given um IConsumerChannel atachado a um endpoint
    When uma mensagem é entregue
    Then OnMessage dispara AsyncEvent<DeliveredMessage>
    And o handler deve chamar AcknowledgeAsync(tag) ou NackAsync(tag, requeue)

  Scenario: IConsumerChannel sem ack/nack em timeout responde nack(requeue=true)
    Given um IConsumerChannel sem resposta por 30s
    When o drain timeout expira
    Then NackAsync(tag, requeue=true) é invocado
    And a mensagem volta à fila (at-least-once)

  Scenario: ITopologyPlanner declara endpoint e DLQ de forma idempotente
    Given um ITopologyPlanner
    When DeclareEndpointAsync(spec) é chamado 2 vezes com mesmo spec
    Then a segunda chamada não lança (idempotente)
    And DeclareDlqAsync(spec) cria a queue de DLQ associada
```

## Tasks técnicas

- [ ] Mover/declarar `ITransport`, `IProducer`, `IConsumerChannel`, `ITopologyPlanner` em `Abstractions` ou `Core`
- [ ] Declarar `ConsumerEndpoint`, `EndpointSpec`, `EndpointKind`, `DeliveryTag`, `DeliveryReceipt`
- [ ] Declarar `DeliveredMessage` evento args com `Body`, `Headers`, `DeliveryTag`, `RedeliveryCount`
- [ ] Declarar `TopologyConflictException` para mismatch de tipo ao declarar
- [ ] Adicionar `AsyncEvent<T>` helper (compat netstandard2.0 via AsyncInterfaces)
- [ ] Documentar contratos como SPI (marker `[SPI]` em xmldoc)
- [ ] Testes de conformance de interface (xUnit) usando fake implementação

## Definition of Done

- [ ] Ports declarados sem dependências de RabbitMQ.Client
- [ ] `IConsumerChannel` implementa `IAsyncDisposable`
- [ ] Compila em netstandard2.0 (se em Abstractions) ou net8.0+net10.0 (Core)
- [ ] Cobertura ≥ 90%
- [ ] ADR-001 referenciado no xmldoc
- [ ] CHANGELOG atualizado