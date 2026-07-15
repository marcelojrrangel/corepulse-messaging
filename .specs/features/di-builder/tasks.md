# DI Builder Tasks

## Execution Protocol

Implement following the `tlc-spec-driven` skill's Execute flow. One atomic commit per task.

---

**Design**: `.specs/features/di-builder/design.md`
**Status**: Draft

---

## Test Coverage Matrix

> Generated from codebase — confirm before Execute. Guidelines found: `AGENTS.md`, `.opencode/AGENTS.md`.

| Code Layer | Required Test Type | Coverage Expectation | Location Pattern | Run Command |
| ---------- | ------------------ | -------------------- | ---------------- | ----------- |
| Builder (CorePulseConfig/Extensions) | unit | Config populated correctly; transport/storage registered in DI | `tests/CorePulse.UnitTests/Builder/` | `dotnet test -c Debug -f net10.0` |
| MessageBus | unit | Publish/Send delegates to ITransport; CreateRequestClient throws | `tests/CorePulse.UnitTests/Bus/` | `dotnet test -c Debug -f net10.0` |
| Outbox/Inbox DI | unit | Options configured via delegate; services registered | `tests/CorePulse.UnitTests/Builder/` | `dotnet test -c Debug -f net10.0` |
| HelloWorld | none (e2e requires docker) | Build compiles | — | `dotnet build -c Debug -f net10.0` |

## Gate Check Commands

| Gate Level | When | Command |
| ---------- | ---- | ------- |
| Quick | Unit tests only | `dotnet test -c Debug -f net10.0` |
| Build | Config/entity-only | `dotnet build -c Debug -f net10.0` |

---

## Execution Plan

```
Phase 1: Foundation (T1 → T2)
Phase 2: InMemory transport extension (T3)
Phase 3: RabbitMQ transport extension (T4)
Phase 4: Consumer registration (T5)
Phase 5: MessageBus implementation (T6 → T7)
Phase 6: Outbox/Inbox DI (T8 → T9 → T10 → T11)
Phase 7: HelloWorld (T12)
```

Total: 12 tasks. ~2 batches of 6-7 tasks each.

---

## Task Breakdown

### T1: Create CorePulseConfig class

**What**: Classe `CorePulseConfig` com `IServiceCollection` interna, enum `TransportType`, e `Services` property pública para extensões registrarem serviços.
**Where**: `src/CorePulse.Core/Builder/CorePulseConfig.cs`
**Depends on**: None
**Requirement**: DI-01

**Done when**:
- [ ] Classe `CorePulseConfig` criada no namespace `CorePulse`
- [ ] Property `IServiceCollection Services { get; }` pública
- [ ] Enum `TransportType { None, InMemory, RabbitMQ }` interno
- [ ] Property `TransportType TransportType { get; set; }` interna
- [ ] Build passa: `dotnet build -c Debug -f net10.0`

**Tests**: none
**Gate**: build

**Commit**: `feat(builder): create CorePulseConfig class with IServiceCollection`

---

### T2: Create AddCorePulse extension method

**What**: Extension method `AddCorePulse(this IServiceCollection, Action<CorePulseConfig>)` que instancia config, executa delegate, valida transporte, registra MessageBus e retorna IServiceCollection.
**Where**: `src/CorePulse.Core/Builder/CorePulseBuilderExtensions.cs`
**Depends on**: T1
**Requirement**: DI-01

**Done when**:
- [ ] `AddCorePulse()` existe e valida transporte configurado
- [ ] Lança `InvalidOperationException` se nenhum transporte
- [ ] Teste unitário verifica exception quando sem transporte
- [ ] Build + Quick gate passam

**Tests**: unit
**Gate**: quick

**Commit**: `feat(builder): create AddCorePulse extension with transport validation`

---

### T3: Create UseInMemoryTransport extension

