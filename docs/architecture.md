# Arquitetura Técnica — CorePulse

**Produto:** CorePulse — Framework .NET 10 de Mensageria, Observável, Open-Source
**Versão do Documento:** 1.0.0
**Autor:** Aria (AIOX Architect)
**Data:** 2026-07-14
**Status:** Draft — alinhado ao `docs/prd.md` v1.0.0
**Épics cobertos:** E1–E10

---

## 1. Visão Arquitetural Geral

### 1.1 Diagrama de Containers (ASCII)

```
                                ┌─────────────────────────────────────────────────────┐
                                │                  APPLICATION HOST                    │
                                │      (Generic Host / ASP.NET Core  /  Worker)        │
                                └─────────────────────────────────────────────────────┘
                                                          │
                                                          │  DI / IMessageBusBuilder
                                                          ▼
        ┌─────────────────────────────────────────────────────────────────────────────┐
        │                             CAMADA DOMAIN / ABSTRACTIONS                    │
        │   CorePulse.Abstractions  ( netstandard2.0 )                                │
        │   IMessageBus · Message · ICommand · IEvent · IRequest · IReply             │
        │   IConsumer<T> · IConsumeContext<T> · IPublishContext<T> · ISendContext<T>  │
        │   Headers · MessageId · CorrelationId · ITransportCapabilities             │
        └─────────────────────────────────────────────────────────────────────────────┘
                                                          │  contratos
                                                          ▼
        ┌─────────────────────────────────────────────────────────────────────────────┐
        │                                  CAMADA CORE                                 │
        │   CorePulse.Core  ( net10.0 ; net8.0 )                                       │
        │   ┌────────────────┐  ┌────────────────┐  ┌───────────────────┐            │
        │   │  Pipeline      │  │  Dispatcher    │  │  Configuration    │            │
        │   │ IFilter<TCtx>  │  │  (Consume /    │  │  IMessageBusBuilder│           │
        │   │  Middleware    │  │   Request /    │  │  IOptions bindings  │           │
        │   │  Registry      │  │   Outbox)      │  │                   │            │
        │   └────────────────┘  └────────────────┘  └───────────────────┘            │
        │   ┌────────────────┐  ┌────────────────┐  ┌───────────────────┐            │
        │   │  Retry / DLQ    │  │  Inbox filter  │  │  CorePulseHost     │           │
        │   │  Redelivery    │  │  Idempotência  │  │  IHostedService    │           │
        │   └────────────────┘  └────────────────┘  └───────────────────┘            │
        └─────────────────────────────────────────────────────────────────────────────┘
            │  Ports (SPI)            │  Ports (SPI)            │  Ports (SPI)
            ▼                         ▼                         ▼
  ┌───────────────────────┐  ┌──────────────────────┐  ┌───────────────────────────┐
  │  CAMADA TRANSPORT      │  │  CAMADA STORAGE      │  │  CAMADA OBSERVABILITY     │
  │  (Adapter)             │  │  (Adapter)           │  │  (Adapter)                │
  │                        │  │                       │  │                           │
  │ Transports.RabbitMQ    │  │ Storage.EFCore        │  │ Observability.Telemetry   │
  │  · ITransport           │  │  · IOutboxStorage    │  │  · ActivitySource         │
  │  · IProducer           │  │  · IInboxStorage     │  │    "CorePulse.Messaging"  │
  │  · IConsumerChannel    │  │  · SqlServer/Npgsql   │  │    "CorePulse.Outbox"    │
  │  · ITopologyPlanner     │  │  · SKIP LOCKED/-...   │  │  · Metrics (Meter)       │
  │  · DLX/DLQ convenção    │  │                       │  │  · IMessageEnricher      │
  │                        │  │ Storage.Marten        │  │  · AddCorePulseTelemetry │
  │ Transports.InMemory   │  │  · schema cp.*        │  │                           │
  │  · TestHarness         │  │  · transactional      │  │                           │
  │  · ITestClock (virtual)│  │                       │  │                           │
  └───────────────────────┘  └──────────────────────┘  └───────────────────────────┘
            │                                                  ▲
            │                                                  │ hooks
            ▼                                                  │
  ┌───────────────────────────────────────────────────────┐   │
  │            CAMADA UX / FERRAMENTAL                     │───┘
  │  Tools.Cli  ( dotnet-corepulse )  → Spectre.Console    │
  │      · new consumer / producer · doctor · outbox …     │
  │  Dashboard  ( Blazor Server embarcado )                │
  │      · MapCorePulseDashboard() · métricas · DLQ view   │
  │  Testing   ( TestHarness para Reqnroll )               │
  └───────────────────────────────────────────────────────┘
            │                                          │
            ▼                                          ▼
  ┌───────────────────────┐                ┌────────────────────────┐
  │  Samples              │                │  Docs  ( DocFX, PT/EN ) │
  │  samples/HelloWorld   │                │  GitHub Pages          │
  │  docker-compose:      │                │                        │
  │  RabbitMQ+Postgres+   │                │                        │
  │  Jaeger+App           │                │                        │
  └───────────────────────┘                └────────────────────────┘
```

### 1.2 Princípios Arquiteturais

| Princípio | Aplicação no CorePulse | Porquê |
|-----------|------------------------|--------|
| **Clean Architecture** | Dependências sempre apontam para dentro (`Abstractions` é o polo mais estável). Transportes, storages e telemetria são adaptadores externos jamais referenciados por `Core`. | Permite trocar RabbitMQ por Kafka, ou EF Core por Marten, sem tocar em código de domínio/infra do consumidor. |
| **SOLID** | `IMessageBus` como abstração minimal (ISP); filtros têm responsabilidade única (SRP); extensões via composição (OCP); `IOutboxStorage` permite múltiplas implementações (LSP); `IMessageBusBuilder` é facade fluent (DIP). | Manutenção incremental; novos recursos = novos filtros/adaptadores, não refatoração. |
| **Inversion of Control / DI** | Todo componente resolve dependências via `Microsoft.Extensions.DependencyInjection`. Não há `new` de transports no código de app. Facilita teste, lifetime e troca de implementação. | Vida útil consistente; shutdown gracioso coordenado pelo `IHostApplicationLifetime`. |
| **Composition over Inheritance** | Pipeline é composto por `IFilter<TContext>` encadeados, não por herança de `MessageBusBase`. Filtros = decorators. | Reutilização sem hierarquia frágil; ordem configurável por declaração. |
| **Ports & Adapters (SPI)** | `ITransport`, `IProducer`, `IConsumerChannel`, `ITopologyPlanner`, `IOutboxStorage`, `IInboxStorage`, `IMessageEnricher` são ports. Cada adapter (`Transports.RabbitMQ`, `Storage.EFCore`) implementa um port. | Isola tecnológica específica; testabilidade com `InMemory` e `TestHarness`. |
| **Convenção sobre configuração** | Routing de mensagens por tipo → exchange/fila com nome derivado (`OrderCreated` → `order-created` exchange topic / `order-created` queue); DLQ `{queue}_error` automática. | Reduz boilerplate; rota previsível para migrantes MassTransit. |
| **Idempotência por design** | Toda mensagem possui `MessageId` (GUID determinístico quando possível); Inbox dedupe por `(MessageId, Endpoint)`; producer idempotente via Outbox transactional. | At-least-once com exactly-once-effect sem depender de broker transacional. |
| **Observabilidade desde a linha 1** | `ActivitySource` declarado em `CorePulse.Core`; nenhum span criado em adapter que não esteja previsto em semconv; métricas via `System.Diagnostics.Metrics`. | Custo baixo de adoção; uniformidade entre times; dados comparáveis no Jaeger/Tempo. |
| **AOT-friendly** | Reflexão mínima nos caminhos quentes; registros via source generator opcional; `PublishAot` testado em sample. | Sobreviver à tendência AOT do .NET 10 (NFR-16). |
| **Backwards-compatibility das abstrações** | `Abstractions` em `netstandard2.0` e com política de breaking-change zero pós-v1.0. | Consumidores legados (libs em netstandard2.0) podem referenciar o framework. |

### 1.3 Justificativas (tracing das decisões)

1. **Por que `Abstractions` separado em netstandard2.0?** Permite libs de domínio compartilhado entre .NET Framework legado e .NET 10 referenciarem `IMessageBus` sem puxar implementações pesadas. Adotantes migram incrementalmente (E1). NFR-13.
2. **Por que pipeline unificado (`IFilter<TContext>`) e não interceptadores por reflexão?** Composição declarativa, ordenação previsível, sem reflection — alinhado a AOT e testável. ADR-002.
3. **Por que Outbox por polling `SKIP LOCKED`?** Custo operacional baixo, sem infra CDC extra (Kafka Connect/Debezium), robusto a múltiplas instâncias sem lock central. CDC fica para v2.0. ADR-003.
4. **Por que Inbox por composite key `(MessageId, Endpoint)`?** Mesma mensagem pode ser consumida por >1 consumer sem deadlock; tolerante a rota diferente. ADR-004.
5. **Por que Blazor Server embarcado e não SPA separada?** Reuso do host ASP.NET Core; sem node build; deploy único; CORS resolvido por default. ADR-008.
6. **Por que Reqnroll como cidadão oficial?** Specs de behavior válidas como documentação viva e regressão para retry/DLQ/outbox — áreas onde bugs custam caro em produção. ADR-009.
7. **Por que Apache 2.0 + CLA + DCO?** Garante proteção de patentes para adotantes corporativos e proveniência rastreável — crítica para fintechs migrando de MassTransit comercial. ADR-007. NFR-18.

---

## 2. Estrutura de Pacotes e Camadas

### 2.1 Projetos da solução `CorePulse.sln`

