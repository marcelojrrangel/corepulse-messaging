# Product Requirements Document — CorePulse

**Produto:** CorePulse — Framework .NET 10 de Mensageria, Observável e Open-Source
**Versão do Documento:** 1.0.0
**Autor:** Morgan (AIOX Product Manager)
**Data:** 2026-07-14
**Status:** Draft
**Template:** AIOX PRD v2.0

---

## Sumário Executivo

O CorePulse é um framework .NET 10 de mensageria distribuída, open-source (Apache 2.0), que substitui o MassTransit em sistemas que exigem abstração de transporte, Outbox/Inbox maduros e OpenTelemetry nativo. Com Clean Architecture, SOLID, testes BDD-first (Reqnroll) e uma app Hello World via Docker, o CorePulse entrega aos times .NET uma alternativa livre e .NET 10-first que cobre publish/subpub, request/reply, retry, DLQ, Outbox/Inbox e observabilidade semconv desde a linha 1. O MVP foca RabbitMQ + InMemory, storages EF Core (SqlServer/Postgres) e Marten, CLI Spectre.Console e Dashboard Blazor Server embarcado.

---

## 1. Visão Geral do Produto

### 1.1 Problem Statement — Dores do Mercado

O ecossistema .NET de mensageria sofreu uma consolidação comercial que prejudica times OSS e empresas que valorizam soberania de código:

| Dor | Impacto |
|-----|---------|
| **MassTransit virou comercial** | A partir da v8/v9, modelos de licenciamento e features restringiram uso livre; times buscam alternativa OSS |
| **NServiceBus é pago** | Licença cara por endpoint; inviável para startups e projetos OSS |
| **Rebus/Wolverine/Brighter cobrem nichos** | Cada um tem gaps: observabilidade nativa, Outbox maduro, suporte .NET 10-first, UI |
| **Observabilidade tratada como add-on** | Times precisam instrumentar manualmente; tracing sem semconv; fica caro e inconsistente |
| **Outbox frequentemente caseiro** | Implementações ad-hoc sem SKIP LOCKED/READPAST, sem retention, sem dispatcher robusto |
| **Documentação ruim / sem Hello World** | Onboarding lento; equipetes reimplantam boilerplate |
| **Fricção no AOT** | Frameworks baseados em reflection pesada quebram com `PublishAot` |

### 1.2 Visão

> **"CorePulse: Mensageria .NET 10-first, observável desde a linha 1, livre para sempre."**

### 1.3 Proposta de Valor

- **OSS Apache 2.0** — sem cláusulas comerciais ocultas; CLA + DCO transparentes
- **.NET 10-first** — alinhado a AOT, source generators e performance atual
- **OpenTelemetry semconv-native desde a linha 1** — `ActivitySource` (`CorePulse.Messaging`, `CorePulse.Outbox`), métricas, tracepropagação traceparent/baggage
- **Outbox/Inbox maduro** — `IOutboxStorage` agnóstico; EF Core (SqlServer/Postgres) + Marten; polling `SKIP LOCKED`/`READPAST`; dispatcher `IHostedService`; cleanup por retention (7 dias)
- **Dashboard Blazor Server + CLI** — observabilidade e operação sem sair do .NET
- **BDD-first** — Reqnroll; 4 camadas de testes (unit, in-memory, container Testcontainers, E2E docker-compose)
- **Abstrações em `netstandard2.0`** — máxima compatibilidade; consumo por libs legadas

### 1.4 Público-Alvo

| Público | Descrição | Necessidade |
|---------|-----------|-------------|
| **Dev Senior .NET** (arquiteto de mensageria) | Decide o stack de mensageria do time | Alternativa OSS sustentável com Outbox/OTel maduro |
| **Dev Pleno .NET** (consumidor do framework) | Implementa producers/consumers no dia a dia | DX simples, documentação rica, samples copia-e-cola |
| **DevOps/Ops** | Opera brokers e observabilidade em produção | Dashboard, métricas semconv, Jaeger/Tempo-ready |
| **QA Engineer** (testes BDD) | Cria specs de behavior | Suporte Reqnroll, container-friendly, Hello World docker |
| **Migrantes do MassTransit** | Times que saem do MassTransit comercial | API familiar, migração incremental, mapping de conceitos |