**What**: Extension method `UseInMemoryTransport(this CorePulseConfig)` em `CorePulse.Transports.InMemory` que registra `InMemoryTransport` como `ITransport`.
**Where**: `src/CorePulse.Transports.InMemory/InMemoryTransportExtensions.cs`
**Depends on**: T2
**Reuses**: `InMemoryTransport` (existente)
**Requirement**: DI-01

**Done when**:
- [ ] `UseInMemoryTransport()` registra `InMemoryTransport` como singleton `ITransport`
- [ ] Marca `TransportType.InMemory`
- [ ] Teste unitário verifica `ITransport` registrado
- [ ] Quick gate passa

**Tests**: unit
**Gate**: quick

**Commit**: `feat(builder): add UseInMemoryTransport extension`

---

### T4: Create UseRabbitMqTransport extension

**What**: Extension method `UseRabbitMqTransport(this CorePulseConfig, Action<RabbitMqOptions>)` em `CorePulse.Transports.RabbitMQ` que configura `RabbitMqConnectionManager` e registra `RabbitMqTransport` como `ITransport`.
**Where**: `src/CorePulse.Transports.RabbitMQ/RabbitMqTransportExtensions.cs`
**Depends on**: T2
**Reuses**: `RabbitMqConnectionManager`, `RabbitMqOptions`
**Requirement**: DI-01

**Done when**:
- [ ] `UseRabbitMqTransport(Action<RabbitMqOptions>)` registra transport
- [ ] Opções configuradas via delegate
- [ ] Teste unitário verifica opções e registro DI
- [ ] Quick gate passa

**Tests**: unit
**Gate**: quick

**Commit**: `feat(builder): add UseRabbitMqTransport extension`

---

### T5: Create AddConsumer extension method

**What**: `AddConsumer<TConsumer, TMessage>(this CorePulseConfig, string endpoint)` que registra `TConsumer` no DI e associa ao endpoint.
**Where**: `src/CorePulse.Core/Builder/CorePulseConfig.cs` (método na classe config)
**Depends on**: T2
**Reuses**: `IConsumer<T>`, `IConsumer`
**Requirement**: DI-01

**Done when**:
- [ ] `AddConsumer<TCon, TMsg>(string endpoint)` registra `TCon` como `IConsumer<TMsg>`
- [ ] Endpoint armazenado para pipeline
- [ ] Teste unitário verifica consumer registrado
- [ ] Quick gate passa

**Tests**: unit
**Gate**: quick

**Commit**: `feat(builder): add AddConsumer extension for consumer registration`

---

### T6: Create MessageBus implementation

**What**: Classe `MessageBus` em `CorePulse.Core/Bus/MessageBus.cs` implementando `IMessageBus`. `Publish`/`Send` delegam ao `ITransport` resolvido do DI. `CreateRequestClient` lança `NotSupportedException`.
**Where**: `src/CorePulse.Core/Bus/MessageBus.cs`
**Depends on**: T2, T3/T4
**Reuses**: `ITransport` interface
**Requirement**: DI-02

**Done when**:
- [ ] `MessageBus` implementa `IMessageBus` e recebe `ITransport` no construtor
- [ ] `Publish<TEvent>` chama `_transport.PublishAsync()`
- [ ] `Send<TCommand>` chama `_transport.SendAsync()`
- [ ] `CreateRequestClient` lança `NotSupportedException`
- [ ] Testes unitários cobrem publish, send, exception
- [ ] Quick gate passa

**Tests**: unit
**Gate**: quick

**Commit**: `feat(bus): implement MessageBus with ITransport delegation`

---

### T7: Register MessageBus in AddCorePulse

**What**: Em `CorePulseBuilderExtensions.AddCorePulse()`, registrar `MessageBus` como singleton `IMessageBus`.
**Where**: `src/CorePulse.Core/Builder/CorePulseBuilderExtensions.cs`
**Depends on**: T6
**Requirement**: DI-02

