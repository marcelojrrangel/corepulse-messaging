# E1-03: IMessageBus + IConsumer<T> + IRequestClient<T>

**Como** dev plena consumidora (Marina) **quero** uma abstração `IMessageBus` com `Publish`, `Send`, `CreateRequestClient` tipados e `IConsumer<T>.Consume(context, ct)` **para** programar produtores e consumidores sem conhecer RabbitMQ/InMemory/EF Core.

- **Épico pai:** E1 — Abstrações Core
- **Pontos:** 5
- **Prioridade:** Must
- **depends_on:** E1-02, E1-04

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Contrato IMessageBus
  Como um desenvolvedor consumidor do framework
  Quero uma fachada única IMessageBus com operações tipadas
  Para que meu código de aplicação seja independente de transporte

  Scenario: Publish<T> aceita apenas IEvent
    Given IMessageBus.bus
    When bus.Publish(new OrderCreated()) é chamado
    Then o método retorna Task (não bloqueia)
    And para um ICommand não compila (constraint where T : IEvent)

  Scenario: Send<T> aceita apenas ICommand
    Given IMessageBus.bus
    When bus.Send(new CreateOrder()) é chamado
    Then retorna Task
    And para um IEvent não compila

  Scenario: CreateRequestClient<T> retorna IRequestClient<T> tipado
    Given IMessageBus.bus
    When bus.CreateRequestClient<CheckInventory>() é chamado
    Then retorna IRequestClient<CheckInventory>
    And o client expõe Task<InventoryReply> Request(CheckInventory msg, ct)

  Scenario: IConsumer<T> expõe apenas Consume(IConsumeContext<T>, CancellationToken)
    Given um consumer OrderConsumer : IConsumer<OrderCreated>
    When o contrato é compilado
    Then a interface deve ter exatamente um método
    And o método deve ser Task Consume(IConsumeContext<OrderCreated> ctx, CancellationToken ct)

  Scenario: IRequestClient respeita timeout configurável
    Given um IRequestClient<CheckInventory> com timeout 5s
    When o replier não responde em 6s
    Then Request lança RequestTimeoutException
    And a exception herda TransientMessagingException
```

## Tasks técnicas

- [ ] Declarar `IMessageBus` com `Publish<T>`, `Send<T>`, `CreateRequestClient<T>` (constraints genéricas)
- [ ] Declarar `IConsumer<T> where T : class` com método único `Consume`
- [ ] Declarar `IConsumer` (non-generic base marker para registro DI)
- [ ] Declarar `IRequestClient<T> where T : class, IRequest<TReply>` com `RequestAsync`
- [ ] Declarar `RequestClientOptions` (Timeout, Cache, CancellationToken pass-through)
- [ ] Declarar `RequestTimeoutException : TransientMessagingException`
- [ ] Declarar `TransientMessagingException`, `BusinessDomainException`, `PoisonMessageException` em Abstractions
- [ ] Testes de compilação cross-TFM (netstandard2.0, net8.0, net10.0) via test project multi-target
- [ ] Testes unitários com mocks `IMessageBus` verificando constraints

## Definition of Done

- [ ] Compila em netstandard2.0 sem dependências além de BCL AsyncInterfaces
- [ ] Garantir que APIs expõem `ValueTask` onde faz sentido (perf em hot path)
- [ ] CancellationTokens em todos os métodos async (no default = `CancellationToken.None`)
- [ ] Cobertura ≥ 90%
- [ ] xmldoc com exemplos de uso em cada método
- [ ] CHANGELOG atualizado