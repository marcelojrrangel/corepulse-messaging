# E2-04: DLX/DLQ por Convenção `{queue}_error`

**Como** QA Engineer BDD (Beatriz) **quero** que toda queue declarada ganhe automaticamente uma dead-letter-exchange e queue `{queue}_error` **para** que mensagens venenos sejam roteadas previsivelmente e eu possa escrever specs BDD de poison/DLQ.

- **Épico pai:** E2 — Transporte RabbitMQ
- **Pontos:** 5
- **Prioridade:** Must
- **depends_on:** E2-03

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: DLX/DLQ por convenção
  Como uma qa engineer
  Quero queues automaticamente com DLX associada
  Para que specs BDD de poison capturem comportamento de DLQ

  Scenario: Toda queue declarada ganha x-dead-letter-exchange
    Given uma queue "order-created:orderconsumer"
    When DeclareEndpointAsync é invocado
    Then a queue é criada com argumento x-dead-letter-exchange = "order-created:orderconsumer.dlx"
    E uma exchange "order-created:orderconsumer.dlx" tipo direct existe
    E uma queue "order-created:orderconsumer_error" existe bindada à DLX

  Scenario: Mensagem envenenada roteada para DLQ
    Given um consumer que lança PoisonMessageException
    When a mensagem é entregue
    Then após 0 retries (poison bypass), BasicNack(requeue=false) é invocado
    E a mensagem aparece em "order-created:orderconsumer_error"
    E carrega header x-death com histórico de rejection

  Scenario: DLQ existente não é re-declarada (idempotência)
    Given uma DLQ já criada
    When DeclareDlqAsync é chamado novamente
    Then a operação é idempotente (não lança)

  Scenario: Replay via CLI envia de DLQ de volta ao endpoint
    Given uma mensagem na DLQ "order-created:orderconsumer_error"
    When `dotnet corepulse outbox replay <id>` (ver E8-01) é invocado
    Then a mensagem é republicada no endpoint original "order-created:orderconsumer"
    E removida da DLQ

  Scenario: Métrica messaging.dlq.count incrementada
    Given uma mensagem roteada para DLQ
    When a operação é concluída
    Then o counter `messaging.dlq.count` incrementa 1
    E o atributo `messaging.destination.name` = "order-created:orderconsumer_error"
```

## Tasks técnicas

- [ ] Estender `RabbitMqTopologyPlanner.DeclareDlqAsync` para criar `{queue}.dlx` (direct) + `{queue}_error` + bind routing-key = `{queue}`
- [ ] Ao declarar queue em `DeclareEndpointAsync`, adicionar argumento `x-dead-letter-exchange = {queue}.dlx`
- [ ] Implementar bypass de RetryFilter para `PoisonMessageException` (entrada em E4-02)
- [ ] Garantir header `x-death` preservado ( RabbitMQ nativo)
- [ ] Expor endpoint de DLQ em `EndpointSpec` para integração com InMemory (mesma convenção)
- [ ] Implementar replay helper (usado por CLI E8-01): consume DLQ + republicar no endpoint original
- [ ] Métrica `messaging.dlq.count` incrementada no `RabbitMqConsumerChannel` (colabora com E7-02)
- [ ] Testes Testcontainers: declare queue → verifique args + DLX + x-death header

## Definition of Done

- [ ] Convenção `{queue}_error` documentada (Apêndice A da architecture)
- [ ] Estados BDD `.feature` para `RabbitMQDlxRouting` verdes (tests/CorePulse.Specs)
- [ ] Replay testado via CLI (dependência com E8-01)
- [ ] Cobertura ≥ 80%
- [ ] CHANGELOG atualizado