**Done when**:
- [ ] `IMessageBus` registrado como singleton
- [ ] Teste unitário verifica `IMessageBus` resolvível
- [ ] Quick gate passa

**Tests**: unit
**Gate**: quick

**Commit**: `feat(builder): register MessageBus as IMessageBus in DI`

---

### T8: Add ConnectionString to OutboxOptions + InboxOptions

**What**: Adicionar propriedade `ConnectionString` em `OutboxOptions` e `InboxOptions` para configurar a connection string no delegate.
**Where**: `src/CorePulse.Abstractions/Outbox/OutboxOptions.cs`, `src/CorePulse.Abstractions/Inbox/InboxOptions.cs`
**Depends on**: None
**Requirement**: DI-03

**Done when**:
- [ ] `OutboxOptions.ConnectionString` adicionado
- [ ] `InboxOptions.ConnectionString` adicionado
- [ ] Build passa

**Tests**: none
**Gate**: build

**Commit**: `feat(options): add ConnectionString to OutboxOptions and InboxOptions`

---

### T9: Create AddEfCoreOutbox extension

**What**: Extension method `AddEfCoreOutbox(this CorePulseConfig, Action<OutboxOptions>?)` em `CorePulse.Storage.EFCore`. Registra `CorePulseDbContext` via `AddDbContextFactory` usando `OutboxOptions.ConnectionString`, registra `EFCoreOutboxStorage` como `IOutboxStorage`.
**Where**: `src/CorePulse.Storage.EFCore/EfCoreOutboxExtensions.cs`
**Depends on**: T2, T8
**Reuses**: `CorePulseDbContext`, `EFCoreOutboxStorage`
**Requirement**: DI-03

**Done when**:
- [ ] `AddEfCoreOutbox(Action<OutboxOptions>?)` registra `IOutboxStorage`
- [ ] ConnectionString usada para configurar DbContextFactory
- [ ] Opções configuradas via delegate
- [ ] Teste unitário verifica opções e storage registrado
- [ ] Quick gate passa

**Tests**: unit
**Gate**: quick

**Commit**: `feat(builder): create AddEfCoreOutbox extension with ConnectionString`

---

### T10: Create AddEfCoreInbox extension

**What**: Extension method `AddEfCoreInbox(this CorePulseConfig, Action<InboxOptions>?)` em `CorePulse.Storage.EFCore`. Registra `CorePulseDbContext` e `EFCoreInboxStorage` como `IInboxStorage`.
**Where**: `src/CorePulse.Storage.EFCore/EfCoreInboxExtensions.cs`
**Depends on**: T2, T8
**Reuses**: `CorePulseDbContext`, `EFCoreInboxStorage`
**Requirement**: DI-03

**Done when**:
- [ ] `AddEfCoreInbox(Action<InboxOptions>?)` registra `IInboxStorage`
- [ ] ConnectionString usada para configurar DbContextFactory
- [ ] Opções configuradas via delegate
- [ ] Teste unitário verifica opções e storage registrado
- [ ] Quick gate passa

**Tests**: unit
**Gate**: quick

**Commit**: `feat(builder): create AddEfCoreInbox extension with ConnectionString`

---

### T11: Register Outbox hosted services in AddCorePulse

**What**: Em `CorePulseBuilderExtensions.AddCorePulse()`, quando outbox está configurado, registrar `OutboxDispatcherService` e `OutboxRetentionService` como `AddHostedService`. Adicionar flag `IsOutboxEnabled` em `CorePulseConfig`.
**Where**: `src/CorePulse.Core/Builder/CorePulseBuilderExtensions.cs`, `src/CorePulse.Core/Builder/CorePulseConfig.cs`
**Depends on**: T9
**Requirement**: DI-03

**Done when**:
- [ ] `OutboxDispatcherService` registrado como `AddHostedService` quando outbox ativado
- [ ] `OutboxRetentionService` registrado como `AddHostedService`
- [ ] Teste unitário verifica hosted services registrados
- [ ] Quick gate passa