| Projeto | TFM | Responsabilidade | Depende de |
|---------|-----|------------------|------------|
| `src/CorePulse.Abstractions` | `netstandard2.0` | Contratos do domínio: `IMessageBus`, `Message`, `ICommand`, `IEvent`, `IRequest`, `IReply`, `IConsumer<T>`, `IConsumeContext<T>`, `IPublishContext<T>`, `ISendContext<T>`, `Headers`, `MessageId`, `CorrelationId`, `ITransportCapabilities`, `MessageId`/`CorrelationId` (strongly-typed). | — (apenas `Microsoft.Bcl.AsyncInterfaces` para netstandard2.0) |
| `src/CorePulse.Core` | `net10.0`; `net8.0` | Pipeline `IFilter<TContext>`, `IPipeline` composition, `MessageDispatcher`, `RequestReplyCoordinator`, `IMessageBusBuilder` + DI extensions, `CorePulseHost` (`IHostedService`), `ActivitySource` providers. | `Abstractions` |
| `src/CorePulse.Transports.RabbitMQ` | `net10.0`; `net8.0` | Adapter `RabbitMQ.Client`: `ITransport`, `IProducer` (publisher confirms), `IConsumerChannel` (prefetch + ack/nack), `ITopologyPlanner` (declare-idempotente), DLX/DLQ por convenção, reconexão com backoff. | `Abstractions`, `Core` |
| `src/CorePulse.Transports.InMemory` | `net10.0`; `net8.0` | Adapter puro gerenciado; `Channel<T>` por destinação; `ITestClock` virtual injetável; latência programável; faults forçados. TestHarness. | `Abstractions`, `Core` |
| `src/CorePulse.Storage.EFCore` | `net10.0`; `net8.0` | `IOutboxStorage`, `IInboxStorage` sobre EF Core (`Microsoft.EntityFrameworkCore.SqlServer` ou `Npgsql.EntityFrameworkCore.PostgreSQL`); migrations; `SKIP LOCKED` (Postgres) / `READPAST` (SqlServer). | `Abstractions`, `Core`, `EFCore` |
| `src/CorePulse.Storage.Marten` | `net10.0`; `net8.0` | `IOutboxStorage`, `IInboxStorage` sobre Marten/PostgreSQL; schema `cp.*`; saga store futuro. | `Abstractions`, `Core`, `Marten` |
| `src/CorePulse.Observability.Telemetry` | `net10.0`; `net8.0` | `ActivitySource` ("CorePulse.Messaging", "CorePulse.Outbox"); `Meter` ("CorePulse.Messaging"); ext methods `AddCorePulseTelemetry()`; `IMessageEnricher`. | `Abstractions`, `Core`, `OpenTelemetry.*` |
| `src/CorePulse.Tools.Cli` | `net10.0` | Tool global `dotnet-corepulse` (Spectre.Console): `new consumer`, `new producer`, `doctor`, `outbox inspect/replay`, `metrics`, `info`, `--json`. | `Abstractions`, `Core`, `Spectre.Console` |
| `src/CorePulse.Dashboard` | `net10.0` | Componentes Blazor Server; `AddCorePulseDashboard()`; `MapCorePulseDashboard("/corepulse")`; páginas: timeline, DLQ, outbox backlog, métricas, search por `MessageId`/`CorrelationId`. | `Abstractions`, `Core`, `Observability.Telemetry` |
| `src/CorePulse.Testing` | `net10.0`; `net8.0` | `TestHarness` para BDD/Reqnroll: bootstrap in-memory determinístico, asserts de mensagens, `ITestClock`, fakes de `IOutboxStorage`. | `Abstractions`, `Core`, `Transports.InMemory` |
| `tests/CorePulse.UnitTests` | `net10.0` | Unit tests puros (xUnit + FluentAssertions) sobre `Abstractions`, `Core`, filtros. | todos os `src` |
| `tests/CorePulse.Specs` | `net10.0` | Features Reqnroll (Gherkin) + Testcontainers (RabbitMQ, Postgres, SqlServer). BDD-first. | `Testing`, `src` |
| `tests/CorePulse.IntegrationTests` | `net10.0` | Integration tests com containers Testcontainers (caminhos cross-adapter). | `src` |
| `samples/HelloWorld` | `net10.0` | Producer + Consumer + `docker-compose` (RabbitMQ + Postgres + Jaeger + app). Quickstart. | `src` (NuGet local) |
| `docs/` | — | DocFX, PT/EN, guide migração MassTransit → CorePulse. | — |

### 2.2 Diagrama de dependências entre projetos (ASCII)

```
                  ┌────────────────────────────────────────────────────┐
                  │            CorePulse.Abstractions                  │
                  │  (netstandard2.0 — polo mais estável, sem deps)     │
                  └────────────────────────────────────────────────────┘
                                 ▲             ▲            ▲            ▲
                                 │             │            │            │
            ┌────────────────────┴──┐  ┌───────┴──────┐  ┌──┴─────────┐  │
            │  CorePulse.Core       │  │ Testing      │  │ Dashboard  │  │
            │  (pipeline,middleware)│  │ (TestHarness)│  │            │  │
            └──────────┬────────────┘  └──────┬───────┘  └─────┬──────┘  │
                       │                      │                │         │
        ┌──────────────┼──────────────┐       │ InMemory       │         │
        │              │              │       │                │         │
  ┌─────┴──────┐ ┌─────┴─────┐ ┌─────┴─────┐  │                │         │
  │Transports. │ │Transports.│ │Observability│            ┌───┴──────┐  │
  │RabbitMQ    │ │InMemory   │ │.Telemetry │            │Tools.Cli │  │
  └─────┬──────┘ └─────┬─────┘ └─────┬─────┘            └──────────┘  │
        │              │              │                                  │
        │              │              │                                  │
        │              │              │  ┌────────────────────┐          │
        │              │              └──┤ Storage.EFCore     │◄─────────┤
        │              │                 │ Storage.Marten     │          │
        │              │              ┌──┴────────────────────┘          │
        │              │              │                                  │
        ▼              ▼              ▼                                  ▼
  ┌───────────────────────────────────────────────────────────────────────────┐
  │                      samples/HelloWorld  +  tests/*                       │
  │              (consomem via pacote NuGet local / ProjectReference)          │
  └───────────────────────────────────────────────────────────────────────────┘
```

**Regras de dependência enforced (CI via ArchUnitNET, NFR-15):**

- `Abstractions` **não depende de ninguém** (apenas BCL + `Microsoft.Bcl.AsyncInterfaces`).
- `Core` depende apenas de `Abstractions` + BCL + MS DI abstractions (`Microsoft.Extensions.DependencyInjection.Abstractions`).
- Adapters (`Transports.*`, `Storage.*`, `Observability.*`) dependem de `Core` + `Abstractions`. **Nunca** dependem entre si.
- `Tools.Cli` e `Dashboard` dependem de `Core` + `Abstractions` + `Observability.Telemetry`. Não dependem de transports/storages concretos (binding feito pelo app via `IMessageBusBuilder`).
- `Abstractions` jamais referencia `Microsoft.Extensions.*` concreto além do mínimo (`DependencyInjection.Abstractions`, `Logging.Abstractions`, `Options`).
- **Zero dependências circulares** — verificado em CI.

---

## 3. Componentes Core (detalhe)

### 3.1 `IMessageBus` — barramento abstrato

**Responsabilidade:** primitiva central de mensageria. Provê `Publish`, `Send`, `CreateRequestClient`, e (internamente) o registro de consumers. É a única facede exposta ao código de aplicação.

**Interface pública (resumo):**

```csharp
public interface IMessageBus
{
    Task Publish<T>(T message, IPublishContext<T> context, CancellationToken ct = default)
        where T : class, IEvent;
    Task Send<T>(T command, ISendContext<T> context, CancellationToken ct = default)
        where T : class, ICommand;
    IRequestClient<T> CreateRequestClient<T>(CancellationToken ct = default)
        where T : class, IRequest;
    // lifecycle gerenciado pelo CorePulseHost
}
```

**Dependências:** `ITransport` (resolvido por DI), `IFilterRegistry`, `IMessageIdGenerator`, ActivitySource `CorePulse.Messaging`, `IOutboxDispatcher` (opcional).

**Lifecycle:** `Singleton` por padrão (segmentos robustos); `ITransport` também singleton mas com factories internas thread-safe.

**Fluxo de execução ( Publish ):**
1. `MessageId`/`CorrelationId` atribuídos se ausentes (`IMessageIdGenerator`).
2. `IPublishContext<T>` criado, preenchido com Headers + tracing current (`Activity.Current`).
3. Pipeline de **publish filters** executado: `TelemetryFilter` → `OutboxFilter` (se outbox habilitado) → `RetryFilter` → `TransportPublishFilter`.
4. Transport publica (ou persiste no outbox) e retorna `MessageDelivery` com `DeliveryTag`.
5. Span `messaging.publish` fechado.

---

### 3.2 Pipeline de Middleware — `IFilter<TContext>`

**Responsabilidade:** composição cross-cutting (retry, outbox, telemetry, redelivery, circuit breaker, inbox, business) de forma ordenada, declarativa e testável. Único mecanismo de extensão em runtime — sem reflection.

**Interfaces públicas:**

```csharp
public interface IFilter<in TContext> where TContext : IContextBase
{
    Task Send(TContext context, IFilter<TContext> next, CancellationToken ct);
}

public interface IPublishFilter : IFilter<IPublishContext> { }
public interface IConsumeFilter : IFilter<IConsumeContext> { }
public interface ISendFilter    : IFilter<ISendContext>    { }
```

**Ordem default (publish):**

```
UseTelemetry → UseOutbox → UseRetry → UseConcurrencyLimit → TransportPublish
```

**Ordem default (consume):**

```
UseTelemetry → UseInbox → UseConcurrencyLimit → UseRetry → UseRedelivery → UseCircuitBreaker → Consumer
```

**Composição no builder (exemplo DSL):**

