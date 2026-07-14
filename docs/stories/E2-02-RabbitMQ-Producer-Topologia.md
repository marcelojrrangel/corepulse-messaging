# E2-02: RabbitMQ Producer (Publisher Confirms) + Topologia por Convenção

**Como** SRE/ops (Felipe) **quero** um producer RabbitMQ com publisher confirms e topologia por convenção (exchanges topic/direct, naming kebab-case) **para** garantir que nenhuma publicação se perda silenciosamente e que o mapeamento tipo→exchange seja previsível para migrantes MassTransit.

- **Épico pai:** E2 — Transporte RabbitMQ
- **Pontos:** 8
- **Prioridade:** Must
- **depends_on:** E2-01

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Producer RabbitMQ com confirms e topologia
  Como um SRE
  Quero confirms obrigatórios e topologia por convenção
  Para que nenhuma publicação seja perdida silenciosamente

  Scenario: Publish ack confirmado pelo broker
    Given um RabbitMQ container via Testcontainers
    And um producer RabbitMQ com PublisherConfirms=true
    When bus.Publish(new OrderCreated()) é chamado
    Then a operação retorna somente após BasicAcks do broker
    And o DeliveryReceipt.IsPersistentConfirmed = true

  Scenario: Broker indisponível lança TransientException
    Given um producer apontando para host inválido
    When bus.Publish() é chamado
    Then lança TransientMessagingException em até 5s
    And a mensagem NÃO é confirmada

  Scenario: Mandatory publish sem rota gera NoRouteException
    Given um exchange sem bindings
    When um Publish com Mandatory=true é enviado
    Then o BasicReturn dispara NoRouteException
    And a exception herda BusinessDomainException (config errada)

  Scenario: Topologia por convenção para IEvent
    Given um IEvent OrderCreated
    When a topologia é planejada
    Then uma exchange "order-created" do tipo topic é declarada
    And o routing key default = "order-created.#"
    E nenhum novo declare lança TopologyConflictException se já existe com mesmo tipo

  Scenario: Topologia por convenção para ICommand
    Given um ICommand CreateOrder
    When a topologia é planejada
    Then uma exchange "create-order" do tipo direct é declarada
    And uma queue "create-order.queue" é criada com bind routing-key "create-order"

  Scenario: Mismatch de tipo de exchange existente
    Given uma exchange pré-existente "order-created" tipo fanout
    When a topologia tenta declará-la como topic
    Then lança TopologyConflictException
    And a mensagem de erro documenta o nome divergente encontrado
```

## Tasks técnicas

- [ ] Criar projeto `src/CorePulse.Transports.RabbitMQ` (`net10.0`; `net8.0`)
- [ ] Adicionar dep `RabbitMQ.Client` 7.x
- [ ] Implementar `RabbitMqTransport : ITransport` com `ConnectionFactory` `AutomaticRecoveryEnabled=true`
- [ ] Implementar `RabbitMqProducer : IProducer` com channel em publisher confirm mode (`ConfirmSelect()`)
- [ ] Implementar `RabbitMqTopologyPlanner : ITopologyPlanner` com naming convention (KebabCase default, SnakeCase, Custom)
- [ ] Implementar `ExchangeDeclarePassive` antes de `Declare` para detectar mismatch
- [ ] Implementar `BasicReturn` handler emitindo `NoRouteException`
- [ ] Implementar `RabbitMqOptions` (Connections[], PrefetchCount, PublisherConfirms, Mandatory, Tls) validado em startup
- [ ] Suportar TLS via `ConnectionFactory.Ssl` mapeado de `RabbitMqOptions:Tls`
- [ ] Suportar SASL PLAIN/EXTERNAL
- [ ] Adicionar extensão `UseRabbitMQ(Action<RabbitMqOptions>)` em `IMessageBusBuilder`
- [ ] Testes com Testcontainers (RabbitMQ image `rabbitmq:3.13-management`)

## Definition of Done

- [ ] Testes Testcontainers verdes (RabbitMQ confirms, mismatch, mandatory)
- [ ] Reconexão automática validada (kill container + restart)
- [ ] Conexão nunca logada (sanitizada `***@host:port`) — NFR-11
- [ ] Cobertura ≥ 80%
- [ ] CHANGELOG atualizado
- [ ] Sample mínimo de Publish no README do projeto