### 1.5 Diferenciação vs Concorrentes

| Característica | CorePulse | MassTransit v9 | NServiceBus | Rebus | Wolverine | Brighter |
|----------------|-----------|----------------|-------------|-------|-----------|----------|
| **Licença** | Apache 2.0 (OSS puro) | Comercial | Comercial (paga) | MIT | MIT | MIT |
| **.NET 10-first** | ✅ | ❌ (lag) | ❌ | ❌ | ❌ | ❌ |
| **OTel semconv nativo** | ✅ linha 1 | Parcial | Add-on | Add-on | Parcial | Add-on |
| **Outbox maduro** | ✅ SKIP LOCKED + dispatcher + retention | ✅ | ✅ | Parcial | ✅ | ✅ |
| **Inbox/Idempotência** | ✅ | ✅ | ✅ | Parcial | Parcial | ✅ |
| **Kafka 1ª classe (futuro)** | Roadmap v1.1 | ✅ | ✅ | ❌ | ✅ | ❌ |
| **UI (Blazor+CLI)** | ✅ | ❌ | ✅ (pago) | ❌ | ❌ | ❌ |
| **BDD-first (Reqnroll)** | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |
| **AOT-friendly** | ✅ objetivo | ❌ | ❌ | ❌ | Parcial | ❌ |

---

## 2. Objetivos e Métricas de Sucesso

### 2.1 Objetivos do MVP (SMART)

| Objetivo | Descrição (SPECífico, Mensurável, Atingível, Relevante, Temporal) |
|----------|---------------------------------------------------------------|
| **O1 — Release MVP v1.0** | Entregar 10 épics (E1-E10) em até 12 semanas, com cobertura de testes ≥ 80% |
| **O2 — Hello World funcional** | App Hello World via `docker-compose up` em < 5 min, com RabbitMQ + Postgres + Jaeger + app .NET 10 |
| **O3 — Outbox/Inbox em produção-grade** | Dispatcher com `SKIP LOCKED`/`READPAST`, retention configurável, zero mensagem perdida em testes de caos |
| **O4 — Observabilidade completa** | 100% das operações críticas com spans semconv OTel; métricas e logs estruturados |
| **O5 — Publicação NuGet** | Pacotes publicados em nuget.org com versionamento SemVer; símbolos + source link |

### 2.2 KPIs

| KPI | Meta MVP (90 dias pós-release) |
|-----|-------------------------------|
| Downloads NuGet (acumulados) | ≥ 10.000 |
| Stars GitHub | ≥ 500 |
| Issues/PRs da comunidade | ≥ 30 |
| Cobertura de testes | ≥ 80% |
| NPS de DX (survey de adopters) | ≥ 40 |
| Latência publish→consume (P95, in-memory) | < 5 ms |
| Latência publish→consume (P95, RabbitMQ localhost) | < 20 ms |
| Issues críticas abertas | < 5 |

### 2.3 Não-Objetivos do MVP

O que **NÃO** entra no MVP:

- ❌ **Sagas / State Machines** — Fase 2 (v1.2)
- ❌ **Kafka transport** — v1.1
- ❌ **Azure Service Bus transport** — v1.1
- ❌ **Routing Slips / Process Managers** — v2.0
- ❌ **Job Consumers** — v2.0
- ❌ **CDC Outbox (debezium-style)** — v2.0
- ❌ **Suporte a .NET Framework legado** (apenas netstandard2.0 p/ abstrações)
- ❌ **Tela completa de admin do broker** (usar RabbitMQ Management UI; CorePulse foca em observabilidade própria)

---

## 3. Personas

### 3.1 Persona 1: Ricardo — Arquiteto de Mensageria