```csharp
cfg.UseTelemetry()
   .UseOutbox<EFCoreOutboxStorage>()
   .UseRetry(r => r.Exponential(TimeSpan.FromMilliseconds(50), TimeSpan.FromSeconds(5)).Jitter())
   .UseCircuitBreaker(cb => cb.Threshold(5).Cooldown(TimeSpan.FromSeconds(30)))
   .UseInbox<EFCoreInboxStorage>();
```

**Por que filters e não interceptadores/behaviors (mediatr-like)?** Ver ADR-002. Resumidamente: ordem explícita, sem reflexão, sem resolução de container interna, AOT-friendly.

**Dependências:** `IFilterRegistry` (mapeamento tipo-contexto → lista ordenada). Pipeline aplicado por `MessageDispatcher` antes/depois do handler.

**Fluxo (consume):**

```
Transport receive → IConsumeContext<T> → Pipeline (UseTelemetry → UseInbox → ...) → IConsumer<T>.Consume
                                                                  └─ next.Send() em cadeia
```

---

### 3.3 Transport SPI — Ports

**Responsabilidade:** definir o contrato que todo adapter de transporte implementa. Permite que RabbitMQ, InMemory e (futuro) Kafka/ASB sejam intercambiáveis.

**Interfaces públicas (resumo):**

```csharp
public interface ITransport
{
    ITransportCapabilities Capabilities { get; }
    ValueTask<IProducer> CreateProducerAsync(CancellationToken ct);
    ValueTask<IConsumerChannel> CreateConsumerAsync(ConsumerEndpoint endpoint, CancellationToken ct);
    ValueTask<ITopologyPlanner> CreateTopologyPlannerAsync(CancellationToken ct);
    ValueTask StartAsync(CancellationToken ct);
    ValueTask StopAsync(CancellationToken ct);
}

public interface IProducer
{
    ValueTask<DeliveryReceipt> PublishAsync(IPublishContext context, CancellationToken ct);
    ValueTask<DeliveryReceipt> SendAsync(ISendContext context, CancellationToken ct);
}

public interface IConsumerChannel : IAsyncDisposable
{
    event AsyncEvent<DeliveredMessage> OnMessage;
    ValueTask AcknowledgeAsync(DeliveryTag tag, CancellationToken ct);
    ValueTask NackAsync(DeliveryTag tag, bool requeue, CancellationToken ct);
}

public interface ITopologyPlanner
{
    ValueTask DeclareEndpointAsync(EndpointSpec spec, CancellationToken ct);
    ValueTask DeclareDlqAsync(EndpointSpec spec, CancellationToken ct);
}

public interface ITransportCapabilities
{
    bool SupportsPublisherConfirms { get; }
    bool SupportsDeferredDelivery { get; }
    bool SupportsPriorities { get; }
    bool SupportsTransactions { get; }
    long? MaxMessageSizeBytes { get; }
}
```

**Capacidades negociadas:** `Core` consulta `ITransportCapabilities` antes de aplicar features (ex.: `UseRedelivery` exige `SupportsDeferredDelivery`, senão fallback para outbox-scheduled).

**Dependências:** Os adapters dependem do driver nativo (RabbitMQ.Client / nada) e da `Abstractions`.

---

### 3.4 Outbox — `IOutboxStorage` / `IOutboxDispatcher`

**Responsabilidade:** persistir mensagens a serem publicadas no mesmo commit transacional do estado de negócio (at-least-once garantido), retomando em crash. O dispatcher, como `IHostedService`, faz polling concorrente com locking SQL.

**Interfaces:**

```csharp
public interface IOutboxStorage
{
    ValueTask EnqueueAsync(OutboxMessage msg, IDbTransaction tx, CancellationToken ct);
    ValueTask<IReadOnlyList<OutboxMessage>> LeaseAsync(int batchSize, CancellationToken ct);  // SKIP LOCKED
    ValueTask MarkDispatchedAsync(OutboxMessage msg, CancellationToken ct);
    ValueTask<int> PurgeAsync(DateTime olderThan, CancellationToken ct);
}

public interface IOutboxDispatcher : IHostedService
{
    TimeSpan PollInterval { get; set; }
    int BatchSize { get; set; }
    int MaxConcurrency { get; set; }
}
```

**Esquema tabela (comum EF Core / Marten):**

```sql
-- cp_outbox_messages
id                 UUID         PRIMARY KEY
message_id         UUID         NOT NULL      -- correlation id
correlation_id     UUID
endpoint           VARCHAR(256) NOT NULL      -- destino (exchange/queue)
type               VARCHAR(512) NOT NULL      -- nome do tipo fully qualified
payload            JSONB / NVARCHAR(MAX) NOT NULL
headers            JSONB / NVARCHAR(MAX) NOT NULL
created_at         TIMESTAMPTZ  NOT NULL DEFAULT now()
dispatched_at      TIMESTAMPTZ  NULL
dispatch_attempts  INT          NOT NULL DEFAULT 0
last_error         TEXT         NULL
state              SMALLINT     NOT NULL DEFAULT 0  -- 0=pending, 1=dispatched, 2=dead
```

**Indexes:** `(state, dispatched_at)`, `(message_id)`, `(created_at)`.

**Dispatcher loop:**

```
while !stoppingToken.IsCancellationRequested:
    batch = storage.LeaseAsync(BatchSize)         -- SELECT FOR UPDATE SKIP LOCKED (Postgres)
                                                   -- WITH(READPAST,UPDLOCK) (SqlServer)
    parallel.ForEach(batch, MaxConcurrency):
        try:
            transport.PublishAsync(msg)
            storage.MarkDispatchedAsync(msg)      -- span messaging.outbox.dispatch
        catch ex:
            storage.IncrementAttemptAsync(msg, ex.Message)
            if attempts >= maxAttempts: storage.MarkDeadAsync(msg)   -- DLQ manual para Outbox
    await Task.Delay(PollInterval)
```

**Retention:** job paralelo `IHostedService` roda diário e executa `PurgeAsync(DateTime.UtcNow - retention)` (default 7 dias, configurável).

**Concorrência multi-instância:** garantida por `SKIP LOCKED`/`READPAST` — múltiplos dispatchers nunca pegam a mesma linha. Inbox no consumer ainda atua como rede de segurança contra eventual duplicação (at-least-once → exactly-once-effect).

---

### 3.5 Inbox / Idempotência — `IInboxStorage`

**Responsabilidade:** registrar mensagens já processadas com chave composta para dedup no consumer.

```csharp
public interface IInboxStorage
{
    ValueTask<bool> AlreadyHandledAsync(MessageId id, string endpoint, CancellationToken ct);
    ValueTask MarkHandledAsync(MessageId id, string endpoint, IDbTransaction tx, CancellationToken ct);
    ValueTask<int> PurgeAsync(DateTime olderThan, CancellationToken ct);
}
```

**Esquema:**

```sql
-- cp_inbox_messages
message_id    UUID          NOT NULL
endpoint      VARCHAR(256)  NOT NULL
consumer_id   VARCHAR(128)  NULL        -- opcional, default NULL
received_at   TIMESTAMPTZ   NOT NULL DEFAULT now()
processed_at  TIMESTAMPTZ   NULL
state         SMALLINT      NOT NULL DEFAULT 0  -- 0=received,1=processed
PRIMARY KEY (message_id, endpoint, consumer_id)
```

**Index adicional:** `(received_at)`.

**Fluxo no pipeline (UseInbox filter):**

```
1. ctx.MessageId/Endpoint → storage.AlreadyHandledAsync()
2. Se já handled: short-circuit (não chama next). Logs info "Inbox hit, skipping".
3. Se não: chama next (consumer). Se success → MarkHandledAsync(ctx.MessageId, endpoint) (no mesmo tx se suportado).
4. Em caso de exception, NÃO marca — deixa o transporte redeliver (at-least-once) ou entra na DLQ pelos filtros acima.
```

**Tolerância a crash:** se o crash antes de `MarkHandled`, a re-entrega reprocessa o handler. Handlers devem ser idempotentes ao nível de efeito. Inbox elimina duplicação de *ações externas observáveis* se o handler integra com `MarkHandled` no mesmo tx de efeito.

**Retention:** igual ao outbox (default 7 dias, configurável).

---

### 3.6 Retry / Redelivery

**Responsabilidade:** retentar consumo sob falha transitória; redelivery adia re-entrega sem perder idempotência.

**Filtros:**

- `UseRetry` — aplica política exponencial **in-memory** (sem nova round-trip ao broker). Adequado para falhas transitórias.
- `UseRedelivery` — agenda re-entrega via Delayed Exchange (RabbitMQ) ou fila delayed no InMemory. Mantém idempotência via Inbox.

**Política default:**

```
Retry: 5 tentativas, backoff exponencial 50ms base × 2^n + jitter(20%)
Redelivery: 3 entregas com delays [10s, 30s, 2min]
Após esgotar → nack com requeue=false → DLQ
```

**Polly interoperabilidade:** exposto `IPolicyAdapter` para quem quiser usar `Polly.Retry` direct (deps opcional, não referenciada por default).

**Categorias de erro (ver §9.1):**

| Categoria | Comportamento |
|-----------|---------------|
| Transient (timeout broker, deadlock SQL) | RetryPolicty applies |
| Poison (desserialização, esquema inválido) | Não retentar → DLQ direto |
| Business (`DomainException`) | Não retentar → DLQ (configurável: suprimir) |

---

### 3.7 DLQ / Poison

**Responsabilidade:** rotear mensagens venenosas para fila/queue específica para diagnóstico e reprocessamento manual (via CLI `outbox replay` ou via transporte).

**RabbitMQ (convenção):**
- Cada queue declarada ganha `x-dead-letter-exchange = {queue}.dlx`.
- `ITopologyPlanner` declara exch DLX tipo `direct` + queue `{queue}_error`.
- Após `maxAttempts` no filtro `UseRetry` → `nack(requeue=false)` → broker roteia por `x-death`.
- Mensagem em `{queue}_error` com header `x-death` contendo histório.

