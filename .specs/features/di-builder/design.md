# DI Builder Design

**Spec**: `.specs/features/di-builder/spec.md`
**Status**: Draft

---

## Architecture Overview

O builder centraliza todas as configurações do CorePulse em um único ponto de entrada (`AddCorePulse`), eliminando as extensões soltas atuais.

```mermaid
graph TD
    subgraph "User Code"
        A["builder.Services.AddCorePulse(cfg => cfg
            .UseInMemoryTransport()
            .AddConsumer&lt;T,T&gt;('ep')
            .AddEfCoreOutbox(opts => ...))"]
    end

    subgraph "CorePulseConfig"
        B[CorePulseConfig]
    end

    A -->|popula| B
    B -->|AddCorePulse lê e registra| C[IServiceCollection]

    subgraph "DI Container"
        D[ITransport<br/>InMemoryTransport]
        E[IConsumer&lt;T&gt;<br/>User Handler]
        F[MessageBus]
        G[IOutboxStorage<br/>EFCoreOutboxStorage]
        H[IInboxStorage<br/>EFCoreInboxStorage]
        I[OutboxDispatcherService<br/>BackgroundService]
        J[OutboxRetentionService<br/>BackgroundService]
    end

    C --> D
    C --> E
    C --> F
    C --> G
    C --> H
    C --> I
    C --> J

    F -->|usa| D
```

---

## Approach Exploration

### Approach A (Recommended) — Single `CorePulseConfig` class

Uma classe `CorePulseConfig` em `CorePulse.Core/Builder/` com métodos fluentes. `AddCorePulse()` instancia, chama o delegate, depois converte em registros DI.

**Prós:** API limpa, um único assembly dependente (`CorePulse.Core` já referencia todos os storage/transport projects), fácil de testar.
**Contras:** Nenhum relevante.

### Approach B — Registry pattern

Uma interface `ICorePulseRegistry` separada do config. Mais complexidade sem ganho real para v1.

**Prós:** Separaria "config" de "registro DI". **Contras:** Overengineering para o escopo.

### Approach C — Extensions soltas (status quo)

Manter cada projeto com sua própria extension. **Rejeitado** — fere o requisito P1 de ponto único.

---

**Escolha: Approach A.**

---

## Code Reuse Analysis

### Existing Components to Leverage

| Component | Location | How to Use |
|-----------|----------|------------|
| `CorePulseTelemetryExtensions.AddCorePulseTelemetry` | `CorePulse.Core/Diagnostics/` | Chamar dentro de `AddCorePulse` se telemetria habilitada |
| `RabbitMqOptions` | `CorePulse.Transports.RabbitMQ/` | Aceitar `Action<RabbitMqOptions>` em `UseRabbitMqTransport` |
| `InMemoryTransport` | `CorePulse.Transports.InMemory/` | Instanciar e registrar como singleton `ITransport` |
| `RabbitMqConnectionManager` | `CorePulse.Transports.RabbitMQ/` | Instanciar com options |
| `RabbitMqProducer` | `CorePulse.Transports.RabbitMQ/` | Criado pelo transport |
| `EFCoreOutboxStorage` | `CorePulse.Storage.EFCore/` | Registrar como `IOutboxStorage` |
| `EFCoreInboxStorage` | `CorePulse.Storage.EFCore/` | Registrar como `IInboxStorage` |
| `OutboxDispatcherService` | `CorePulse.Core/Outbox/` | Registrar como `AddHostedService` |
| `OutboxRetentionService` | `CorePulse.Core/Outbox/` | Registrar como `AddHostedService` |

### Integration Points

| System | Integration Method |
|--------|--------------------|
| `IServiceCollection` | Extensions em `CorePulse.Core/Builder/` |
| `ITransport` | Registrado como singleton, consumido por `MessageBus` |
| `IOutboxStorage` | Registrado por storage provider (EFCore) |

---

## Components

### CorePulseConfig