| Atributo | Descrição |
|----------|-----------|
| **Idade** | 38 anos |
| **Ocupação** | Arquiteto de Software sênior em fintech/midsize |
| **Setup** | .NET 10, RabbitMQ em cluster, Postgres, Jaeger/Tempo |
| **Dor** | MassTransit ficou comercial; precisa de Outbox + OTel maduros sem licença paga |
| **Comportamento** | Decide stack; escreve ADRs; cobra observabilidade semconv |
| **Frustração** | "Não vou pagar por mensageria nem migrar pra Java só por isso." |
| **Valor do CorePulse** | Stack oficial OSS, Outbox robusto, OTel nativo, dashboard |

### 3.2 Persona 2: Marina — Dev Plena Consumidora

| Atributo | Descrição |
|----------|-----------|
| **Idade** | 28 anos |
| **Ocupação** | Dev Full Stack .NET plena |
| **Setup** | VS Code / Rider, .NET 10, Docker Desktop |
| **Dor** | Quer publicar/consumir sem decorar config; precisa de samples e docs |
| **Comportamento** | Implementa producers/consumers; copia samples; pede ajuda no Discord |
| **Frustração** | "Cadê um Hello World que só funciona de primeira?" |
| **Valor do CorePulse** | DX simples, Hello World via docker-compose, docs em PT/EN |

### 3.3 Persona 3: Felipe — DevOps/Ops

| Atributo | Descrição |
|----------|-----------|
| **Idade** | 33 anos |
| **Ocupação** | SRE / DevOps |
| **Setup** | Kubernetes, Prometheus, Jaeger, dashboards Grafana |
| **Dor** | Observabilidade inconsistente; cada time instrumenta diferente |
| **Comportamento** | Cobra spans semconv;-mails de alerta; revisa retenção |
| **Frustração** | "Onde tem o dashboard de DLQ? Como ver mensagens identadas?" |
| **Valor do CorePulse** | Semconv OTel, metricas expostas, Dashboard Blazor objetando em produção |

### 3.4 Persona 4: Beatriz — QA Engineer (BDD)

| Atributo | Descrição |
|----------|-----------|
| **Idade** | 30 anos |
| **Ocupação** | QA Engineer focada em automação de comportamentos |
| **Setup** | Reqnroll, Testcontainers, xUnit |
| **Dor** | Spec de comportamento não fecha com implementação |
| **Comportamento** | Escreve `.feature`; roda pipeline; insiste em "red-green-refactor" |
| **Frustração** | "Os devs disseram que retry funciona, mas não tem BDD." |
| **Valor do CorePulse** | Framework BDD-first: features de DDQ/retry/DLQ são specs primeiro |

---

## 4. Requisitos Funcionais (Epic-level)

### E1: Abstrações Core

**Descrição:** Definição de `IMessageBus`, `Message`/`IEvent`/`ICommand`/`IRequest`/`IReply`, `ConsumeContext`, `PublishContext`, `SendContext`, `IConsumer<T>`, `IRequestClient<T>`, contratos de transport e de pipeline. Pacote `CorePulse.Abstractions` (`netstandard2.0`).

**Valor:** Compatibilidade máxima; base estável p/ todo o framework; facilita migrantes.

**Critérios de aceite (alto nível):**
- Abstrações compilam em `netstandard2.0`, `net8.0` e `net10.0`
- `IMessageBus` suporta `Publish`, `Send`, `CreateRequestClient`, com tipagem genérica
- Não há dependência de nenhuma lib específica de transporte/Banco/Telemetria
- Cobertura de testes unitários ≥ 90% nos contratos

---

### E2: Transporte RabbitMQ

**Descrição:** Implementação `CorePulse.Transport.RabbitMQ` sobre `RabbitMQ.Client`, com topology por convenção (exchanges tipo topic/fanout/direct), consumer pools, prefetch configurável, confirm publisher, DLX/DLQ em dead-letter-exchange.

**Valor:** Broker mais usado no ecossistema OSS .NET; cobre 80% dos casos.

**Critérios de aceite (alto nível):**
- `Publish`/`Send`/`Request` funcionais com confirmação de broker
- Consumer pool com `PrefetchCount` configurável e concorrência segura
- Dead-letter-exchange + DLQ por fila; respeita `x-death` header
- Testes de integração com Testcontainers (RabbitMQ) verdes
- Reconexão automática e failover de nó testados

---

### E3: Transporte InMemory (testes/desenv)