**InMemory:**
- Fila virtual por endpoint: `{endpoint}_error`.
- `IOutboxStorage` em caso de `MarkDead` oferece queue paralela para inspeção.

**Política de poison (não retentar):**
- Desserialização falha → `PoisonException` → bypass filtro Retry → DLQ.
- `IInboxStorage` não marcado (permite reprocessar após fix).

---

### 3.8 OpenTelemetry

**Responsabilidade:** instrumentação native com semconv OTel mensageria (stable semconv). Sem patch manual por parte do adotante.

**ActivitySources:**

| Source | Propósito |
|--------|-----------|
| `CorePulse.Messaging` | Spans lifecycle de mensagens |
| `CorePulse.Outbox` | Spans de dispatcher/lease/mark |
| `CorePulse.Inbox` | Spans de dedup (verbose opt-in) |

**Spans (semconv mensageria):**

| Span name | Attributes (sample) |
|-----------|---------------------|
| `{dest_kind} create` | `messaging.system`, `messaging.destination.name`, `messaging.operation.type=create` |
| `{dest_kind} publish` | + `messaging.message.id`, `messaging.message.size`, `messaging.destination.kind` |
| `{dest_kind} send` | (idem, command) |
| `{dest_kind} receive` | + `messaging.destination.partition.id` |
| `{dest_kind} process` | + `messaging.consumer.name`, error if any |
| `{dest_kind} settle` | + `messaging.settlement.kind=ack\|nack` |
| `outbox enqueue` | `cp.outbox.id`, `cp.outbox.endpoint` |
| `outbox lease` | `cp.outbox.batch_size`, `cp.outbox.attempt` |
| `outbox dispatch` | trace context propagation via headers |
| `outbox purge` | `cp.outbox.purged_rows` |

**Métricas (`System.Diagnostics.Meters`):**

| Metrica | Tipo | Unit |
|---------|------|------|
| `messaging.duration` | Histogram | ms |
| `messaging.produced.count` | Counter | msg |
| `messaging.consumed.count` | Counter | msg |
| `messaging.dlq.count` | Counter | msg |
| `messaging.inflight.count` | UpDownCounter | msg |
| `cp.outbox.backlog` | UpDownCounter | msg |
| `cp.outbox.dispatch.duration` | Histogram | ms |
| `cp.retry.attempts` | Counter | n |

**Propagação:** W3C `traceparent` + `baggage` injetados em `Headers` (`traceparent`, `tracestate`, `baggage`) no `IPublishContext.DefaultHeaders`. Adapter extrai corretamente.

**Ponto de extensão:**

```csharp
public interface IMessageEnricher
{
    void Enrich(Activity span, IContextBase context);  // adicionar attrs específicos do tenant/ambiente
}
```

Default enricher adiciona `tenant.id` (se `Headers["x-tenant"]` presente) e `messaging.correlation.id`.

**Configuração adotante:**

```csharp
builder.Services.AddCorePulseTelemetry(o => {
    o.AddOtlpExporter();                // OTLP ao Jaeger/Tempo/Collector
    o.AddPrometheusExporter(scrapePath: "/metrics");
});
```

Adicionar CorePulse NÃO remove nada de OTel SDK já presente — same `TracerProvider` extendido.

---

### 3.9 Configuration — `IMessageBusBuilder` (fluente)

**Responsabilidade:** ponto único de configuração, binding `IOptions<CorePulseOptions>` + extensões por adapter.

```csharp
public interface IMessageBusBuilder
{
    IMessageBusBuilder UseRabbitMQ(Action<RabbitMqOptions> cfg);
    IMessageBusBuilder UseInMemory(Action<InMemoryOptions> cfg);
    IMessageBusBuilder AddOutbox<TStorage>(Action<OutboxOptions> cfg) where TStorage : IOutboxStorage;
    IMessageBusBuilder AddInbox<TStorage>(Action<InboxOptions> cfg)  where TStorage : IInboxStorage;
    IMessageBusBuilder AddConsumer<TConsumer>() where TConsumer : class, IConsumer;
    IMessageBusBuilder AddConsumer(Type consumerType);
    IMessageBusBuilder AddRequestClient<TRequest>(Action<RequestClientOptions> cfg = null);
    IMessageBusBuilder ConfigurePipeline(Action<IPipelineConfigurator> cfg);
}
```

Extension methods no `Microsoft.Extensions.Hosting`:

```csharp
public static IServiceCollection AddCorePulse(this IServiceCollection s, Action<IMessageBusBuilder> cfg);
```

**Bindings via IOptions:**

| Options | Validado | Source |
|---------|----------|--------|
| `CorePulseOptions` | Validate(...) | `CorePulse` section |
| `RabbitMqOptions` | Validate conexões, topologia | `CorePulse:RabbitMQ` |
| `InMemoryOptions` | Validate delay ranges | `CorePulse:InMemory` |
| `OutboxOptions` | retention≥1min, batch≥1 | `CorePulse:Outbox` |
| `InboxOptions` | idem | `CorePulse:Inbox` |
| `TelemetryOptions` | bridge to OTel SDK | `CorePulse:Telemetry` |

---

### 3.10 `CorePulseHost` — `IHostedService`

**Responsabilidade:** orquestrar ciclo de vida: transport `StartAsync`, consumers registration, `OutboxDispatcher` start, gracioso shutdown.

```
StartAsync:
  1. ITopologyPlanner.DeclareEndpointAsync( todos endpoints conhecidos )
  2. ITransport.StartAsync()
  3. Para cada registered consumer, CreateConsumerAsync() → OnMessage += MessageDispatcher
  4. OutboxDispatcher.StartAsync()
  5. activitySource.NotifyStart

StopAsync( IHostApplicationLifetime.ApplicationStopping ):
  1. Para aceitar novos OnMessage → ChannelCompleter
  2. Aguarda inflight (timeout configurable: 30s default) → GracefulDrain
  3. OutboxDispatcher.StopAsync() → finalizar batch em curso
  4. Transport.StopAsync()
  5. Spans flush
```

**Gracioso drain:** fila interna por consumer tem `Channel.Complete()` que aguarda mensagens em processamento; após timeout, mannack com `requeue=true` para o broker devolver à fila (at-least-once recuperado em restart).

---

## 4. Componentes Transport

### 4.1 `CorePulse.Transports.RabbitMQ`

**Binding:** `RabbitMQ.Client` 7.x.

**Topology por convenção:**

| Mensagem | Exchange | Routing key | Queue |
|----------|----------|-------------|-------|
| `IEvent` (Publish) | `{type-short-name}` (topic) | `#` / namespaces como `orders.created` | 1 queue por consumer, bound com `#` |
| `ICommand` (Send) | `{type-short-name}` (direct) | `{correlation-or-default}` | `{type-short-name}.queue` (1 instância) |
| `IRequest` (req/reply) | como command + reply-to ephemeral `amq.rabbitmq.reply-to` | — | ephemeral queue |

**Publisher confirms:** habilitado por default (`PublisherConfirmation = true`). `IProducer.PublishAsync` aguarda `BasicAcks` (timeout default 5s). Em timeout → tratado como `TransientException` → filtro Retry.

**Mandatory publishes:** `Mandatory=true` + `BasicReturn` handler → exception `NoRouteException` (sinaliza config errada).

**Consumer:**
- `ConsumerPool` com `MaxConcurrentConsumers` configurável (default = `Environment.ProcessorCount * 2`).
- `PrefetchCount` default 64 (configurável).
- `BasicAck` após handler success e inbox gravado.
- `BasicNack(requeue=false)` em poison → DLX roteia para `{queue}_error`.
- `BasicNack(requeue=true)` em transient + retry interno já esgotado reservado para integrações externas (Polly).

**DLX/DLQ por convenção:** cada queue declarada com `x-dead-letter-exchange = "{queue}.dlx"`. `ITopologyPlanner.DeclareDlqAsync` cria `direct` exchange `{queue}.dlx` + queue `{queue}_error`, bind por routing key `"{queue}"`.

**Reconexão:** `ConnectionFactory` `AutomaticRecoveryEnabled=true`, com topologia recovery habilitado. Em desconexão对学生, log + break circuit (filtroCB) e backoff exponencial no reconectar do channel.

**Propagação w3c:** headers `traceparent`, `tracestate`, `baggage` extraídos no `DeliveredMessage` → `IConsumeContext.Headers`.

**Tarefas do `ITopologyPlanner` (declare-idempotente):**
- `ExchangeDeclarePassive` antes de `Declare` para detectar divergência.
- Detecção de mismatch type (ex.: tentar declarar `fanout` em exchange existente como `topic`) gera `TopologyConflictException` communicate fix ao operador.

### 4.2 `CorePulse.Transports.InMemory`

**Canais por destinação:**
- `ConcurrentDictionary<string, Channel<DeliveredMessage>>`.
- Ordering preservada dentro do endpoint (single-writer por channel).
- Concorrência consumidor tem limite por `PrefetchCount` (simulado).

**`ITestClock` (Clock virtual injetável):**
- `ITestClock.AdvanceTo(DateTime)` / `Advance(TimeSpan)`.
- Scheduler + scheduled redelivery ficam travados até `Advance()` → testes determinísticos de retry/timeout.

**Latência programável:** `InMemoryOptions.Latency = TimeSpan.FromMilliseconds(50)` (default 0). Para testes de timeout.

**Faults forçados (para BDD):**

```csharp
var harness = new TestHarness()
    .WithFault<FaultTransientThrower>(typeof(PaymentAuthorizedEvent), times: 2);
harness.Bus.Publish(new PaymentAuthorizedEvent{...});
await harness.Assert.Consumed<PaymentAuthorizedEvent>(within: TimeSpan.FromSeconds(1));
await harness.Assert.Retry(times: 2);
await harness.Assert.NotInDlq<PaymentAuthorizedEvent>();
```

Tests determinísticos: nenhum `Task.Delay` externo; o clock controla tudo.

---

## 5. Componentes Storage

