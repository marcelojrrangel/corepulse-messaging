# E10-01: Hello World Sample + docker-compose (RabbitMQ + Postgres + Jaeger)

**Como** dev plena (Marina) **quero** um sample `samples/HelloWorld` com `docker-compose` sobendo RabbitMQ + Postgres + Jaeger + app .NET 10 em <5 min **para** validar o framework end-to-end (producer→consumer→outbox→inbox→traces no Jaeger).

- **Épico pai:** E10 — Documentação + Samples + Hello World Docker
- **Pontos:** 8
- **Prioridade:** Must
- [ ] depends_on:** E5-04, E6-02, E7-02, E2-04

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Hello World docker
  Como uma dev consumidora
  Quero um sample que sobe em docker-compose
  Para validar o framework em 5 minutos

  Scenario: docker compose up sobe stack em <5min
    Given uma máquina com Docker Desktop
    When `docker compose up` é executado em samples/HelloWorld
    Then containers RabbitMQ, Postgres, Jaeger, app iniciam
    E tempo total < 300s
    E app responde em http://localhost:8080/health com 200

  Scenario: Producer publica OrderCreated via Outbox Transactional
    Given stack rodando
    When POST /orders é chamado no app
    Then uma row é persistida em cp_outbox_messages na mesma transação do Order
    E o dispatcher publica em até 1s
    E o consumer OrderConsumer.Consume é invocado
    E Inbox grava row em cp_inbox_messages

  Scenario: Trace completo visível no Jaeger
    Given uma OrderCreated publicada e consumida
    When o SRE abre http://localhost:16686 e busca por service "corepulse-helloworld"
    Then há um trace contendo spans publish, receive, process, settle + outbox.enqueue/dispatch
    E todos compartilham o mesmo traceId
    E headers traceparent/baggage propagados

  Scenario: Retry demonstrado via fault injection
    Given o sample com --faults transient-count=2
    When POST /orders é chamado
    Then o consumer falha 2x e succeeds na 3ª
    E o span process mostra 3 tentativas
    E a mensagem não vai para DLQ

  Scenario: DLQ demonstrada via poison message
    Given o sample com --faults poison=true
    When POST /orders com payload inválido
    Then a mensagem vai para "order-created_error"
    E métrica messaging.dlq.count += 1
    E dashboard /corepulse mostra na DLQ view

  Scenario: Graceful drain sem perda
    Given o app recebendo 100 msgs/s
    When `docker compose stop app` é invocado
    Then inflight completam (até 30s)
    E em timeout, nack requeue=true
    E em restart, dispatcher recupera+at-least-once

  Scenario: AOT publish sem erros
    Given samples/HelloWorld com PublishAot
    When `dotnet publish -r linux-x64 /p:PublishAot=true`
    Then o binário AOT executa e publica/con consome OrderCreated
    E nenhum warning de trimming/AOT incompat
```

## Tasks técnicas

- [ ] Criar `samples/HelloWorld` projeto console/worker net10.0 + ASP.NET Core minimal API para POST /orders
- [ ] Implementar Order aggregate básico (NHiber/EF Core DbContext)
- [ ] Implementar OrderCreatedConsumer e CheckInventoryRequestHandler (request/reply)
- [ ] Configurar AddCorePulse com RabbitMQ + EF Core Outbox + EF Core Inbox + Telemetry + Dashboard
- [ ] Criar `docker-compose.yml` com serviços: rabbitmq:3.13-management, postgres:16, jaegertracing/all-in-one, app
- [ ] Definir Dockerfile multi-stage para a app
- [ ] Migrations EF Core aplicadas em entrypoint
- [ ] Adicionar flag `--faults` para injetar falhas do demo
- [ ] Health endpoint `/health`
- [ ] Habilitar `PublishAot`条件 para o sample
- [ ] Smoke tests bash/curl para validar o fluxo em CI (e2e.yml)

## Definition of Done

- [ ] `docker compose up` funciona < 5 min em CI runner
- [ ] Trace visible no Jaeger nas condições do demo
- [ ] Smoke test CI e2e.yml verde
- [ ] AOT publish verde (warning-free)
- [ ] README do sample com tempo esperado e troubleshooting
- [ ] CHANGELOG atualizado