**Descrição:** `CorePulse.Transport.InMemory` puro gerenciado, ideal para testes unitários e desenvolvimento local. Sem broker externo.

**Valor:** Loop de feedback rápido; testes determinísticos; sem Docker obrigatório.

**Critérios de aceite (alto nível):**
- Semântica de fila preserve order e concorrência
- Suporta pub/sub, send/command, request/reply
- Latência programável para testes de retry/timeout
- 100% determinístico (clock virtual injetável)

---

### E4: Pipeline de Middleware e Filtros (retry, redelivery, DLQ, circuit breaker)

**Descrição:** Pipeline unificado de middleware com `IPublishFilter`/`IConsumeFilter`/`ISendFilter`; retry exponencial, redelivery (delayed), DLQ, circuit breaker, rate limiting, ordem de filtros declarativa.

**Valor:** Cross-cutting testável e composável; mesma forma para InMemory e RabbitMQ.

**Critérios de aceite (alto nível):**
- Retry exponencial com jitter; políticas custom (Polly-like)
- Redelivery adia nova entrega sem perder idempotência
- DLQ: rota automática para fila/queue de mensagens venenos após N tentativas
- Circuit breaker com estado half-open/test/count
- Filtros registráveis por DI; ordem documentada e mensurável

---

### E5: Outbox Pattern (storage EF Core + Marten, dispatcher)

**Descrição:** `IOutboxStorage` agnóstico; provedores `CorePulse.Outbox.EFCore` (SqlServer/Postgres) e `CorePulse.Outbox.Marten`. Dispatcher como `IHostedService` faz polling com `SKIP LOCKED` (Postgres) / `READPAST` (SqlServer). Cleanup por retention (default 7 dias) via job também `IHostedService`.

**Valor:** At-least-once com entrega em transactional outbox; zero mensagem perdida em crash.

**Critérios de aceite (alto nível):**
- Persistência de mensagem no DbContext/Session ao mesmo commit do negócio
- Dispatcher recupera em paralelo múltiplas mensagens sem duplicar (locking)
- Suporta múltiplas instâncias do dispatcher (concorno seguro)
- Retention cleanup remove registros expirados sem impactar throughput
- Testes de caos: kill do processo entre commit e dispatch -> recovery verde

---

### E6: Inbox / Idempotência

**Descrição:** `IInboxStorage` para registrar mensagens já processadas com chave = `MessageId` (+ opcional `ConsumerId`); idempotência de consumo efetiva. Inbox via EF Core + Marten.

**Valor:** Exactly-once-effect sem dependência de broker transacional.

**Critérios de aceite (alto nível):**
- Consumer verifica inbox antes de processar; grava ao final
- Funciona com Outbox dispatcher e pipeline normal
- Inbox evouresce com mesma retention (default 7 dias)
- Testes BDD:: consumidor chamado 3x → handler executado 1x
- Tolerante a crash durante `Processar → Gravar Inbox` (idempotência/documentada)

---

### E7: OpenTelemetry nativo

**Descrição:** `ActivitySource` `CorePulse.Messaging` e `CorePulse.Outbox`. Spans: `messaging.create`, `messaging.send`, `messaging.receive`, `messaging.process`, `messaging.settle`. Métricas: `messaging.duration`, `messaging.produced.count`, `messaging.consumed.count`, `messaging.dlq.count`. Logs estruturados com traceparent/baggage. Semconv OTel mensageria (W3C tracecontext + baggage).

**Valor:** Observabilidade pronta para Jaeger/Tempo/Grafana; sem patch manual.

**Critérios de aceite (alto nível):**
- 100% das operações críticas usam semconv (naming convention OTel mensageria)
- Exemplos Hello World exportam traces para Jaeger via OTLP
- Adicionar CorePulse não remove nada de OTel SDK existente
- Métricas expostas via `System.Diagnostics.Metrics` e `prometheus` compat
- Spans propagam traceparent/baggage entre produtores e consumidores (W3C)

---

### E8: CLI dotnet-corepulse (Spectre.Console)