### 5.1 `CorePulse.Storage.EFCore`

**Providers suportados:** `Microsoft.EntityFrameworkCore.SqlServer` 8.x/10.x, `Npgsql.EntityFrameworkCore.PostgreSQL` 8.x/10.x.

**DbContext:**

```csharp
public class CorePulseDbContext : DbContext
{
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage>  InboxMessages  => Set<InboxMessage>();
    protected override void OnModelCreating(ModelBuilder mb) {
        mb.ApplyCorePulseOutbox();
        mb.ApplyCorePulseInbox();
    }
}
```

**Migrations:** separadas por provider (`Migrations/SqlServer`, `Migrations/Postgres`) — não unificadas por comprometer sintaxe.

**Dispatcher locking strategy:**

```sql
-- PostgreSQL (SKIP LOCKED)
SELECT * FROM cp_outbox_messages
WHERE state = 0 AND dispatched_at IS NULL
ORDER BY created_at
LIMIT $batch
FOR UPDATE SKIP LOCKED;

-- SQL Server (READPAST + UPDLOCK)
SELECT TOP ($batch) * FROM cp_outbox_messages WITH (UPDLOCK, READPAST)
WHERE state = 0 AND dispatched_at IS NULL
ORDER BY created_at;
```

**Outbox + Inbox no mesmo DbContext:** a integração com o usuário é "escreva sua transação normally + `dbContext.AddRange(msg)`". Registro da mensagem no outbox faz parte da mesma transação do EF Core.

**Indexes:** como em §3.4/§3.5 já listado.

**Retry counters:** `dispatch_attempts` incrementado a cada loop. Estado `2=dead` após `max_attempts` → mensagem fica imutável para inspeção/replay.

### 5.2 `CorePulse.Storage.Marten`

**Schema:** `cp.*` (schema Postgres dedicado).

**Tabela equivalente — Marten** trata `OutboxMessage` e `InboxMessage` como documentos JSONB. Em produção, preferimos tabela relacional custom炙ada via `MultiTenancyWith catalogsSchema` quando performance crítica; doc table storage como fallback flexível.

**Transactional guarantee:** Marten sessions (DocumentSession) usam a mesma DbTransaction do NpgsqlConnection. `SaveChangesAsync()` faz o commit atômico do estado de negócio + enqueue outbox.

**Saga store futuro (v1.2):** mesma infra de outbox/inbox é base para Saga state — Aria já reserva tipos `ISagaState` em `Abstractions` para evitar breaking change.

---

## 6. Diagramas de Sequência (ASCII)

### 6.1 Publish com Outbox (transactional)

```
App Code            DbContext         IOutboxStorage      OutboxDispatcher     Transport         Consumer   Inbox     Handler
   │                    │                    │                    │                  │                │         │          │
   │ begin tx           │                    │                    │                  │                │         │          │
   │───────────────────►│                    │                    │                  │                │         │          │
   │ BusinessUpdate()   │                    │                    │                  │                │         │          │
   │───────────────────►│                    │                    │                  │                │         │          │
   │ Publish(evt,outbox)│                    │                    │                  │                │         │          │
   │──┐                 │                    │                    │                  │                │         │          │
   │  │ UseOutbox filter│                    │                    │                  │                │         │          │
   │  │► EnqueueAsync(msg,tx)│              │                    │                  │                │         │          │
   │  │────────────────────────────────────►│                    │                  │                │         │          │
   │  │◄─────────────────────────────────── │ ok                  │                  │                │         │          │
   │◄─┘                                       │                    │                  │                │         │          │
   │ commit tx          │                    │                    │                  │                │         │          │
   │───────────────────►│ (commit persiste estado + cp_outbox...)  │                  │                │         │          │
   │                    │                    │                    │                  │                │         │          │
   │ return (assíncrono)│                    │                    │                  │                │         │          │
   │                    │                    │                    │                  │                │         │          │
   │                    │                    │      poll loop     │                  │                │         │          │
   │                    │                    │◄───────────────────│                  │                │         │          │
   │                    │                    │ LeaseAsync(batch)  │                  │                │         │          │
   │                    │                    │ (SKIP LOCKED)      │                  │                │         │          │
   │                    │                    │───────────────────►│ (rows marcadas leased)            │         │          │
   │                    │                    │◄───────────────────│                  │                │         │          │
   │                    │                    │                    │ PublishAsync(msg)│                │         │          │
   │                    │                    │                    │─────────────────►│                │         │          │
   │                    │                    │                    │◄───── ack broker │                │         │          │
   │                    │                    │                    │ MarkDispatchedAsync            │         │          │
   │                    │                    │◄───────────────────│                  │                │         │          │
   │                    │                    │                    │                  │ deliver (OnMessage)      │          │
   │                    │                    │                    │                  │──────────────►│         │          │
   │                    │                    │                    │                  │               │ UseInbox │          │
   │                    │                    │                    │                  │               │────────►│          │
   │                    │                    │                    │                  │               │ ok      │          │
   │                    │                    │                    │                  │               │ handler.Consume(ctx)│
   │                    │                    │                    │                  │               │────────────────────►│
   │                    │                    │                    │                  │               │◄───────────────────│
   │                    │                    │                    │                  │               │ MarkHandledAsync     │
   │                    │                    │                    │                  │               │────►│              │
   │                    │                    │                    │                  │ ack           │      │              │
   │                    │                    │                    │                  │◄──────────────│      │              │
```

### 6.2 Consume com Retry + DLQ

```
Transport.OnMessage → Dispatcher → [Telemetry] → [Inbox] → [RetryLoop]
                                                                    │
                                                              Consumer.Consume
                                                                    │
                                                            ┌─── ok ? ───┐
                                                            │             │
                                                          ok            throw
                                                            │             │
                                                       ack return      captured
                                                                            │
                                                                   RetryPolicty.Apply
                                                                            │
                                                                       sleep (jitter)
                                                                            │
                                                                  next.Send(retry N)
                                                                            │
                                                                      attempts >= max
                                                                            │
                                                                   nack(requeue=false)
                                                                            │
                                                                   broker → DLX
                                                                            │
                                                                        {queue}_error
                                                                            │
                                                                  (logs DLQ metrics++)

PoisonException (deserialize/invalid) ─► bypass Retry ─► nack(requeue=false) → DLQ
```

### 6.3 Request/Reply

```
Requester                          RequestClient<T>           Transport          Replier (consumer)
   │                                    │                          │                     │
   │ CreateRequestClient<T>()           │                          │                     │
   │───────────────────────────────────►│                          │                     │
   │                                    │ build reply-to ephemeral │                     │
   │ request.Send(payload)              │                          │                     │
   │───────────────────────────────────►│ correlationId = Guid.New ─►                     │
   │                                    │ headers: reply-to        │                     │
   │                                    │─────────────────────────►│ PublishAsync        │
   │                                    │                          │────────────────────►│
   │                                    │ register TaskCompletionSource                   │
   │                                    │   (keyed by CorrelationId)│                     │
   │ await reply                         │                          │                     │
   │                                    │                          │   reply correlation │
   │                                    │                          │◄─────────────────── │
   │                                    │◄─────────────────────────│  reply msg          │
   │                                    │ complete TCS             │                     │
   │◄───────────────────────────────────│                          │                     │
   │ await result   │
```

Timeout default 30s → `RequestTimeoutException`; configurável em `RequestClientOptions.Timeout`.

### 6.4 OTel trace completo (producer → consumer)

```
[Producer service]                                                  [Consumer service]
Activity: CorePulse.Messaging / publish create ─┐
  attrs: messaging.system=rabbitmq             │ traceparent: 00-<traceId>-<spanId>-01
  messaging.operation.type=publish              │
  messaging.destination.name=order-created      │
  messaging.message.id=...                      │
  messaging.message.size=120                   │
                                                │ publish (with traceparent header)
                                                ▼
                                  ┌──── broker / queue ────┐
                                  └────────────────────────┘
                                                │
                                                │ receive
                                                ▼
Activity: CorePulse.Messaging / receive ───────┐
  attrs: messaging.operation.type=receive      │
  propagated traceId from header               │
                                                │
Activity: CorePulse.Messaging / process         │
  attrs: messaging.consumer.name=OrderConsumer │
  messaging.destination.name=order-created     │
  SpanLinks: [publish]                         │ ← link para span de publicação
                                                │
Activity: CorePulse.Messaging / settle          │
  attrs: messaging.settlement.kind=ack          │
                                                │
Linked: outbox enqueue + outbox dispatch        │
  (se outbox habilitado)                        │
Spans mostrados no Jaeger como uma árvore distribuída com mesmo traceId.
```

---

## 7. Architecture Decision Records (ADRs)

### ADR-001 — Transport-agnostic via SPI ports/adapters

**Context:** CorePulse precisa suportar RabbitMQ, InMemory, Kafka (v1.1) e Azure Service Bus (v1.1) sem alterar código de aplicação. MassTransit faz isso via topologia de transport concepts, elegantes mas acoplados à ênfase de mensageria AMQP.

**Decision:** Definir ports (`ITransport`, `IProducer`, `IConsumerChannel`, `ITopologyPlanner`, `ITransportCapabilities`) em `Abstractions`, com adapters separados em projetos distintos. `Core` nunca referencia adapter concreto; binding feito via DI + `IMessageBusBuilder`.

**Consequences:**
- (+) Kafka/ASB adicionáveis sem mudanças no Core.
- (+) Apps trocam transporte via config (sem recompilar handlers).
- (+) Testes com `InMemory` determinístico.
- (−) Features especificas do broker (ex.: Kafka transactions) precisam de abstração negociada via `ITransportCapabilities` ou extensão.

**Alternatives:**
- Abordagem "transport concepts" estilo MassTransit — poderosa mas complexa e acoplada a AMQP.
- Abstrações muito finas (`IBus.Publish<T>()` only) — gera leaks de features por adapter.

---

