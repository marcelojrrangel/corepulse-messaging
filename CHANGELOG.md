# Changelog

Todos os destaques notáveis do CorePulse serão documentados neste arquivo.

O formato é baseado em [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/) e este projeto adere a [Semantic Versioning 2.0](https://semver.org/lang/pt-BR/).

## [0.1.0] — 2026-07-21

### Adicionado
- E1: Abstrações, Primitivas, Contratos, Contexts, IMessageBus, IConsumer, MessageId, CorrelationId, Headers
- E2-01: Transport SPI (ITransport, IProducer, IConsumerChannel, ITopologyPlanner)
- E2-02: RabbitMQ Producer com publisher confirms (RMQ 7.x), ExchangeDeclarePassive, NoRouteException
- E2-03: RabbitMQ Consumer com bounded channel, backpressure, graceful drain (30s timeout)
- E2-04: DLX/DLQ por convenção com DefaultDlqRouter
- E3: Transporte InMemory completo
- E4: Pipeline IFilter, PipelineBuilder, Pipeline, RetryFilter, CircuitBreaker, RateLimiter, DlqFilter, ConsumePipelineFactory
- E5: Outbox SPI (IOutboxStorage, OutboxMessage, OutboxState), EFCore + Marten providers, Dispatcher
- E6: Inbox SPI (IInboxStorage, InboxMessage, InboxState), InboxFilter, EFCore + Marten providers
- E7: OpenTelemetry nativo (ActivitySources, spans semconv, métricas, propagação W3C traceparent/baggage)
- E8: CLI dotnet-corepulse com info, doctor, metrics, outbox inspect/replay, scaffolding real
- E9: Dashboard Blazor Server embarcado com páginas Home, Timeline, Outbox, DLQ, Metrics
- E10: HelloWorld sample + docker-compose (RabbitMQ, Postgres, Jaeger), documentação PT/EN

### Corrigido
- CA1305 — CultureInfo.InvariantCulture em ToString() no CLI
- DisposeAsync incompleto — IAsyncDisposable verificado antes de IDisposable
- volatile em _producerCreated no MessageBus
- Testes flaky TelemetrySpecs/MetricsSpecs — CollectionDefinition com DisableParallelization

## [Unreleased]

### Segurança
- **Marten CVE upgrade** — Atualizado Marten de 8.0.0 para 8.37.0 para corrigir CVE-2026-45288 (CVSS 9.8)
- **Validação de credenciais RabbitMQ** — guest/guest rejeitado em hosts remotos com mensagem de erro clara
- **Dashboard autenticado por padrão** — RequireAuthentication = true por padrão (fail-closed com 503 se sem ApiKey)
- **Sanitização de exceções** — Mensagens de erro não vazam mais para headers de transporte, spans OTel ou colunas de banco

### Adicionado
- `ExceptionSanitizer` — Utilitário para sanitização segura de mensagens de exceção
- `CONTRIBUTING.md` — Guia de contribuição para a comunidade
- `CODE_OF_CONDUCT.md` — Código de Conduta Contributor Covenant v2.1
- `SECURITY.md` — Política de segurança e processo de reporte de vulnerabilidades
- `DashboardOptions.AllowLocalWithoutAuth` — Permite bypass local para desenvolvimento
- `.github/ISSUE_TEMPLATE/` — Templates para bug reports e feature requests

### Alterado
- `DashboardOptions.RequireAuthentication` — default alterado de `false` para `true`
- `DashboardEndpointExtensions` — Lógica fail-closed + env var `COREPULSE_DASHBOARD_AUTH=false`
- `Spectre.Console` — Atualizado de 0.50.0 para 0.55.0 para compatibilidade com Marten 8.37

### Added

- **E4-01 — IFilter<TContext> e Pipeline Builder**
  - `IFilter<TContext>` (`Send(TContext, IFilter, CancellationToken)`) — decorator-like, AOT-friendly (ADR-002)
  - `IPublishFilter<T>`, `IConsumeFilter<T>`, `ISendFilter<T>` — markers por tipo de contexto
  - `LeafFilter<TContext>` — filtro terminal abstrato
  - `Pipeline<TContext>` — encadeamento invocado via `SendAsync`
  - `PipelineBuilder<TContext>` — `Use(filter)` + `UseTerminal(filter)` + `Build()`
  - `IPipelineConfigurator<TContext>` + `PipelineConfigurator<TContext>` — API fluente configurável
  - 6 testes: ordem A.B.C in/out, short-circuit (skip downstream), empty noop, builder preserva ordem, configurator fluente, pipeline construído com 3 filtros

- **E3-01 — Transporte InMemory + Clock Virtual**
  - `InMemoryTransport : ITransport` (Capacidades: PubSub+DeferredDelivery+PublisherConfirms, 16MB max)
  - `InMemoryOptions` (Latency, PrefetchCount, MaxConcurrentConsumers, PreserveOrderPerPartition, TrackRedeliveries)
  - `InMemoryQueue` interno: backlog + DLQ + snapshots (para TestHarness)
  - `ITestClock` + `SystemClock` (produção) + `VirtualClock` (testes) — abstrai o tempo
  - `VirtualScheduler`: agendamentos postergados até `AdvanceBy/AdvanceTo` fired em ordem por instante (determinístico, sem Task.Delay)
  - `IFaultInjector` + `TransientThrower` (injeta `TransientOperationException` N vezes) — para BDD de retry/redelivery
  - `InMemoryConsumerChannel.DeliverOnceAsync` exposto para pull determinístico em testes
  - `InMemoryTransport.DeliverOneAsync(channel, ct)` — helper público do TestHarness
  - `TransientOperationException : TransientMessagingException` (concreta, para fault injection)
  - `InternalsVisibleTo("CorePulse.UnitTests")` no InMemory — acesso a internals em testes
  - 8 testes: publish/consume básico, virtual clock agenda/avança, DelayUntil completa após advance, ordem respeitada, fault injection depleta contador, DLQ move, topologia idempotente + DLQ, conflito topology

- **E2-01 — SPI de Transporte (Ports)**
  - `ITransport`: raiz do provedor (Name, Capabilities, StartAsync, StopAsync, CreateProducerAsync, CreateConsumerAsync, CreateTopologyPlannerAsync) — implementado pelos adapters RabbitMQ/InMemory/…
  - `IProducer`: PublishAsync/SendAsync → `DeliveryReceipt` (com `DeliveryTag`)
  - `IConsumerChannel` (`IAsyncDisposable`): OnMessage (AsyncEvent), AcknowledgeAsync, NackAsync(requeue), StartAsync/StopAsync
  - `ITopologyPlanner`: DeclareEndpointAsync (idempotente, lança `TopologyConflictException` em mismatch), DeclareDlqAsync, DeleteEndpointAsync
  - `DeliveredMessage`: payload + Headers + DeliveryTag + Endpoint + RedeliveryCount + ReceivedAt
  - `AsyncEvent<TEventArgs>`: helper para disparo assíncrono de handlers (`Func<T,Task>`) compatível netstandard2.0
  - `TopologyConflictException`: conflito de `EndpointKind` ao re-declarar
  - 7 testes de conformance (lifecycle/factories, producer receipt, OnMessage+ack, nack+requeue, DeclareEndpoint idempotente, DLQ associada, conflito topology)

- **E1-03 — IMessageBus + IConsumer<T> + IRequestClient<T>**
  - `IMessageBus`: Publish<TEvent> (`where T : Message, IEvent`), Send<TCommand> (`where T : Message, ICommand`), CreateRequestClient<TReq,TReply> e CreateRequestClient<TReq>
  - `IConsumer<T>` (single method `Consume(IConsumeContext<T>, CancellationToken)`) + `IConsumer` non-generic marker para registro DI
  - `IRequestClient<TRequest>` (não-tipado em resposta) + `IRequestClient<TRequest, TReply>` (tipado) com `RequestAsync`
  - `RequestClientOptions` (Timeout, ExclusiveReplyQueue, ResponseCacheSize) — record imutável
  - Exceções: `TransientMessagingException` (base abstract) + `RequestTimeoutException`, `BusinessDomainException`, `PoisonMessageException`
  - 6 testes (Publish aceita IEvent, Send aceita ICommand, CreateRequestClient tipado, timeout lança RequestTimeoutException herda Transient, IConsumer interface exatamente 1 método, Consume invoca método com ctx)

- **E1-04 — Contexts + ITransportCapabilities**
  - `IContextBase` (MessageId, CorrelationId, Headers, Endpoint, CancellationToken) — porta polimórfica p/ filtros genéricos
  - `IPublishContext<T>` / `ISendContext<T>` (`SetHeader`, `ReplyTo`, `Destination`)
  - `IConsumeContext<T>` (`Message`, `ReceiveTimestamp`, `DeliveryAttempt`, `Acknowledge`, `Negate`, `Fault`)
  - `EndpointSpec` (record com `Name`, `Kind`, `Persistent`, `Temporary`), `EndpointKind` enum (Event/Command/Request/Reply/DeadLetter)
  - `ITransportCapabilities` + `TransportCapabilities` base (SupportsPublisherConfirms, SupportsDeferredDelivery, SupportsPubSub, MaxMessageSizeBytes etc.)
  - `DeliveryTag`/`DeliveryReceipt` readonly structs com equality
  - `IMessageEnricher` hook (ponto de extensão para E7-03 telemetria)
  - Polyfills `CompilerFeatureRequired`/`SetsRequiredMembers` (habilita `required` em netstandard2.0)
  - 6 testes de conformance (consume metadata/publish headers/send routing/capabilities fallback/correlation compartilhada/ack-negate-fault)

- **E1-02 — Contratos de mensagem**
  - `Message` (abstract record) com `MessageId`, `CorrelationId`, `Headers`, `CreatedAt`, `SourceId` via init — defaults não-nulos gerados automaticamente
  - Marker interfaces vazias: `ICommand`, `IEvent`, `IReply`, `IRequest<TReply> where TReply : IReply`
  - `Headers.Empty` factory + `HeadersJsonConverter` (System.Text.Json) para round-trip de mensagens
  - Polyfill `IsExternalInit` em netstandard2.0 (habilita `init` + records)
  - 8 testes unitários (Command/Event/Request/Reply/Headers/CreatedAt/NewId)

- **E1-01 — Primitivas base de Abstractions**
  - `MessageId`: readonly struct determinístico via `FromSource` (SHA256→Guid) + aleatório via `NewGuid`
  - `CorrelationId`: readonly struct propagável entre operações
  - `Headers` + `HeadersBuilder`: coleção imutável case-sensitive com chaves reservadas W3C (`traceparent`, `tracestate`, `baggage`) e CorePulse (`corepulse-message-id`, `corepulse-correlation-id`, `corepulse-tenant`, `corepulse-partition-key`)
  - `IMessageIdGenerator` + `DefaultMessageIdGenerator`: estratégia trocável (DI-friendly)
  - 17 testes unitários xUnit + FluentAssertions cobrindo os 5 cenários BDD da história E1-01
- Infraestrutura de build: `Directory.Build.props` (SourceLink, deterministic, warnings-as-errors), `Directory.Packages.props` (Central Package Management), `.editorconfig`, `.gitattributes`, `.gitignore`
- Solução `CorePulse.slnx` (.NET 10 SDK) com projetos `CorePulse.Abstractions` (netstandard2.0) e `CorePulse.UnitTests` (net10.0/net8.0)
- Documentos de produto: `docs/prd.md`, `docs/architecture.md`, `docs/stories/` (27 histórias BDD executáveis Reqnroll)
- `README.md`, `LICENSE` (Apache 2.0)