**Descrição:** Ferramenta global `dotnet-corepulse` (Spectre.Console) com comandos: `new consumer`, `new producer`, `diagnose`, `doctor`, `outbox inspect`, `outbox replay`, `metrics`, `info`. Template generator enxuto.

**Valor:** Onboarding e operação rápidos; scripting CI-friendly.

**Critérios de aceite (alto nível):**
- Instalação via `dotnet tool install -g dotnet-corepulse`
- `dotnet corepulse new consumer OrderCreated` gera handler + registro DI
- `doctor` valida: conexão broker, schema outbox, OTel OTLP endpoint
- `outbox inspect` lista não entregues; `outbox replay <id>` reinscreve
- Saída colorida; modo `--json` para scripting

---

### E9: Dashboard Blazor Server embarcado

**Descrição:** Componente `MapCorePulseDashboard` que embarca um dashboard Blazor Server no host ASP.NET Core. Páginas: histórico de messaging, DLQ/filas, outbox backlog, métricas live, search por `MessageId`/CorrelationId.

**Valor:** Observabilidade visual sem ferramenta externa; contexto da aplicação.

**Critérios de aceite (alto nível):**
- Ativado por `builder.Services.AddCorePulseDashboard()` + `app.MapCorePulseDashboard("/corepulse")`
- Leitura de métricas via `IMetricsCollector` e status via `IOutboxInspector`
- Search por MessageId/CorrelationId mostra timeline completo
- Acessível sem autenticação por padrão (override configurável)
- UI responsiva; tema claro/escuro auto-detect

---

### E10: Documentação + Samples + Hello World Docker

**Descrição:** Docs (PT/EN) usando DocFX; samplesQuick start; `samples/HelloWorld` com `docker-compose` RabbitMQ + Postgres + Jaeger + app .NET 10. Guia de migração MassTransit → CorePulse.

**Valor:** Onboarding < 30 min; adote sem chamar especialista.

**Critérios de aceite (alto nível):**
- `docker compose up` sobe stack completa em < 5 min
- Docs publicadas em GitHub Pages ou similar; cobertura PT/EN
- Sample de publish, consume, request/reply, outbox, retry, DLQ
- Guia de migração mapeia MassTransit → CorePulse feature-by-feature
- README com quickstart testado em CI (não docs que quebram)

---

## 5. Requisitos Não Funcionais

| ID | Categoria | Requisito | Métrica / Especificação |
|----|-----------|-----------|------------------------|
| NFR-01 | **Performance** | Throughput alvo pub/sub InMemory | ≥ 50.000 msg/s (single producer/consumer), 16-core host |
| NFR-02 | **Performance** | Throughput alvo RabbitMQ localhost | ≥ 5.000 msg/s com prefetch=64, confirms habilitados |
| NFR-03 | **Performance** | Latência P95 publish→consume (InMemory) | < 5 ms |
| NFR-04 | **Performance** | Latência P95 publish→consume (RabbitMQ localhost) | < 20 ms |
| NFR-05 | **Performance** | Overhead de OTel habilitado | < 15% de throughput vs desabilitado |
| NFR-06 | **Confiabilidade** | Entrega | At-least-once; exactly-once-effect via Inbox |
| NFR-07 | **Confiabilidade** | Recuperação de crash | Outbox dispatcher recupera sem perder/duplicar (com Inbox) |
| NFR-08 | **Observabilidade** | Spans semconv | 100% das operações críticas em semconv OTel mensageria |
| NFR-09 | **Observabilidade** | Métricas | Expostas via `System.Diagnostics.Metrics` (contador/histograma) |
| NFR-10 | **Observabilidade** | Logs | Estruturados (serilog/ILogger); traceparent/baggage propagados |
| NFR-11 | **Segurança** | Secrets | Connection strings via `IConfiguration`; nunca logadas; suporte user-secrets |
| NFR-12 | **Segurança** | TLS/SASL | RabbitMQ com TLS + SASL PLAIN/EXTERNAL suportados; documentados |
| NFR-13 | **Compatibilidade** | Target frameworks | `netstandard2.0` (abstrações); `net8.0` + `net10.0` (implementações) |
| NFR-14 | **Manutenibilidade** | Cobertura de testes | ≥ 80% (linha); 70% branch mínimo |
| NFR-15 | **Manutenibilidade** | Padrões arquitetônicos | Clean Architecture + SOLID; sem dependências circulares; análise via ArchUnitNET em CI |
| NFR-16 | **AOT-friendly** | Reflection | Minimizar reflection; preferir source generators; testar `PublishAot` em sample |
| NFR-17 | **Internacionalização** | Documentação | Docs PT/EN; mensagens de erro/log em EN (consistência) |
| NFR-18 | **Licenciamento** | Apache 2.0 + CLA + DCO | Todas as contribuições cobertas; LICENSE + NOTICE + THIRDPARTY |
| NFR-19 | **Versionamento** | SemVer 2.0 + changelog | `Keep a Changelog`; release notes por release |
| NFR-20 | **Empacotamento** | NuGet | Símbolos + source link + deterministic builds + ReproducibleBuild |
| NFR-21 | **Testes** | 4 camadas | Unit, in-memory integration, container Testcontainers, E2E docker-compose |
| NFR-22 | **Testes** | BDD-first | Features Reqnroll cobrem retry, DLQ, outbox, inbox, request/reply |

