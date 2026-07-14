# E1-04: Contexts (IConsumeContext, IPublishContext, ISendContext) + ITransportCapabilities

**Como** arquiteto (Ricardo) **quero** contextos de operação (`IConsumeContext<T>`, `IPublishContext<T>`, `ISendContext<T>`) tipados e `ITransportCapabilities` **para** que filtros e handlers acessem metadados (Headers, MessageId, Endpoint, tracing, capabilities) de forma uniforme entre transportes.

- **Épico pai:** E1 — Abstrações Core
- **Pontos:** 5
- **Prioridade:** Must
- **depends_on:** E1-02

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Contextos de operação e capacidades de transporte
  Como um arquiteto
  Quero contextos tipados e capacidades negociadas
  Para que filtros e handlers sejam agnósticos ao transporte concreto

  Scenario: IConsumeContext expõe mensagem tipada e metadata
    Given um IConsumeContext<OrderCreated> populado
    When o handler acessa ctx.Message
    Then retorna instância de OrderCreated tipada
    And ctx.MessageId expõe o MessageId herdado
    And ctx.CorrelationId está acessível
    And ctx.Endpoint.Name = "order-created"
    And ctx.Headers["traceparent"] contém o cabeçalho W3C

  Scenario: IPublishContext permite adicionar headers antes do transporte
    Given um IPublishContext<OrderShipped> criado
    When ctx.Headers["x-tenant"] = "acme" é setado
    Then o header deve estar presente após Publish
    And ctx.Destination.Endpoint = "order-shipped"

  Scenario: ISendContext exige endpoint de comando
    Given um ISendContext<CreateOrder> criado
    When Send é executado
    Then ctx.Endpoint.Kind == EndpointKind.Command
    And ctx.Destination.Persistent = true

  Scenario: ITransportCapabilities é consultado pelo Core antes de features
    Given um transporte com SupportsDeferredDelivery = false
    When o Core avalia UseRedelivery
    Then deve fallback para outbox-scheduled
    And não deve lançar startup exception

  Scenario: IContextBase compartilha MessageId e CorrelationId em todos contextos
    Given contextos de Publish, Send e Consume criados para a mesma operação
    When CorrelationId é consultado em cada um
    Then todos retornam o mesmo valor
```

## Tasks técnicas

- [ ] Declarar `IContextBase` (interface base) com `MessageId`, `CorrelationId`, `Headers`, `Endpoint`, `CancellationToken`
- [ ] Declarar `IPublishContext<T>` estende `IContextBase` com `Message T`, `Destination`, `SetHeader`
- [ ] Declarar `IConsumeContext<T>` estende `IContextBase` com `Message T`, `ConsumeDependency`, `ReceiveTimestamp`
- [ ] Declarar `ISendContext<T>` estende `IContextBase` com `Message T`, `ReplyTo`
- [ ] Declarar `EndpointSpec`, `EndpointKind` (Event, Command, Request, Reply, Dlq), `ConsumerEndpoint`
- [ ] Declarar `ITransportCapabilities` com `SupportsPublisherConfirms`, `SupportsDeferredDelivery`, `SupportsPriorities`, `SupportsTransactions`, `MaxMessageSizeBytes`
- [ ] Declarar `DeliveryReceipt`, `DeliveryTag` (readonly struct)
- [ ] Declarar `IMessageEnricher` hook (placeholder; detalhes em E7-03)
- [ ] Testes de conformance unitários entre contextos

## Definition of Done

- [ ] Todos contextos expõem `IContextBase` (polimorfismo para filtros genéricos)
- [ ] Headers são mutáveis em publish/send contexts, imutáveis em consume context
- [ ] `Endpoint` é record readonly
- [ ] Compila em netstandard2.0
- [ ] Cobertura ≥ 90%
- [ ]xmldoc em todos membros públicos
- [ ] CHANGELOG atualizado