### ADR-002 — Pipeline de middleware com `IFilter<T>` (vs interceptors/behaviors)

**Context:** Cross-cutting (retry, outbox, telemetry, circuit breaker, redelivery, inbox) precisa ser composto, ordenável, testável.

**Decision:** Pipeline unificado baseado em `IFilter<TContext>` com `next` explícito (decorator-like). Registro e ordem no `IPipelineConfigurator`.

**Consequences:**
- (+) Ordem explícita, verificável no log.
- (+) Composição AOT-friendly (sem reflexão de decorator assembly).
- (+) Reusável para publish/consume/send.
- (−) Verbosidade VR para casos simples — mitigada com defaults.

**Alternatives:**
- Interceptors MediatR pipeline (`IPipelineBehavior<T,R>`) — reflexão na resolução; ordem implícita.
- Pipeline baseado em eventos (`PrePublish`, `PostPublish`) — dificulta fluxo com retries.

---

### ADR-003 — Outbox via polling `SKIP LOCKED` (vs CDC, vs triggers)

**Context:** At-least-once publishing com consistência transacional. Não queremos infra extra no MVP (Kafka Connect, Debezium).

**Decision:** `IOutboxStorage` com dispatcher `IHostedService` fazendo `SELECT ... FOR UPDATE SKIP LOCKED` (Postgres) / `WITH (UPDLOCK, READPAST)` (SqlServer) em batch. CDC reservado para v2.0.

**Consequences:**
- (+) Zero infra extra; só DB e app.
- (+) Suficiente para throughput moderado (até ~1k msg/s por instância).
- (+) Múltiplas instâncias seguras sem lock central.
- (−) Latência de publish fica limitada ao polling interval (default 250ms, ajustável).
- (−) Polling gera carga contínua; mitigado com polling adaptativo.

**Alternatives:**
- CDC via Debezium/SqlServer CDC — robusto, mas infra pesada para MVP.
- DB triggers publicando — alto acoplamento broker/DB; frágil em restore.

---

### ADR-004 — Inbox/Idempotência por Composite Key `(MessageId, Endpoint[, ConsumerId])`

**Context:** Mesma `MessageId` pode ser desejada por múltiplos consumers (pub/sub). Idempotência só no `MessageId` global quebra pub/sub.

**Decision:** Chave composta `(MessageId, Endpoint)`. `ConsumerId` opcional para casos onde mais de um consumer do mesmo tipo coexistem na mesma fila com semântica distinta.

**Consequences:**
- (+) Pub/sub correto; cada consumer idempotente independentemente.
- (+) Tolerante a re-roteamento entre endpoints.
- (−) Mais espaço de storage (uma linha por MessageId×Endpoint).

**Alternatives:**
- Idempotência só no `MessageId` — quebra pub/sub (1 consumer bloqueia outro).
- Idempotência no nível do handler manual — ad-hoc, sem observabilidade.

---

### ADR-005 — OpenTelemetry semconv nativo desde a linha 1

**Context:** Times instrumentam mensageria manualmente, gerando dados inconsistentes em Jaeger/Tempo.

**Decision:** Instrumentação nativa em `Core` / `Observability.Telemetry`, seguindo **stable semconv mensageria** OTel. Nenhum adaptador de OpenTelemetry SDK é dependência obrigatória do app — opt-in via `AddCorePulseTelemetry()`.

**Consequences:**
- (+) Adotantes não instrumentam; out-of-the-box observável.
- (+) Compatível com Prometheus/Grafana/Jaeger/Tempo comum.
- (−) Semconv ainda evolui; camada `IMessageEnricher` adicionada para versionar.

**Alternatives:**
- Tag custom por time → caos de naming.
- OpenTelemetry sem OCR — força consumo de SDK pesado sempre.

---

### ADR-006 — TFMs: net10.0 + net8.0 LTS; abstrações em netstandard2.0

**Context:** Adotantes corporativos ainda em .NET 8 LTS; elegemo .NET 10 para diferenciação/performance. Libs legadas em netstandard2.0.

**Decision:**
- `Abstractions`: `netstandard2.0` (compatibilidade máxima).
- Implementações (`Core`, `Transports.*`, `Storage.*`, `Observability.*`): `net10.0; net8.0`.
- CLI / Dashboard / Testing: `net10.0` (DX modern).

**Consequences:**
- (+) Adotantes .NET 8 LTS podem usar sem atualizar.
- (+) Abstrações consumíveis por libs em netstandard2.0/.NET Framework.
- (−) Esforço de multi-target nos source generators.

**Alternatives:**
- Somente `net10.0` — exige adotantes migrarem agora.
- `netstandard2.1` para Abstractions — exclui .NET Framework.

---

### ADR-007 — Apache 2.0 + CLA + DCO

**Context:** MassTransit virou comercial; fintechs temem forks restritivos.

**Decision:** Apache 2.0 (com proteção de patentes), CLA corporativo para contribuições significantes, DCO (`Signed-off-by`) em todos commits.

**Consequences:**
- (+) Adocação corporativa segura.
- (+) Compatibilidade voraz com eventuais deps Apache 2.0.
- (−) Sobrecarga de revision de CLAs — mitigado com CLA Assistant.

**Alternatives:**
- MIT — sem proteção de patentes.
- LGPL — restrições de linking.

---

### ADR-008 — Blazor Server embarcado para dashboard (vs SPA, vs Avalonia)

**Context:** Dashboard deve ser runtime observability, fácil de embedar no host ASP.NET Core existente, sem build JS separado.

**Decision:** Componente RCL `CorePulse.Dashboard` Blazor Server com extension `MapCorePulseDashboard("/corepulse")`. Sem node, sem http separado.

**Consequences:**
- (+) Deploy único; reusar auth do host.
- (+) Sem bundler JS pipeline.
- (−) Real-time limited por SignalR stream; OK para escala de ops internas.

**Alternatives:**
- SPA React/Angular — infra extra; CORS; build JS.
- Avalonia nativa — ótimo para rich client desktop, mas perde alvo web-ops.

---

### ADR-009 — Reqnroll + Testcontainers como cidadão oficial de testes (BDD-first)

**Context:** Comportamentos críticos (retry, DLQ, outbox, inbox) sofrem regressões frequentes; unit_tests cobrem estrutura mas não comportamento cross-adapter.

**Decision:** `tests/CorePulse.Specs` com Reqnroll (Gherkin) + Testcontainers (RabbitMQ, Postgres, SqlServer). Specs são source-of-truth de comportamento e documentação viva.

**Consequences:**
- (+) Specs servem de doc e regressão para migrantes.
- (+) Bugs de produção capturados cedo como novas features.
- (−) Pipeline mais lento (containers).

**Alternativas:**
- Apenas xUnit — perde Gherkin legible para ops/qa.
- SpecFlow (decessor) — Reqnroll é o fork vivo OSS.

---

### ADR-010 — Source generators opcional para AOT-friendliness (futuro)

**Context:** `PublishAot` do .NET 10 não tolera reflexão em código hot. CLI/Dashboard não são AOT-relevantes, mas libs consumers podem publicar AOT.

**Decision:** Source generator opcional (`CorePulse.SourceGenerator`, futuro pós-MVP) que gera metadados de tipo e `IConsumer<T>` registration sem reflexão. Mantido opt-in para evitar complexidade no MVP.

**Consequences:**
- (+) Compatível com AOT quando pronto.
- (+) Reduce startup time via eliminação de reflexão.
- (−) Aumenta surpresa do adotante ("cadê minha reflexão?").

**Alternatives:**
- Reflection-only → incompatível com AOT (NFR-16 broken).
- ILTrimming manual — frágil.

---

### ADR-011 — DI-first configuration via `IMessageBusBuilder` fluente

**Context:** Configuração de mensageria costuma ser mágica (topology auto, reflection para find consumers). Adotantes expressam host_configuração.

**Decision:** `IServiceCollection.AddCorePulse(b => b.UseRabbitMQ(...).AddOutbox(...).AddConsumer<T>())` is entrance. Bindings via `IOptions<T>`, validadas em startup.

**Consequences:**
- (+) Configuração explícita em código, version-able, testável.
- (+) Composição natural em apps com Generic Host.
- (−) Configuração possível somente via código + `IOptions` (~JSON).

**Alternatives:**
- Attribute scanning only — mágico, opacity alto.
- YAML custom — fonte externa de erros.

---

## 8. DSL Fluente de Configuration

### 8.1 Setup básico — RabbitMQ + Outbox EF Core (Postgres)

```csharp
// Program.cs — Worker Service
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddDbContext<CorePulseDbContext>(opt =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));

builder.Services.AddCorePulse(b => b
    .UseRabbitMQ(r => {
        r.Connections = ["amqp://guest:guest@localhost:5672"];
        r.PrefetchCount = 64;
        r.PublisherConfirms = true;
        r.Topology.ConventionNaming = NamingConvention.KebabCase;
    })
    .AddOutbox<EFCoreOutboxStorage>(o => {
        o.PollInterval  = TimeSpan.FromMilliseconds(250);
        o.BatchSize     = 100;
        o.MaxConcurrency = 8;
        o.Retention      = TimeSpan.FromDays(7);
        o.DbContextType  = typeof(CorePulseDbContext);
    })
    .AddInbox<EFCoreInboxStorage>(o => {
        o.Retention = TimeSpan.FromDays(7);
    })
    .AddConsumer<OrderCreatedConsumer>()
    .AddConsumer<PaymentFailedConsumer>()
    .AddRequestClient<CheckInventory>(rc => rc.Timeout = TimeSpan.FromSeconds(15))
    .ConfigurePipeline(p => p
        .UseTelemetry()
        .UseOutbox()
        .UseRetry(r => r.Exponential(50, TimeSpan.FromSeconds(5)).Jitter(0.2).MaxAttempts(5))
        .UseCircuitBreaker(cb => cb.Threshold(5).Cooldown(TimeSpan.FromSeconds(30)))
        .UseInbox()
    )
);

builder.Services.AddCorePulseTelemetry(t => {
    t.AddOtlpExporter();
    t.AddPrometheusExporter("/metrics");
});

builder.Services.AddCorePulseDashboard();

var app = builder.Build();

app.UseCorePulseDashboard();  // mapa "/corepulse"
app.Run();
```