---

## 6. Roadmap de Releases

### 6.1 v1.0 — MVP (12 semanas)

```
Sprint 1-3                Sprint 4-6                Sprint 7-9                 Sprint 10-12
┌───────────────────┐    ┌───────────────────┐    ┌────────────────────┐    ┌────────────────────┐
│ E1 Abstrações    │    │ E4 Pipeline       │    │ E7 OpenTelemetry   │    │ E10 Docs/Samples   │
│ E2 RabbitMQ      │───►│ E5 Outbox         │───►│ E8 CLI             │───►│ Hello World Docker │
│ E3 InMemory      │    │ E6 Inbox          │    │ E9 Dashboard       │    │ Beta → RC → v1.0    │
│ Testes unitários │    │ Testes integrados │    │ OTel E2E           │    │ Publicação NuGet   │
└───────────────────┘    └───────────────────┘    └────────────────────┘    └────────────────────┘
                                                                                       │
                                                                                       ▼
                                                                          🚀 CorePulse v1.0 (MVP)
```

### 6.2 v1.1 — Kafka + ASB (após v1.0, ~8 semanas)

- `CorePulse.Transport.Kafka` (Confluent.Kafka), consumer groups, exactly-once com transactions
- `CorePulse.Transport.AzureServiceBus`
- Scheduler transport (`CorePulse.Scheduler`) para mensagens agendadas
- Polishing de performance e AOT

### 6.3 v1.2 — Sagas / State Machines (~10 semanas)

- `CorePulse.Sagas` — saga state machine fluent, persistência (EF Core, Marten)
- Saga correlation, timeout, compensação
- Saga Dashboard (extensão do Blazor Dashboard)

### 6.4 v2.0 — Routing Slips, Process Managers, Job Consumers, CDC Outbox (~16 semanas)

- `CorePulse.RoutingSlips` — itinerários multi-step
- `CorePulse.ProcessManagers` — orquestração long-running
- `CorePulse.Jobs` — consumidores de lote com checkpoints
- CDC Outbox (debezium-style via SqlServer CDC / Postgres logical replication)

---

## 7. Critérios de Aceite do MVP (Definition of Done)

Checklist concreto para declarar v1.0 "Done":

### Funcional
- [ ] E1: Abstrações publicadas (`CorePulse.Abstractions`, netstandard2.0)
- [ ] E2: RabbitMQ transport funcional com confirms + dead-letter + reconexão
- [ ] E3: InMemory transport determinístico com clock virtual
- [ ] E4: Pipeline com retry/redelivery/DLQ/circuit breaker coverage em BDD
- [ ] E5: Outbox com EF Core (SqlServer + Postgres) + Marten; dispatcher `IHostedService` com `SKIP LOCKED`/`READPAST`
- [ ] E5: Retention cleanup (default 7 dias) configurável
- [ ] E6: Inbox idempotência efetiva; BDD "3 chamadas → 1 execução" verde
- [ ] E7: 100% operações críticas com span semconv OTel; métricas expostas
- [ ] E8: CLI `dotnet-corepulse` com `new consumer`, `doctor`, `outbox inspect/replay`
- [ ] E9: Dashboard Blazor via `MapCorePulseDashboard` funcional e responsivo
- [ ] E10: `docker compose up` sobe Hello World em < 5 min