- **Purpose**: Classe de configuração fluente que acumula escolhas do usuário
- **Location**: `src/CorePulse.Core/Builder/CorePulseConfig.cs`
- **Interfaces**:
  - `UseInMemoryTransport(): CorePulseConfig` — marca transporte como InMemory
  - `UseRabbitMqTransport(Action<RabbitMqOptions>): CorePulseConfig` — configura RabbitMQ
  - `AddConsumer<TConsumer, TMessage>(string endpoint): CorePulseConfig` — registra consumer
  - `AddEfCoreOutbox<TContext>(Action<OutboxOptions>?): CorePulseConfig` — ativa outbox EF Core
  - `AddEfCoreInbox<TContext>(Action<InboxOptions>?): CorePulseConfig` — ativa inbox EF Core
- **Dependencies**: Nenhuma
- **Reuses**: N/A (classe nova)

### CorePulseBuilderExtensions (método `AddCorePulse`)

- **Purpose**: Extension method em `IServiceCollection` que instancia `CorePulseConfig`, chama delegate, e registra tudo no DI
- **Location**: `src/CorePulse.Core/Builder/CorePulseBuilderExtensions.cs`
- **Interfaces**:
  - `AddCorePulse(this IServiceCollection, Action<CorePulseConfig>): IServiceCollection`
- **Dependencies**: `CorePulseConfig`
- **Reuses**: `AddCorePulseTelemetry`, `AddCorePulseDashboard`

### MessageBus

- **Purpose**: Implementação concreta de `IMessageBus` que delega ao `ITransport` registrado
- **Location**: `src/CorePulse.Core/Bus/MessageBus.cs`
- **Interfaces**:
  - `Publish<TEvent>(TEvent, CancellationToken)`
  - `Send<TCommand>(TCommand, CancellationToken)`
  - `CreateRequestClient<T, TReply>(...)` → `NotSupportedException`
- **Dependencies**: `ITransport`, `IEnumerable<IConsumerChannel>` (ou similar)
- **Reuses**: `InMemoryTransport.PublishAsync`

---

## Data Models

N/A — sem novos modelos de dados. Reusa `OutboxOptions`, `InboxOptions`, `RabbitMqOptions` existentes.

---

## Error Handling Strategy

| Error Scenario | Handling | User Impact |
|---------------|----------|-------------|
| Nenhum transporte configurado | `InvalidOperationException` em `AddCorePulse` | Build quebra com mensagem clara |
| `AddConsumer` sem transporte | OK — consumer registrado, pipeline monta quando transport existe | Nenhum |
| Transporte duplicado | Último vence (substitui) | Comportamento previsível |

---

## Risks & Concerns

| Concern | Location | Impact | Mitigation |
|---------|----------|--------|------------|
| `CorePulse.Core` referenciar RabbitMQ/EFCore | `CorePulse.Core.csproj` | Todo usuário carregaria dependências não usadas | Extensions em projetos separados; `CorePulse.Core` não referencia transporte/storage |
| `AddEfCoreOutbox<TContext>` força DbContext manual | `CorePulseConfig.cs` | Usuário sem entidades próprias precisa subclassificar | `AddEfCoreOutbox` sem genérico, recebe `ConnectionString` no delegate |
| Nenhum transporte configurado | Runtime | `IMessageBus` sem implementação | `AddCorePulse` valida `TransportType` e lança `InvalidOperationException` |

---

## Tech Decisions

| Decision | Choice | Rationale |
|----------|--------|-----------|
| Transporte default | InMemory | Não requer dependências externas |
| `CorePulseConfig` em `CorePulse.Core` | Sim | Já é o assembly central do framework |
| Extensões em projetos separados | `UseInMemoryTransport` na InMemory, `UseRabbitMq` no RabbitMQ | Usuário só carrega o que usa (mesmo pattern do ASP.NET Core) |
| `AddConsumer` com genéricos | `AddConsumer<THandler, TMessage>(string endpoint)` | Type inference permite chamada limpa |
| `AddEfCoreOutbox` sem genérico | `AddEfCoreOutbox(Action<OutboxOptions>?)` com ConnectionString | Não força DbContext manual |
| `AddEfCoreInbox` sem genérico | `AddEfCoreInbox(Action<InboxOptions>?)` | Mesmo pattern do outbox |
| Validação em `AddCorePulse` | Lança se nenhum transporte configurado | Falha cedo com mensagem clara |
| `CorePulseConfig` expõe `IServiceCollection` | `cfg.Services.AddSingleton(...)` | Extensions em outros projetos podem registrar services |
| Ciclo de vida dos services | Singleton | Transportes e storages são stateless |