### 8.2 Setup InMemory para testes

```csharp
// em TestsSetup.cs
var services = new ServiceCollection();
services.AddCorePulse(b => b
    .UseInMemory(o => {
        o.Latency = TimeSpan.FromMilliseconds(50);
        o.EnableFaultInjection = true;
    })
    .AddConsumer<OrderCreatedConsumer>()
    .ConfigurePipeline(p => p
        .UseTelemetry()
        .UseInbox<InMemoryInboxStorage>()
        .UseRetry(r => r.Constant(50ms, attempts: 3))
    )
);

_harness = services.BuildTestHarness();
await _harness.StartAsync();

await _harness.Bus.Publish(new OrderCreated { Id = Guid.NewGuid() });
await _harness.Assert.Consumed<OrderCreated>(within: 1.Seconds());
await _harness.Assert.NotInDlq<OrderCreated>();
```

### 8.3 Setup com múltiplos transportes (multi-bus)

```csharp
// Two buses: orders via RabbitMQ; telemetry-command via InMemory
builder.Services.AddCorePulse("orders", b => b
    .UseRabbitMQ(...).AddOutbox<EFCoreOutboxStorage>()
    .AddConsumer<OrderConsumer>()
);

builder.Services.AddCorePulse("ops", b => b
    .UseInMemory()
    .AddConsumer<HealthCheckConsumer>()
);

// resolution:
public class MyService
{
    private readonly IMessageBus _orders;
    private readonly IMessageBus _ops;
    public MyService(IMessageBusKeyed keyed) {
        _orders = keyed.Get("orders");
        _ops    = keyed.Get("ops");
    }
}
```

> Nota: keyed DI é nativo em .NET 8+ via `IKeyedServiceProvider`. Políticas de routing entre buses não são MVP; o adotante escolhe bus por uso.

### 8.4 Consumidor declarado via `[Consume<T>]` (attribute) ou via builder

**Via attribute (source generator future; fallback via reflection para MVP):**

```csharp
[Consume(typeof(OrderCreated), Endpoint = "order-created")]
public class OrderCreatedConsumer : IConsumer<OrderCreated>
{
    public Task Consume(IConsumeContext<OrderCreated> ctx, CancellationToken ct)
    {
        // handler
        return Task.CompletedTask;
    }
}

// Registration:
builder.Services.AddCorePulse(b => b
    .UseRabbitMQ(...)
    .AddConsumersFromAssembly(typeof(OrderCreatedConsumer).Assembly)  // scanning via attribute
);
```

**Via builder (explícita):**

```csharp
builder.Services.AddCorePulse(b => b
    .UseRabbitMQ(...)
    .AddConsumer<OrderCreatedConsumer>(cfg => {
        cfg.Endpoint        = "order-created";
        cfg.PrefetchCount   = 32;
        cfg.Retry.Policy     = RetryPolicy.Exponential(50ms, 5s).MaxAttempts(5);
        cfg.Dlq.MaxAttempts = 5;
    })
);
```

---

## 9. Tratamento de Cross-Cutting Concerns

### 9.1 Tratamento de exceções

Três categorias determinam comportamento do pipeline:

| Categoria | Exceção base (.Core) | Retry? | DLQ? | Inbox marca? |
|-----------|---------------------|--------|------|--------------|
| **Transient** | `TransientMessagingException` (timeout, lock, broker disconnect) | Sim (UseRetry) | Sim se exceder max | Não (ainda não processado) |
| **Poison** | `PoisonMessageException` (deserialize, quant schema, size exceeded) | Não (bypass) | Imediatamente | Não (replayable via CLI) |
| **Business** | `BusinessDomainException` (lançada por handler) | Não (default) | Sim (configurável: suprimir → ack silencioso) | Sim se no tx do handler |

**Regras:**
- `UseRetry` captura apenas `TransientMessagingException` e não-categorized exceptions (assumidas transient para DX).
- `IExceptionClassifier` permite customizar classificação (ex.: tratar `SqlException.Number == 1205` como transient).
- Stack trace preservado em `last_error` da outbox e em atributos `exception.*` do span `process`.

### 9.2 Logging estruturado

**Princípios:**
- `ILogger<T>` via DI em todos componentes; nunca `Console.WriteLine`.
- Log scopes para correlation:
  ```csharp
  using var scope = logger.BeginScope(new Dictionary<string, object> {
      ["MessageId"]      = ctx.MessageId,
      ["CorrelationId"]  = ctx.CorrelationId,
      ["Endpoint"]       = ctx.Endpoint
  });
  ```
- Event IDs centralizados em `CorePulseLogEvents` (constantes) — ex.: `OutboxDispatched = 2001`, `DlqPublished = 3004`.
- Níveis: `Trace` (lifecycle de filtros), `Debug` (dispatcher loop), `Information` (eventos de domínio de operação: outbox dispatched, consumer started), `Warning` (retry, redelivery, inbox hit), `Error` (DLQ, dispatcher fail, crash), `Critical` (broker total indisponibility).
- **Segredos nunca loggados.** `IConfiguration` connection strings são sanitizadas (`***@host:port`).
- Trace correlação: logs sempre incluem `traceId`/`spanId` via `ILogger` enrichment (OTel SDK escutando).

### 9.3 Segurança

| Área | Regra |
|------|-------|
| **Connection strings** | Via `IConfiguration` (`ConnectionStrings:RabbitMQ`, `ConnectionStrings:Postgres`). User-secrets em dev. Variable env em prod. Nunca hard-coded. |
| **TLS** | RabbitMQ `ConnectionFactory.Ssl` configurável via `RabbitMqOptions:Tls` (options: server name, cert path, version). |
| **SASL** | Suporte PLAIN/EXTERNAL; mecanismo opt-in. Credenciais como `ICredentials` injetável. |
| **Secrets** | Connection strings nunca serializadas em logs/telemetria; `Redactor` 安価redact em span attrs. |
| **Authn do Dashboard** | Desabilitada por default (opt-in `Dashboard:RequireAuthentication`). Exposes middleware hook para ASP.NET Core auth delgada. |
| **RBAC noCLI** | Sem Ro; local tool. |
| **Headers seguros** | `Headers["Authorization"]` ou similar nunca propagados para logs; lista de `SensitiveHeaders` em constants. |
| **Inbox/Outbox data** | Payload pode conter PII; tabelle são criptografadas em rest via DB encryption (TDE SqlServer / pgcrypto) — guideline docs. |

### 9.4 Resiliência

| Mecanismo | Implementação |
|-----------|---------------|
| **Shutdown gracioso** | `CorePulseHost` observa `IHostApplicationLifetime.ApplicationStopping`. Drena mensagens inflight (default 30s). Timeout configurável. Em timeout, `nack(requeue=true)` para o broker ressincronizar. |
| **Backpressure** | `ConsumerPool` com `MaxConcurrentConsumers` limita parallelismo. Channel interno bounded (`Channel.Bounded(capacity: prefetchCount)`) — bloqueia entrada quando saturado. |
| **Reconexão broker** | RabbitMQ.Client `AutomaticRecoveryEnabled`. Backoff exponencial para re-declare topologia. Em persistente falha, circuit breaker abre (`UseCircuitBreaker`). |
| **DB dispatch recovery** | OutboxDispatcher: falha de lease → log + backoff curto + retry; em DB indisponível, espera (sem DLQ interno do outbox). |
| **Idempotência** | Inbox + Outbox → at-least-once + exactly-once-effect. |
| **Crash mid-publish** | Entre commit Tx e dispatch: mensagem permanece em outbox; dispatcher em restart retorna. |
| **Crash mid-consume** | Sem ack entre handler/consumer → reentrega. Inbox (+ idempotência) protege. |
| **DLQ bulk alert** | Métrica `messaging.dlq.count`rising > threshold → scrape Prometheus → alert. |

### 9.5 Multitenancy

| Suporte | Como |
|---------|------|
| **Identificação do tenant** | Headers padrão `x-tenant-id` (string) + `x-tenant-key` (PartitionKey). |
| **Routing por tenant** | Mensagens podem rodar em bus dedicado por tenant via `IMessageBusKeyed.Get(tenantKey)`. |
| **PartitionKey** | `IPublishContext.PartitionKey` propaga para RabbitMQ routing key suffix (`{exchange}-{partitionKey}`) ou Kafka partition (futuro). |
| **Storage** | EF Core `HasQueryFilter` em `CorePulseDbContext` para outbox/inbox multi-tenant (default disabled; guidado para single-tenant). Para multi-tenant schema-per-tenant, guideline de docs. |
| **Dashboard** | Filtros por tenant em timeline/search. |
| **Telemetria** | `IMessageEnricher` default adiciona `tenant.id` ao span (se header presente). |

---

## 10. Plano de Testes (matriz)

### 10.1 Quatro camadas

| Camada | Quando roda | Stack | Cobre |
|--------|-------------|-------|-------|
| **Unit**              | Cada commit | xUnit + FluentAssertions (`tests/CorePulse.UnitTests`) | Filtros isolados, dispatcher logic, idempotência pura, default policies, headers, abstractions contract conformance |
| **In-memory**         | Cada commit + samples | `CorePulse.Testing.TestHarness` + xUnit (`tests/CorePulse.UnitTests` / `Specs/InMemory`) | Comportamento end-to-end com `InMemory` transport; pipeline full; retry/dlq/outbox/inbox com `ITestClock` determinístico |
| **Container (integration)** | PR / nightly | Reqnroll `.feature` + `Testcontainers` RabbitMQ/Postgres/SqlServer (`tests/CorePulse.Specs`, `tests/CorePulse.IntegrationTests`) | RTL RabbitMQ confirms, DLX routing, SKIP LOCKED real, migrations, reconexão, multi-instância dispatcher |
| **E2E docker-compose** | Nightly | `samples/HelloWorld/docker-compose` + assert script | Lisbon: `docker compose up` < 5min; producer→consumer→outbox→jaeger spans; mensagem entregue; ship pub subflow completo |