### Não funcional
- [ ] Cobertura de testes ≥ 80% (linha) em todos os projetos CorePulse.*
- [ ] Latência P95 InMemory < 5 ms; RabbitMQ < 20 ms demonstrados em benchmark CI
- [ ] Overhead OTel < 15% vs OTel desabilitado demonstrado
- [ ] `PublishAot` publica sample Hello World sem erros de trimming/AOT
- [ ] Pacotes NuGet publicados com source link + deterministic builds
- [ ] LICENSE (Apache 2.0), NOTICE, THIRDPARTY, CLA, DCO presentes
- [ ] Docs PT/EN publicadas; quickstart testado em CI

### Processo
- [ ] CHANGELOG.md atualizado (Keep a Changelog)
- [ ] Migration guide MassTransit → CorePulse publicado
- [ ] Release notes v1.0 com links para docs/samples
- [ ] Pipeline CI/CD verde em main; check de blank `dotnet test` reproducível

---

## 8. Riscos e Mitigações

| ID | Risco | Probabilidade | Impacto | Mitigação |
|----|-------|---------------|---------|-----------|
| R01 | **MassTransit lança contra-oferta OSS** que reduz diferenciação | Média | Alto | Comunidade ativa, roadmap claro, dashboard/CLI exclusivos; contratos estáveis; release previsível |
| R02 | **Performance do Outbox com retention 7 dias** degrada em alto volume | Alta | Alto | Indexação por `DispatchedAt`/`CreatedAt`; particionamento; benchmark de retenção em CI; tuning de polling |
| R03 | **Múltiplas instâncias do dispatcher** causam duplicação | Média | Alto | `SKIP LOCKED`/`READPAST` rigoroso; testes Testcontainers multi-container; Inbox como rede de segurança |
| R04 | **OpenTelemetry semconv quebra com evolução** da spec | Média | Médio | Layer de extensão para versionamento; segue stable semconv mensageria; testes de compatibilidade |
| R05 | **RabbitMQ.Client quebras em .NET 10/AOT** | Média | Alto | Testes `PublishAot` em CI; abstração permite swap; feature-flag para desativar feature AOT-incompatível |
| R06 | **Adoção baixa sem marketplace/distribuição ampla** | Alta | Alto | Publicação NuGet車 cedo; talks/blog posts/Discord; samples de migração;世 Republicação como Template |
| R07 | **Concorrência com Wolverine no público .NET OSS** | Média | Médio | Diferenciar: OTel semconv + Outbox maduro + Dashboard/CLI + BDD-first; posicionamento .NET 10-first |
| R08 | **Mudança de licença de dependências** (RabbitMQ.Client, Marten, etc.) | Baixa | Alto | Acompanar upstream; abstrações permitem swap; THIRDPARTY checksum regular |
| R09 | **AOT incompatível com alguns filtros reflection-based** | Média | Médio | Source generators p/ registro; tests AOT em CI; documentar limitações suportadas |
| R10 | **Documentação PT/EN dessincronizada** | Média | Baixo | Doc por arquivo único com frontmatter; CI verifica linkhovasão; tradutores designados |
| R11 | **Requisnroll descontinuado** ou compatibilidade com .NET 10 | Baixa | Médio | Acompanar upstream; specs em Given/When/Then portáveis para SpecFlow/speck |

---

## 9. Dependências Externas

