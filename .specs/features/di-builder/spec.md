# DI Builder Specification

## Problem Statement

O HelloWorld sample (`samples/HelloWorld/Program.cs`) está todo comentado porque o Builder de DI (`AddCorePulse`, `UseInMemoryTransport`, `AddConsumer`, etc.) **não existe**. Cada projeto CorePulse expõe extensões soltas e inconsistentes (`AddCorePulseEFCoreOutbox<TContext>`, etc.), sem um ponto de entrada central. Um usuário não consegue configurar o framework com menos de 10 linhas de código.

## Goals

- [ ] Usuário configura CorePulse com `AddCorePulse(cfg => ...)` em uma única chamada
- [ ] `UseInMemoryTransport()` e `UseRabbitMqTransport()` registram transportes no DI
- [ ] `AddConsumer<TCon, TMsg>(string endpoint)` registra consumer + pipeline
- [ ] `AddEfCoreOutbox(Action<OutboxOptions>)` e `AddEfCoreInbox(Action<InboxOptions>)` com delegate de config
- [ ] `IMessageBus` implementado concretamente e registrado no DI
- [ ] `OutboxDispatcherService` e `OutboxRetentionService` registrados como `AddHostedService`
- [ ] HelloWorld descomentado e funcional com `docker compose up`

## Out of Scope

| Feature | Reason |
|---------|--------|
| Marten outbox via builder | Será adicionado depois como extensão separada |
| Kafka/Redis/ServiceBus transports | Apenas InMemory + RabbitMQ no MVP |
| RequestClient implementation | `IMessageBus.CreateRequestClient` lançará `NotSupportedException` por enquanto |
| RabbitMQ topology config | Usa defaults do `RabbitMqTopologyPlanner` |

---

## Assumptions & Open Questions

| Assumption | Chosen default | Rationale | Confirmed? |
|------------|---------------|-----------|------------|
| `OutboxOptions.ConnectionString` não existe | Storage EF Core usa `IDbContextFactory` | Connection string vai no `AddDbContextFactory` | N |
| Naming dos métodos do builder | `AddEfCoreOutbox`, `UseInMemoryTransport`, `AddConsumer` | Consistente com o sample aspiracional | N |
| Pipeline filters | Não serão configuráveis no builder v1 | O builder v1 foca em registrar defaults; config avançada via `ConfigurePipeline` depois | N |

---

## User Stories

### P1: CorePulseConfig com builder fluente ⭐ MVP

**User Story**: Como um dev, quero configurar CorePulse com `AddCorePulse(cfg => ...)` para ter um ponto de entrada único e consistente.

**Why P1**: Sem ele, nenhuma outra configuração funciona.

**Acceptance Criteria**:
1. WHEN `builder.Services.AddCorePulse(cfg => ...)` é chamado THEN `CorePulseConfig` é populado com as opções
2. WHEN o builder chama `cfg.UseInMemoryTransport()` THEN `InMemoryTransport` é registrado como `ITransport`
3. WHEN o builder chama `cfg.UseRabbitMqTransport(host => ...)` THEN `RabbitMqConnectionManager` é configurado com as opções
4. WHEN o builder chama `cfg.AddConsumer<MyHandler, MyMsg>("ep")` THEN `IConsumer<MyMsg>` é registrado no DI

**Independent Test**: `dotnet run` no HelloWorld com InMemory + consumer imprime log no console.

---

### P1: MessageBus implementation ⭐ MVP

**User Story**: Como um dev, quero `IMessageBus` injetável para publicar/enviar mensagens sem saber o transporte.

**Why P1**: Sem ele, não há como produzir mensagens.

**Acceptance Criteria**:
1. WHEN `IMessageBus.Publish(msg)` é chamado THEN a mensagem passa pelo `ITransport` registrado
2. WHEN `IMessageBus.Send(msg)` é chamado THEN a mensagem passa pelo `ITransport` registrado
3. WHEN `IMessageBus.CreateRequestClient` é chamado THEN lança `NotSupportedException`

**Independent Test**: Teste unitário com `InMemoryTransport` fake verifica `Publish` e `Send`.

---

### P1: Outbox + Inbox DI registration ⭐ MVP

**User Story**: Como um dev, quero `AddEfCoreOutbox()` e `AddEfCoreInbox()` com delegate de opções para ativar outbox/inbox.

**Why P1**: Necessário para entrega exatamente-uma-vez.

**Acceptance Criteria**:
1. WHEN `AddEfCoreOutbox(o => o.MaxAttempts = 3)` THEN `OutboxOptions.MaxAttempts` = 3
2. WHEN `AddEfCoreOutbox()` THEN `IOutboxStorage` é registrado no DI
3. WHEN `AddEfCoreOutbox()` THEN `OutboxDispatcherService` + `OutboxRetentionService` são `AddHostedService`
4. WHEN `AddEfCoreInbox()` THEN `IInboxStorage` é registrado no DI

**Independent Test**: Teste unitário verifica `OutboxOptions` configurado via delegate.

---

### P2: HelloWorld funcional end-to-end

**User Story**: Como um dev, quero rodar `docker compose up` e ver uma mensagem ser publicada, persistida no outbox, consumida e traceada no Jaeger.

**Why P2**: Validação real do framework completo.

**Acceptance Criteria**:
1. WHEN `docker compose up` THEN containers RabbitMQ, Postgres, Jaeger, app sobem
2. WHEN `curl POST /orders` THEN app responde 202 e mensagem é consumida

**Independent Test**: Bash script curl + verificação de log.

---

## Requirement Traceability

| ID | Story | Phase | Status |
|----|-------|-------|--------|
| DI-01 | P1: CorePulseConfig | Specify | Pending |
| DI-02 | P1: MessageBus | Specify | Pending |
| DI-03 | P1: Outbox/Inbox DI | Specify | Pending |
| DI-04 | P2: HelloWorld E2E | Specify | Pending |

---

## Success Criteria

- [ ] `dotnet run` no HelloWorld com InMemory + consumer imprime log
- [ ] `AddCorePulse(cfg => cfg.UseInMemoryTransport().AddConsumer<.., ..>("ep"))` compila e roda
- [ ] 117+ testes verdes (nenhum teste existente quebrado)