**Tests**: unit
**Gate**: quick

**Commit**: `feat(builder): register OutboxDispatcherService and RetentionService as hosted`

---

### T12: Uncomment HelloWorld Program.cs

**What**: Descomentar Program.cs do HelloWorld e atualizar para usar o builder real. Mensagens e consumers movidos para arquivos separados. Verificar build.
**Where**: `samples/HelloWorld/Program.cs`, `samples/HelloWorld/Messages/OrderCreated.cs`, `samples/HelloWorld/Consumers/OrderCreatedConsumer.cs`
**Depends on**: T3, T5, T7, T10, T11
**Requirement**: DI-04

**Done when**:
- [ ] `OrderCreated : Message, IEvent` em arquivo separado
- [ ] `OrderCreatedConsumer : IConsumer<OrderCreated>` em arquivo separado
- [ ] `Program.cs` com `AddCorePulse`, `UseInMemoryTransport`, `AddConsumer`, `AddEfCoreOutbox`, `Dashboard`
- [ ] Build passa: `dotnet build -c Debug -f net10.0 samples/HelloWorld/`

**Tests**: none (e2e via docker-compose, requer docker)
**Gate**: build

**Commit**: `feat(samples): uncomment HelloWorld with real DI builder`

---

## Granularity Check

| Task | Scope | Status |
| ---- | ----- | ------ |
| T1: CorePulseConfig | 1 class | ✅ |
| T2: AddCorePulse extension | 1 method | ✅ |
| T3: UseInMemoryTransport | 1 extension | ✅ |
| T4: UseRabbitMqTransport | 1 extension | ✅ |
| T5: AddConsumer | 1 method | ✅ |
| T6: MessageBus | 1 class + interface | ✅ |
| T7: Register MessageBus | 1 DI registration | ✅ |
| T8: ConnectionString options | 2 properties | ⚠️ 2 files, cohesive |
| T9: AddEfCoreOutbox | 1 extension | ✅ |
| T10: AddEfCoreInbox | 1 extension | ✅ |
| T11: Hosted services | 1 registration logic | ✅ |
| T12: HelloWorld | 3 files, cohesive | ⚠️ 3 files, one feature |

## Diagram-Definition Cross-Check

| Task | Depends On | Diagram Shows | Status |
| ---- | ---------- | ------------- | ------ |
| T1 | None | Phase 1 start | ✅ |
| T2 | T1 | T1 → T2 | ✅ |
| T3 | T2 | T2 → T3 | ✅ |
| T4 | T2 | T2 → T4 | ✅ |
| T5 | T2 | T2 → T5 | ✅ |
| T6 | T2, T3/T4 | T2→T6, T3/T4→T6 | ✅ |
| T7 | T6 | T6 → T7 | ✅ |
| T8 | None | Independent | ✅ |
| T9 | T2, T8 | T2→T9, T8→T9 | ✅ |
| T10 | T2, T8 | T2→T10, T8→T10 | ✅ |
| T11 | T9 | T9 → T11 | ✅ |
| T12 | T3, T5, T7, T10, T11 | T3+T5+T7+T10+T11→T12 | ✅ |

## Test Co-location Validation

| Task | Layer | Matrix Requires | Task Tests | Status |
| ---- | ----- | --------------- | ---------- | ------ |
| T1 | Config | none | none | ✅ |
| T2 | Builder | unit | unit | ✅ |
| T3 | Builder | unit | unit | ✅ |
| T4 | Builder | unit | unit | ✅ |
| T5 | Builder | unit | unit | ✅ |
| T6 | MessageBus | unit | unit | ✅ |
| T7 | Builder | unit | unit | ✅ |
| T8 | Config | none | none | ✅ |
| T9 | Builder | unit | unit | ✅ |
| T10 | Builder | unit | unit | ✅ |
| T11 | Builder | unit | unit | ✅ |
| T12 | HelloWorld | none | none | ✅ |