| Dependência | Versão mínima | Propósito | License |
|-------------|---------------|-----------|---------|
| `RabbitMQ.Client` | 7.x | Transporte RabbitMQ | Apache 2.0 / MPL |
| `Npgsql` | 8.x + | EF Core provider Postgres | PostgreSQL License |
| `Microsoft.EntityFrameworkCore.SqlServer` | 8.x / 10.x | EF Core provider SqlServer | MIT |
| `Marten` | 7.x | Outbox storage com Postgres | MIT |
| `OpenTelemetry.*` (API/SDK/Exporter) | 1.10+ | Observabilidade | Apache 2.0 |
| `Reqnroll` | 2.x | BDD testing | Apache 2.0 |
| `Testcontainers` (RabbitMQ, Postgres, SqlServer) | 3.x+ | Integração containerizada | MIT |
| `Spectre.Console` | 0.49+ | CLI | MIT |
| `Blazor Server` (.NET) | 8.x / 10.x | Dashboard embarcado | MIT |
| `DocFX` | 2.x | Documentação | MIT |
| `Polly` (opcional, integração) | 8.x | Políticas de resilience (compat) | BSD-3-Clause |
| `Bogus` (testes) | 35+ | Fixtures de teste | MIT |
| `FluentAssertions` (testes) | 7+ (ou Shouldly) | Asserts | Apache 2.0 |

---

## 10. Glossário

| Termo | Definição |
|-------|-----------|
| **Outbox Pattern** | Padrão onde mensagens a serem publicadas são persistidas no mesmo transactional commit do estado de negócio, garantindo at-least-once sem mensagem perdida. |
| **Inbox Pattern** | Padrão de idempotência onde mensagens processadas são registradas por `MessageId`, evitando reprocessamento (exactly-once-effect). |
| **DLQ (Dead-Letter Queue)** | Fila para onde mensagens que excedem tentativas de processamento são roteadas, permitindo diagnóstico e reprocessamento manual. |
| **Dead-Letter Exchange (DLX)** | Mecanismo do RabbitMQ que roteia mensagens rejeitadas/expiradas para uma exchange de DLQ. |
| **Circuit Breaker** | Padrão de resilience que abre circuito após N falhas consecutivas, parando tentativas em half-open para proteger downstream. |
| **Retry exponencial com jitter** | Política de re-tentativa com backoff exponencial mais variação aleatória (jitter) para evitar thundering herd. |
| **Redelivery** | Re-entrega agendada de uma mensagem (com delay) sem perdê-la / sem DLQ imediato. |
| **SemConv (Semantic Conventions)** | Convenções OTel que padronizam nomes de spans/atributos/métricas (ex: `messaging.destination.name`). |
| **ActivitySource** | API .NET (`System.Diagnostics`) que cria spans OpenTelemetry de forma distribuída. |
| **Trace Context (W3C)** | Especificação de propagação de traceparent/baggage entre serviços para tracing distribuído. |
| **AOT (Ahead-of-Time)** | Compilação nativa pré-execução (.NET `PublishAot`); requer minimização de reflection. |
| **Source Generator** | Recurso Roslyn que gera código em compile-time, reduzindo reflection e melhor compatibilidade AOT. |
| **SKIP LOCKED / READPAST** | Hints SQL que permitem a uma consulta pular linhas já travadas por outra transação, base do dispatcher Outbox concorrente. |
| **Transactional Outbox** | Sinônimo de Outbox Pattern, reforçando a natureza transacional (mesmo commit). |
| **Consumer pool** | Conjunto de consumers concorrentes que consomem da mesma fila com prefetch controlado. |
| **Routing por convenção** | Mapeamento automático entre tipos de mensagem e routing keys/exchanges baseado em tipo/nome. |
| **Reqnroll** | Fork OSS do SpecFlow para BDD em .NET usando Gherkin (Given/When/Then). |
| **Testcontainers** | Lib .NET para subir containers Docker em testes de integração. |
| **Request/Reply** | Padrão onde um produítor envia mensagem e aguarda resposta correlacionada (correlationId). |
| **Idempotência efetiva** | Garantia prática de "executar uma vez" via Inbox, mesmo com at-least-once no transporte. |
| **CLA / DCO** | Contributor License Agreement / Developer Certificate of Origin — controle de origem de contribuições OSS. |

---

**Gerado por:** Morgan (AIOX Product Manager)
**Template:** AIOX PRD v2.0
**Data de Criação:** 2026-07-14
**Revisões:** 1.0.0 — Versão inicial

---