### 10.2 Matriz por épico

| Épico | Unit | In-memory | Container | E2E |
|-------|------|-----------|-----------|-----|
| **E1 Abstrações** | ✅ conformance contratos ×3 TFM | — | — | — |
| **E2 RabbitMQ** | (sem adapter pure unit) | ✅ (via interface mocks) | ✅ Testcontainers RabbitMQ: confirms, DLX, reconexão, prefetch | ✅ Hello World stack |
| **E3 InMemory** | ✅ channels/clocks | ✅ TestHarness assertions | — | ✅ Hello World (alt transport) |
| **E4 Pipeline/Retry/DLQ** | ✅ cada filtro isolado | ✅ BDD: "Given handler falhas 2x → retry 2 → consume success" / "Given poison → DLQ" | ✅ RabbitMQ: redelivery with delay | ✅ retry visível no Jaeger |
| **E5 Outbox** | ✅ Lease logic / state machine | ✅ Outbox + InMemory + Dispatcher; crash et simulate | ✅ SKIP LOCKED com múltiplas instâncias; recovery em crash entre commit e dispatch | ✅ dispatcher visível, sparkline backlog |
| **E6 Inbox** | ✅ dedup por composite key | ✅ BDD "publish 3x → consume 1x" | ✅ EFCore + Marten; mesmo message id эндpoint diferentes | ✅ promise idempotência no Hello World |
| **E7 OTel** | ✅ attr/metrics names | ✅ spans gerados com ActivityListener | ✅ exportador OTLP → Jaeger em container | ✅ Hello World mostra trace no Jaeger |
| **E8 CLI** | ✅ argparse Spectre | ✅ doctor simulado (sem broker) | ✅ doctor conectado | — |
| **E9 Dashboard** | ✅ Blazor component unidade | ✅ TestHarness para alimentar dados | — | ✅ acessível no docker-compose (opcional auth) |
| **E10 Docs/Samples** | — | — | — | ✅ CI build docs + sample run + smoke test README commands |

### 10.3 Estratégia Reqnroll + Testcontainers

```
tests/CorePulse.Specs/
├── Features/
│   ├── Outbox/
│   │   ├── OutboxCrashRecovery.feature
│   │   ├── OutboxMultiInstanceNoDuplication.feature
│   │   └── OutboxRetentionCleanup.feature
│   ├── Inbox/
│   │   ├── InboxIdempotency.feature
│   │   └── InboxMultiConsumer.feature
│   ├── Pipeline/
│   │   ├── RetryExponentialJitter.feature
│   │   ├── RedeliveryDelayed.feature
│   │   ├── PoisonImmediateDLQ.feature
│   │   └── CircuitBreakerOpenHalfOpen.feature
│   ├── Transport/
│   │   ├── RabbitMQDlxRouting.feature
│   │   ├── RabbitMQReconnection.feature
│   │   └── RequestReplyTimeout.feature
│   └── Telemetry/
│       ├── TraceparentPropagation.feature
│       └── MetricsExposePrometheus.feature
├── Steps/
│   └── *.cs
├── Hooks/
│   └── TestContainersHook.cs   // sobe RabbitMQ + Postgres + SqlServer no BeforeScenarioTag
└── CorePulse.Specs.csproj
```

Exemplo de feature:

```gherkin
Feature: Inbox Idempotência efetiva
  Como um consumer
  Quero que mensagens repetidas (mesmo MessageId) sejam processadas uma única vez
  Para que efeitos colaterais não sejam duplicados

  Scenario: Mensagem publicada 3x → handler chamado 1x
    Given um consumer OrderCreatedConsumer registrado
    And uma mensagem OrderCreated com MessageId "abc-123"
    When a mensagem é publicada 3x consecutivas
    Then o handler deve ser chamado 1x
    And a métrica "messaging.consumed.count" deve ser 1
    And a inbox deve conter 1 entrada para "abc-123" no endpoint "order-created"
```

---

## 11. Plano de Implantação / Versionamento

### 11.1 Versionamento — SemVer 2.0

| Mudança | Tipo |
|---------|------|
| Breaking change em `Abstractions` (após 1.0) | MAJOR |
| Nova feature em `Core`/Adapter sem breaking | MINOR |
| Bug fix / perf | PATCH |
| Pre-release | `-alpha.N`, `-beta.N`, `-rc.N` |

> **Política pós-v1.0:** `Abstractions` estável por no mínimo 12 meses (sem breaking). Adições via interface default methods quando possível. Breaking eventual exige MAJOR e migration guide.

### 11.2 Branching — Trunk-based + release branches

```
main (always green) ─── feature/* branches de vida curta (<1 semana) ─── PR squash merge
              │
              ├── release/1.0  ← tagada v1.0.0; hotfix cherry-picks denecegáveis
              ├── release/1.1
              └── release/2.0
```

Optamos por **trunk-based** (vs GitFlow) porque o MVP é conduzido em 12 semanas com PRs pequenos e CI forte — feature branches longas viram dívida. Release branches são criadas a partir do tag de release para eventuais hotfix.

### 11.3 CI/CD — GitHub Actions (mínimo)

| Pipeline | Trigger | Steps |
|----------|---------|-------|
| **ci.yml**          | push/PR em `main` | restore → build (`dotnet build -WarnAsError`) → ArchUnitNET deps check → `dotnet test` (unit + in-memory) → coverage report (coverlet, ≥80%) → docs build (DocFX) → quickstart smoke test |
| **integration.yml**  | nightly + label `run:integration` | unit + in-memory + container specs (Reqnroll+Testcontainers) → publicação artefato de traces |
| **e2e.yml**          | nightly | `docker compose up samples/HelloWorld` → run smoke tests (curl producer endpoint, wait consumer grava inbox, assert) |
| **aot.yml**          | nightly | `dotnet publish samples/HelloWorld -r linux-x64 /p:PublishAot=true` → run + smoke |
| **release.yml**      | tag `v*` | build determinístico → pacotes NuGet (+ .snupkg + sourcelink) → publish GitHub Release notes + upload `nuget.org` → docs deploy GitHub Pages |

**ReproducibleBuilds / Deterministic builds:** `<Deterministic>true</Deterministic>`, `<ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>`, `<EmbedUntrackedSources>true</EmbedUntrackedSources>`, SourceLink habilitado, símbolos `.snupkg` publicados.

**Cobertura:** Coverlet coleta por projeto; report合并ado; gate ≥ 80% lines, 70% branches (NFR-14). Persistido em artefato + cobertura HTML publicada em GitHub Pages subpath.

### 11.4 Publicação NuGet

- Pacotes publicados: `CorePulse.Abstractions`, `CorePulse.Core`, `CorePulse.Transports.RabbitMQ`, `CorePulse.Transports.InMemory`, `CorePulse.Storage.EFCore` (SqlServer e Postgres variante via single proj multi-target provider), `CorePulse.Storage.Marten`, `CorePulse.Observability.Telemetry`, `CorePulse.Tools.Cli`, `CorePulse.Dashboard`, `CorePulse.Testing`.
- **Publicação manual v1.0:** release manager executa tag ovarian + clicar em `Publish` da pipeline após sign `nuget.org API KEY` armazenada em GH Secrets. Versões automáticas de pre-release a partir de `main` (公办ada).
- Symbols + source link: adotantes com F12 no Visual Studio vão direto ao source GitHub.
- README de pacote: arquimedo extraído para NuGet via `<PackageReadmeFile>` (`README.md` por projeto).

---

## Apêndice A — Convenções de Naming

| Conceito | Nome (kebab-case default) |
|----------|----------------------------|
| Exchange para `OrderCreated` (event) | `order-created` (topic) |
| Queue para consumer `OrderCreatedConsumer` | `order-created:ordercreatedconsumer` |
| Routing key default event | `order-created.#` |
| Command Send destination | `order-created.cmd` (direct exchange + queue) |
| DLX | `order-created:ordercreatedconsumer.dlx` |
| DLQ queue | `order-created:ordercreatedconsumer_error` |
| Reply-to (ephemeral) | `corepulse.reply.{guid}` auto-delete |

Convenção overridável via `RabbitMqTopologyOptions:NamingConvention` (`KebabCase | SnakeCase | Custom`).

## Apêndice B — Mapeamento MassTransit → CorePulse

| MassTransit | CorePulse |
|-------------|----------|
| `IPublishEndpoint.Publish<T>` | `IMessageBus.Publish<T>` |
| `ISendEndpoint.Send<T>` | `IMessageBus.Send<T>` |
| `IRequestClient<T>` | `IRequestClient<T>` (mesmo nome intencional) |
| `Consumer<T>` + `ConsumeContext<T>` | `IConsumer<T>` + `IConsumeContext<T>` |
| `UseMessageRetry` | `UseRetry(...)` filter |
| `UseInMemoryOutbox` | `UseOutbox<InMemoryOutboxStorage>()` |
| `EntityFrameworkOutbox` | `AddOutbox<EFCoreOutboxStorage>()` |
| `Dead Letter Queue / DLX` | idem com convenção `{queue}_error` |
| `ReceiveEndpoint` | `ConsumerEndpoint` |
| `IHostedService` host lifecycle | `CorePulseHost` |

---

**Gerado por:** Aria (AIOX Architect)
**Alinhado a:** PRD CorePulse v1.0.0, épics E1-E10
**Data:** 2026-07-14
**Revisões:** 1.0.0 — versão inicial; ADRs兮 estavam a ser abertos para revisão pelo PO/Architect review board.

---