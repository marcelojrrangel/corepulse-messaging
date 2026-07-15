# Plano de Evolução v2 — CorePulse Framework (Fases 6–10)

**Autor:** Morgan (AIOX Product Manager)
**Data:** 2026-07-15
**Status:** Draft v1.0
**Baseado em:** Análise de codebase (137 testes passando, 5 fases anteriores implementadas, ISerializer abstraído, fluxo publish→consume funcional)

---

## Contexto Atual (Final das Fases 1–5)

```
v0.5-atual (Fases 1-5 completas)
────────────────────────────────────────
│ Fluxo base Publish→Consume         │
│ ISerializer abstraído (SystemTextJson) │
│ Outbox escreve + dispatcher roda   │
│ ConsumerHost com retry 3x + DLQ    │
│ Dashboard skeleton (hardcoded)      │
│ CLI skeleton (5/7 comandos stubs)  │
│ OTel ActivitySources + Metrics      │
│ 137 testes verdes                   │
│ Pipeline<T> funcional (NÃO usado)   │
│ 6 filtros de consume (NÃO wireados) │
└────────────────────────────────────┘
```

### O Que Já Existe Mas Está Desconectado

| Componente | Status | Problema |
|-----------|--------|----------|
| `InboxFilter<T>` | ✅ Existe, implementa `IConsumeFilter<T>` | ❌ Nunca registrado em DI; ConsumerHost não usa |
| `RetryFilter<T>` | ✅ Existe, com `RetryPolicy` | ❌ Mesmo — não wireado |
| `CircuitBreakerFilter<T>` | ✅ Existe, com `CircuitBreakerState` | ❌ Mesmo |
| `RateLimiterFilter<T>` | ✅ Existe, com `RateLimiterOptions` | ❌ Mesmo |
| `DlqFilter<T>` | ✅ Existe, com `IDlqRouter` | ❌ Mesmo |
| `RedeliveryFilter<T>` | ✅ Existe, com `RedeliveryPolicy` | ❌ Mesmo |
| `TelemetryConsumeFilter<T>` | ✅ Existe | ❌ Mesmo |
| `Pipeline<TContext>` | ✅ Testado, funcional | ❌ ConsumerHost usa retry inline em vez do pipeline |
| Dashboard (5 páginas) | ✅ Scaffold completo | ❌ Dados hardcoded; sem serviços reais |
| CLI (7 comandos) | ✅ `info` real; 6 stubs | ❌ `doctor`, `metrics`, `outbox inspect/replay` sem storage |

---

## Roadmap Visual

```
v0.5-atual                  v0.6                         v0.7                         v1.0-rc
────────────────────   ────────────────────   ─────────────────────   ─────────────────────
│ Pipeline morto     │   │ Pipeline vivo      │   │ Dashboard real    │   │ CorePulse 1.0     │
│ 6 filtros órfãos   │──>│ Inbox wireado      │──>│ CLI operacional   │──>│ .NET 10 final     │
│ InboxFilter solto  │   │ Retry/DLQ/CB/RL    │   │   consulta dados  │   │ 180+ testes       │
│ Dashboard 0s       │   │   no consume       │   │ OTel verificado   │   │ Release-ready     │
│ CLI stubs          │   │ Dashboard 1a versão│   │ HelloWorld demo  │   │                   │
└────────────────────┘   └────────────────────┘   └────────────────────┘   └────────────────────┘
       ↑                        ↑                        ↑                        ↑
  sprint atual            sprint 7-9              sprint 10-13            sprint 14-16
```

---

## Sumário das Fases

| Fase | Nome | Esforço | Depende de | Histórias Referência | Riscos |
|------|------|---------|------------|---------------------|--------|
| **6** | Inbox Filter no ConsumerHost | **Baixo** | Fase 1–2 (Outbox + Serializer) | E6-01, E6-02 | InboxFilter não compartilha transação outbox; purga sem testes |
| **7** | Pipeline Filters (Retry, CB, RL, DLQ) no ConsumerHost | **Alto** | Fase 6 (Inbox é pré-requisito no pipeline) | E4-01, E4-02, E4-03, E4-04 | Quebra de comportamento atual do ConsumerHost; overhead de pipeline |
| **8** | Dashboard UI (Blazor real) | **Alto** | Fase 5 (Outbox storage); fase 7 (métricas reais) | E9-01, E9-02 | RCL Blazor Server com SignalR requer runtime interativo |
| **9** | CLI funcional | **Médio** | Fase 5 (Outbox Inspector); fase 6 (Inbox); fase 7 (OTel) | E8-01 | CLI precisa de connection string ou HTTP; modo standalone vs. server |
| **10** | OTel compatível .NET 10 | **Médio** | — (independente, pode ser paralelo) | E7-01, E7-02, E7-03 | Bloqueio upstream (OpenTelemetry SDK); sem workaround fácil |

---

## Fase 6: Inbox Filter no ConsumerHost

### 6.1 Objetivo de Negócio

Garantir idempotência de consumo (exactly-once-effect): se uma mensagem com o mesmo `MessageId` for entregue múltiplas vezes (at-least-once), o handler só a processa uma vez. Isso permite que transports como RabbitMQ (que pode re-entregar em falhas de rede) sejam seguros para uso em produção.

### 6.2 Situação Atual

- `InboxFilter<T>` existe em `src/CorePulse.Core/Inbox/InboxFilter.cs`, implementa `IConsumeFilter<T>`
- `IInboxStorage` e `EFCoreInboxStorage` existem completos
- `CorePulseConfig.IsInboxEnabled` existe como propriedade (linha 13) **mas nunca é lida**
- `InboxFilter` **nunca é registrado em DI**
- `ConsumerHost` **não usa filtro algum** — chama o handler diretamente
- 5 testes unitários do `InboxFilter` existem e passam (testes isolados do filtro, não integrados)

### 6.3 Tasks Detalhadas

#### Task 6.1 — Registrar InboxFilter e dependências no builder DI

**Descrição:** Em `CorePulseBuilderExtensions`, quando `CorePulseConfig.IsInboxEnabled == true`:
- Validar que `IInboxStorage` está registrado (caso contrário, lançar `InvalidOperationException`)
- Registrar `InboxFilter<T>` como `Scoped` (por mensagem)
- Registrar `IInboxStorage` se não registrado explicitamente (usando EFCore como default ou exigindo registro manual)

**Arquivos afetados:**
- `src/CorePulse.Core/Builder/CorePulseBuilderExtensions.cs` — Novo método `TryAddInbox`
- `src/CorePulse.Core/Builder/CorePulseConfig.cs` — Consumir `IsInboxEnabled`

**Critérios de aceite:**
1. [ ] `AddCorePulse(c => c.EnableInbox().AddEfCoreInbox(...))` → `InboxFilter` registrado em DI
2. [ ] `AddCorePulse(c => c.EnableInbox())` sem storage → `InvalidOperationException` com mensagem clara
3. [ ] `InboxFilter` resolvido como `Scoped` (vida por mensagem)
4. [ ] `IsInboxEnabled = false` (default) → nada registrado
5. [ ] Teste: builder com inbox + storage → filter resolvível via DI
6. [ ] Teste: builder sem storage → exception

#### Task 6.2 — Wirear InboxFilter no ConsumerHost

**Descrição:** Modificar `ConsumerHost.HandleMessageAsync` para usar o `InboxFilter` como primeiro estágio do pipeline de consume. Quando `IsInboxEnabled`:
1. Verificar `AlreadyHandledAsync(MessageId, endpoint)` antes de processar
2. Se já handled: log `Information`, short-circuit (não chama handler)
3. Após handler bem-sucedido: chamar `MarkHandledAsync(MessageId, endpoint)`
4. Em falha: **não** marcar como handled (permite retry/redelivery)

**Arquivos afetados:**
- `src/CorePulse.Core/Consumers/ConsumerHost.cs` — Adicionar verificação inbox antes do handler
- `src/CorePulse.Core/Consumers/ConsumerOptions.cs` — Nova classe com `EnableInbox`

**Critérios de aceite:**
1. [ ] Mensagem recebida 2x → handler executado 1x (segunda é short-circuit)
2. [ ] Mensagem com falha → handler executado novamente no retry
3. [ ] `InboxFilter` está na posição correta: após Telemetry, antes de Retry
4. [ ] Log `Information` com `MessageId` e `Endpoint` quando inbox hit
5. [ ] Span attribute `x-cp-inbox-hit=true` em caso de hit
6. [ ] Teste: ConsumerHost com inbox → mensagem duplicada → handler executado 1x
7. [ ] Teste: ConsumerHost com inbox → handler falha → inbox não marcada → retry funciona

#### Task 6.3 — Testes de integração ConsumerHost + Inbox

**Descrição:** Testes end-to-end que publicam uma mensagem, consomem, e verificam que:
- Mensagem duplicada (mesmo MessageId) é ignorada
- Mensagens diferentes (MessageId diferentes) são processadas normalmente
- Inbox hit é logado e métrica emitida

**Arquivos afetados:**
- `tests/CorePulse.UnitTests/Inbox/ConsumerHostInboxSpecs.cs` — Novo

**Critérios de aceite:**
1. [ ] Teste: publish 1 msg → consume 1x → publish mesma msg → consume 0x (inbox hit)
2. [ ] Teste: publish 2 msgs diferentes → consume 2x
3. [ ] Teste: publish → handler falha → retry → handler sucesso → inbox marcada → redelivery → inbox hit

### 6.4 Dependências

| Task | Depende de |
|------|------------|
| 6.1 | — (builder extensions existem) |
| 6.2 | 6.1 |
| 6.3 | 6.2 |

### 6.5 Estimativa: **Baixo** (1 sprint)

### 6.6 Riscos

| Risco | Probabilidade | Impacto | Mitigação |
|-------|---------------|---------|-----------|
| **InboxFilter não compartilha transação com handler** — se handler usa EF Core, inbox não usa mesma transação | Média | Médio | Documentar que inbox é fire-and-forget pós-handler; não há 2PC |
| **Inbox sem purga** — dados acumulam infinitamente | Baixa | Baixo | `InboxOptions.Retention` com default 7d; `PurgeAsync` em BackgroundService |
| **Performance hit** — toda mensagem faz 1 consulta ao storage | Média | Baixo | Cache distribuído opcional (futuro); lookup por PK é rápido |

---

## Fase 7: Pipeline Filters (Retry, CircuitBreaker, RateLimiter, DLQ, Redelivery) no ConsumerHost

### 7.1 Objetivo de Negócio

Substituir o retry inline do `ConsumerHost` (3 tentativas fixas, sem backoff, sem distinção de exceção) por um pipeline completo e configurável que:
- Retry com backoff exponencial + jitter para exceções transientes
- Circuit breaker para proteger downstream em cascata de falhas
- Rate limiter para controle de throughput
- DLQ automática com roteamento para `{endpoint}_error`
- Redelivery cross-restart com delays configuráveis

### 7.2 Situação Atual

- **6 filtros de consume existem** mas NENHUM é usado
- `ConsumerHost` usa retry inline (linhas 163-178) com `_maxDeliveryAttempts` (default 3) e nack `requeue: true/false`
- `Pipeline<TContext>` e `PipelineBuilder<TContext>` existem e são testados (6 testes)
- `RetryPolicy`, `RedeliveryPolicy`, `CircuitBreakerOptions`, `RateLimiterOptions` existem
- 31 testes de pipeline já passam (retry, redelivery, DLQ, circuit breaker, rate limiter)

### 7.3 Tasks Detalhadas

#### Task 7.1 — Criar ConsumerPipelineFactory

**Descrição:** Fábrica que constrói o pipeline de consume com ordem documentada:

```
Inbound → TelemetryConsumeFilter → InboxFilter → RateLimiterFilter
  → CircuitBreakerFilter → RetryFilter → RedeliveryFilter → DlqFilter → Consumer Handler
```

Regras de composição:
- `InboxFilter` só incluso se `IsInboxEnabled = true`
- `RateLimiterFilter` só incluso se `RateLimiterOptions` configurado
- `CircuitBreakerFilter` só incluso se `CircuitBreakerOptions` configurado
- `RetryFilter` sempre incluso (política default: 3 tentativas, exponential 500ms base, 5s cap)
- `RedeliveryFilter` incluso se `RedeliveryPolicy` configurado
- `DlqFilter` sempre incluso como terminal de falha
- `TelemetryConsumeFilter` sempre incluso

**Arquivos afetados:**
- `src/CorePulse.Core/Consumers/ConsumerPipelineFactory.cs` — Novo
- `src/CorePulse.Core/Consumers/ConsumerOptions.cs` — Opções de pipeline

**Critérios de aceite:**
1. [ ] Factory aceita `ConsumerOptions` e retorna `Pipeline<IConsumeContext<T>>`
2. [ ] Ordem documentada e testada (teste de ordem com mocks)
3. [ ] Filtros opcionais são skippados quando não configurados
4. [ ] Pipeline cacheado por tipo de mensagem (reusa `Pipeline<T>`)
5. [ ] Teste: pipeline default inclui Telemetry + Retry + Dlq
6. [ ] Teste: pipeline com RateLimiter configurado inclui filtro na posição correta
7. [ ] Teste: pipeline com CircuitBreaker configurado inclui filtro na posição correta
8. [ ] Teste: pipeline sem opcionais tem 3 filtros (Telemetry, Retry, Dlq)

#### Task 7.2 — Substituir retry inline do ConsumerHost por pipeline

**Descrição:** Modificar `ConsumerHost.HandleMessageAsync` para:
1. Criar `IConsumeContext<T>` com metadados da mensagem
2. Obter pipeline do `ConsumerPipelineFactory` (cacheado)
3. Invocar `pipeline.Send(context, ct)` em vez de chamar handler diretamente
4. Remover try/catch inline (linhas 163-178) e lógica de `_maxDeliveryAttempts`
5. Remover invocação direta por reflection (linhas ~115-138)

O pipeline resultante:
- Gerencia retry com backoff (via RetryFilter)
- Gerencia DLQ (via DlqFilter)
- Mantém métricas e spans (via TelemetryConsumeFilter)
- Gerencia redelivery cross-restart (via RedeliveryFilter, se configurado)

**Arquivos afetados:**
- `src/CorePulse.Core/Consumers/ConsumerHost.cs` — Refatoração principal
- `src/CorePulse.Core/Consumers/ConsumerRegistry.cs` — Remover `_maxDeliveryAttempts`

**Critérios de aceite:**
1. [ ] `ConsumerHost.HandleMessageAsync` usa `Pipeline<IConsumeContext<T>>.Send()`
2. [ ] Nenhum `_maxDeliveryAttempts` ou retry inline restante
3. [ ] Comportamento default preservado: 3 tentativas + DLQ (via RetryFilter default)
4. [ ] Métricas continuam sendo emitidas (via TelemetryConsumeFilter)
5. [ ] Teste: publish → consume → handler processa (pipeline executa)
6. [ ] Teste: publish → consume → handler falha 2x → success na 3a → ack
7. [ ] Teste: publish → consume → handler falha 3x → DLQ

#### Task 7.3 — Registrar todos os filtros no builder DI

**Descrição:** Registrar todos os filtros de consume no DI, com suporte a configuração fluente:

```csharp
services.AddCorePulse(c => c
    .EnableInbox()
    .ConfigurePipeline(p => p
        .UseRetry(r => r.Exponential(500, 5_000).MaxAttempts(3))
        .UseCircuitBreaker(cb => cb.WithThreshold(5).WithCooldown(30_000))
        .UseRateLimiter(rl => rl.WithRate(1000).WithBurst(50))
        .UseRedelivery(rd => rd.WithDelays(10_000, 30_000, 120_000))
    )
);
```

**Arquivos afetados:**
- `src/CorePulse.Core/Builder/CorePulseBuilderExtensions.cs` — `ConfigurePipeline` + registrar filtros
- `src/CorePulse.Core/Builder/CorePulseConfig.cs` — PipelineConfigurator

**Critérios de aceite:**
1. [ ] `ConfigurePipeline` exposto no builder fluente
2. [ ] Filtros registrados como `Scoped` (ou `Singleton` para stateless)
3. [ ] Opções padrão documentadas
4. [ ] Teste: builder com pipeline config → filtros resolvíveis via DI
5. [ ] Teste: builder sem `ConfigurePipeline` → defaults (Telemetry + Retry + Dlq)

#### Task 7.4 — Manter backward compatibility: modo legacy

**Descrição:** Para não quebrar usuários que dependem do comportamento atual (retry inline 3x + DLQ), o pipeline default deve ser equivalente:
- `RetryPolicy` com `Exponential(500ms, 5s)`, `MaxAttempts = 3`, jitter 20%
- `DlqFilter` ativo com `{endpoint}_error`
- `TelemetryConsumeFilter` ativo
- `InboxFilter`, `RedeliveryFilter`, `CircuitBreakerFilter`, `RateLimiterFilter` **desativados por default**

Usuários existentes sem `ConfigurePipeline` não percebem diferença funcional.

**Arquivos afetados:**
- `src/CorePulse.Core/Consumers/ConsumerOptions.cs` — Defaults documentados

**Critérios de aceite:**
1. [ ] Pipeline default = Telemetry + Retry(3x) + Dlq
2. [ ] Comportamento idêntico ao anterior (mesmo número de tentativas, mesma DLQ)
3. [ ] Nenhum teste existente quebra (137 testes verdes mantidos)

#### Task 7.5 — Testes de integração do pipeline de consume completo

**Descrição:** Testes end-to-end com `ConsumerHost` usando pipeline completo e combinações de filtros.

**Arquivos afetados:**
- `tests/CorePulse.UnitTests/Consumers/ConsumerPipelineIntegrationSpecs.cs` — Novo

**Critérios de aceite:**
1. [ ] Teste: pipeline default → retry 3x → DLQ (comportamento atual)
2. [ ] Teste: pipeline + CircuitBreaker → 5 falhas → circuito open → 6a mensagem nack imediato
3. [ ] Teste: pipeline + RateLimiter → 200 msgs em 1s → max 100 processadas
4. [ ] Teste: pipeline + Inbox → mensagem duplicada ignorada
5. [ ] Teste: pipeline + Redelivery → falha → redelivery agendado → reprocessado

### 7.4 Dependências

| Task | Depende de |
|------|------------|
| 7.1 | — (Pipeline<T> já existe) |
| 7.2 | 7.1 |
| 7.3 | 7.1 |
| 7.4 | 7.2 |
| 7.5 | 7.2, 7.3 |

### 7.5 Estimativa: **Alto** (2–3 sprints)

### 7.6 Riscos

| Risco | Probabilidade | Impacto | Mitigação |
|-------|---------------|---------|-----------|
| **Quebra de compatibilidade** — pipeline default diferente do inline atual | Média | Alto | Task 7.4 garante equivalência; testes de regressão |
| **Pipeline overhead** — 6 filtros podem impactar latência P95 | Média | Alto | Cache de pipeline por tipo; benchmark comparativo antes/depois |
| **Circuit Breaker estado compartilhado** — Singleton de estado entre consumers | Média | Médio | Keyed DI por endpoint; teste de isolamento |
| **Rate Limiter com Token Bucket** — pode introduzir contenção | Baixa | Médio | `System.Threading.RateLimiting` já testado; benchmark |

---

## Fase 8: Dashboard UI (Blazor Real)

### 8.1 Objetivo de Negócio

Transformar o dashboard de um scaffold com valores fixos em uma ferramenta funcional de observabilidade visual que:
- Execute dentro do processo ASP.NET Core (sem SPA externa)
- Mostre dados reais: contadores de mensagens, backlog outbox, fila DLQ, métricas de performance
- Ofereça busca por MessageId/CorrelationId (timeline)
- Atualize métricas via SignalR em tempo real

### 8.2 Situação Atual

- 5 páginas Blazor scaffolded: `Home.razor`, `Metrics.razor`, `Dlq.razor`, `OutboxBacklog.razor`, `Timeline.razor`
- **Todas** as páginas mostram dados hardcoded (zeros, placeholders)
- `DashboardEndpointExtensions.cs` expõe apenas `GET /corepulse/health`
- Nenhum serviço de backend (`IMetricsCollector`, `IOutboxInspector`) implementado
- `AddCorePulseDashboard()` registra RazorComponents + InteractiveServer mas não injeta serviços reais
- `MapCorePulseDashboard()` existe mas só mapeia `/corepulse/health`

### 8.3 Tasks Detalhadas

#### Task 8.1 — Implementar IMetricsCollector service

**Descrição:** Serviço que coleta métricas reais do CorePulse:
- `GetProducedCountAsync()` — lê do Meter `CorePulse.Messaging` counter `messaging.produced.count`
- `GetConsumedCountAsync()` — lê do Meter `CorePulse.Messaging` counter `messaging.consumed.count`
- `GetDlqCountAsync()` — lê do Meter `messaging.dlq.count`
- `GetOutboxBacklogAsync()` — consulta `IOutboxStorage.CountPendingAsync()`
- `GetTimelineAsync(MessageId)` — consulta storage por histórico de mensagem
- `GetMetricsSnapshotAsync()` — snapshot completo para dashboard

Pode usar `MeterListener` para capturar valores ou delegar para `IOutboxInspector`.

**Arquivos afetados:**
- `src/CorePulse.Abstractions/Diagnostics/IMetricsCollector.cs` — Interface
- `src/CorePulse.Core/Diagnostics/MetricsCollector.cs` — Implementação
- `src/CorePulse.Core/Diagnostics/OutboxInspector.cs` — Ampliar para timeline

**Critérios de aceite:**
1. [ ] `IMetricsCollector` registrado como `Singleton`
2. [ ] `GetProducedCountAsync` retorna contagem real (não hardcoded)
3. [ ] `GetOutboxBacklogAsync` consulta `IOutboxStorage` e retorna valor real
4. [ ] `GetDlqCountAsync` retorna contagem de DLQ
5. [ ] Teste: `MetricsCollector` com `FakeOutboxStorage` e `MeterListener` → valores corretos

#### Task 8.2 — Implementar IOutboxInspector service

**Descrição:** Serviço para inspecionar e manipular outbox:
- `GetPendingAsync()` — mensagens com `State == Pending`
- `GetDeadAsync()` — mensagens com `State == Dead`
- `GetByMessageIdAsync(string messageId)` — timeline completa de uma mensagem
- `ReplayAsync(Guid messageId)` — reseta mensagem de Dead para Pending

**Nota:** Interface já proposta na Fase 5 Task 5.1. Se já implementada, conectar ao dashboard.

**Arquivos afetados:**
- `src/CorePulse.Abstractions/Diagnostics/IOutboxInspector.cs` — Interface
- `src/CorePulse.Core/Diagnostics/OutboxInspector.cs` — Implementação
- `src/CorePulse.Core/Diagnostics/IDlqInspector.cs` — Interface + implementação para DLQ

**Critérios de aceite:**
1. [ ] `GetPendingAsync` retorna mensagens pendentes com dados reais do storage
2. [ ] `GetDeadAsync` retorna mensagens mortas
3. [ ] `ReplayAsync` reseta estado da mensagem para Pending
4. [ ] `GetByMessageIdAsync` retorna timelime (todas tentativas)
5. [ ] Teste: `OutboxInspector` com `FakeOutboxStorage` → retorna dados corretos

#### Task 8.3 — Conectar páginas do Dashboard aos serviços reais

**Descrição:** Substituir dados hardcoded em cada página por chamadas a `IMetricsCollector` e `IOutboxInspector` injetados via DI.

**Páginas:**
- `Home.razor` — 4 cards: Produced, Consumed, Outbox Backlog, DLQ (dados reais)
- `Metrics.razor` — Tabela de métricas com P95, throughput, taxas de erro
- `Dlq.razor` — Tabela de mensagens na DLQ com botão Replay
- `OutboxBacklog.razor` — Lista de mensagens pendentes com estado e tentativas
- `Timeline.razor` — Busca por MessageId/CorrelationId com resultado de timeline

**Arquivos afetados:**
- `src/CorePulse.Dashboard/Components/Pages/*.razor` — Todas as 5 páginas
- `src/CorePulse.Dashboard/DashboardServiceExtensions.cs` — Registrar `IMetricsCollector`, `IOutboxInspector`
- `src/CorePulse.Dashboard/DashboardEndpointExtensions.cs` — `MapCorePulseDashboard`

**Critérios de aceite:**
1. [ ] Home mostra Produced, Consumed, Outbox, DLQ reais
2. [ ] Página Outbox lista mensagens pendentes com endpoint, criação, tentativas
3. [ ] Página DLQ lista mensagens mortas com botão Replay funcional
4. [ ] Página Timeline busca por MessageId e mostra histórico
5. [ ] Página Métricas mostra throughput, latência, contadores
6. [ ] `MapCorePulseDashboard("/corepulse")` expõe todas as rotas (não apenas `/health`)
7. [ ] Dashboard funcional no HelloWorld sample

#### Task 8.4 — Implementar SignalR Hub para atualização em tempo real

**Descrição:** Criar `HubCorePulseMetrics : Hub` que empurra atualizações periódicas para o dashboard:
- Broadcast de métricas a cada `DashboardOptions.RefreshIntervalSeconds` (default 5s)
- Atualização de backlog outbox em tempo real
- Sparkline de throughput nos últimos 60s

**Arquivos afetados:**
- `src/CorePulse.Dashboard/Hubs/CorePulseMetricsHub.cs` — Novo
- `src/CorePulse.Dashboard/DashboardServiceExtensions.cs` — Registrar hub
- `src/CorePulse.Dashboard/Components/Pages/Metrics.razor` — Conectar ao hub

**Critérios de aceite:**
1. [ ] `CorePulseMetricsHub` registrado via `AddSignalR().AddHub<CorePulseMetricsHub>()`
2. [ ] Broadcast de métricas a cada 5s (configurável)
3. [ ] Páginas atualizam sem refresh manual
4. [ ] Fallback para SSR sem JavaScript quando SignalR não disponível

#### Task 8.5 — Testes do Dashboard

**Descrição:** Testes com `bUnit` e `WebApplicationFactory`.

**Arquivos afetados:**
- `tests/CorePulse.UnitTests/Dashboard/` — Pasta nova com testes

**Critérios de aceite:**
1. [ ] Teste: `MapCorePulseDashboard` retorna 200 no endpoint `/corepulse`
2. [ ] Teste: Home renderiza cards com dados mockados
3. [ ] Teste: DLQ página renderiza tabela com mensagens mockadas
4. [ ] Teste: Timeline busca e exibe resultado

### 8.4 Dependências

| Task | Depende de |
|------|------------|
| 8.1 | — (pode usar MeterListener + IOutboxStorage) |
| 8.2 | Fase 1 (Outbox storage) |
| 8.3 | 8.1, 8.2 |
| 8.4 | 8.1 |
| 8.5 | 8.3 |

### 8.5 Estimativa: **Alto** (2–3 sprints)

### 8.6 Riscos

| Risco | Probabilidade | Impacto | Mitigação |
|-------|---------------|---------|-----------|
| **RCL Blazor Server com SignalR** — requer runtime interativo e WebSockets | Média | Médio | SSR progressivo: funcional sem JS, melhor com SignalR |
| **Dashboard sem storage** — sem outbox/inbox configurado, páginas ficam vazias | Alta | Médio | Fallback para "N/A" ou "unconfigured"; mensagem clara |
| **Performance do MetricsCollector** — polling do MeterListener pode ser caro | Baixa | Baixo | Cache com `RefreshIntervalSeconds`; evitar chamadas síncronas |

---

## Fase 9: CLI Funcional

### 9.1 Objetivo de Negócio

Transformar a CLI de um skeleton com stubs em uma ferramenta global `dotnet-corepulse` que:
- Consulta dados reais de um app CorePulse rodando (via HTTP/gRPC ou connection string direta)
- Permite diagnóstico remoto (doctor, metrics, outbox inspect/replay)
- Scaffolda consumers e producers com geração de arquivos reais
- Funciona em pipelines CI (modo `--json`)

### 9.2 Situação Atual

- 7 comandos no `Program.cs` (314 linhas, Spectre.Console.Cli)
- Apenas `info` é real (lê assembly version, ActivitySources, transports)
- `doctor`, `metrics`, `outbox inspect`, `outbox replay` — stubs com dados hardcoded
- `new consumer`, `new producer` — só logam, não escrevem arquivos
- CLI não tem acesso a storage, transport, ou HTTP

### 9.3 Tasks Detalhadas

#### Task 9.1 — Criar CorePulseClient HTTP/gRPC para comunicação remota

**Descrição:** Cliente HTTP que se conecta ao endpoint `/corepulse/` do app alvo:
- `GET /corepulse/metrics` → `MetricsSnapshot` JSON
- `GET /corepulse/outbox?state=pending` → `OutboxMessage[]` JSON
- `POST /corepulse/outbox/{id}/replay` → `{replayed: true}` JSON
- `GET /corepulse/health` → health check
- `GET /corepulse/doctor` → `CheckResult[]` JSON

**Arquivos afetados:**
- `src/CorePulse.Tools.Cli/Services/CorePulseHttpClient.cs` — Cliente HTTP
- `src/CorePulse.Tools.Cli/Models/` — DTOs para responses

**Critérios de aceite:**
1. [ ] `CorePulseHttpClient` faz GET/POST para endpoints CorePulse
2. [ ] Suporta `--connection-string` ou `--endpoint` como argumento
3. [ ] Fallback para `http://localhost:5000/corepulse` se nenhum endpoint fornecido
4. [ ] Timeout configurável (default 10s)
5. [ ] Erro claro se app não está rodando ou endpoint não existe

#### Task 9.2 — Implementar `doctor` real

**Descrição:** Conectar todos os checks a serviços reais:
- `CorePulse.Abstractions` — check assembly reference (atual)
- `InMemory transport` — check se registrado (atual)
- `RabbitMQ connection` — ping no broker via `ConnectionFactory.CreateConnection().Close()`
- `Outbox schema` — verificar se tabela `cp_outbox_messages` existe via `SELECT 1`
- `OTLP endpoint` — HTTP probe no endpoint configurado
- `Dashboard reachable` — GET `/corepulse/health` e verificar 200

**Arquivos afetados:**
- `src/CorePulse.Tools.Cli/Commands/DoctorCommand.cs` — Extrair de Program.cs

**Critérios de aceite:**
1. [ ] `doctor` sem args → verifica ambiente local (assembly, transport)
2. [ ] `doctor --endpoint http://app:5000` → checks remotos (broker, schema, OTLP, dashboard)
3. [ ] Checks mostram ✅ verde / ❌ vermelho / ⚠️ warn
4. [ ] `--json` retorna array `[{check, status, message}]`
5. [ ] Exit code 0 se todos checks verdes, 1 se algum warn, 2 se algum fail

#### Task 9.3 — Implementar `outbox inspect` e `outbox replay` reais

**Descrição:** Comandos que consultam o outbox storage:
- `outbox inspect --state pending` → lista mensagens pendentes
- `outbox inspect --state dead` → lista mensagens mortas
- `outbox inspect --all` → todas as mensagens
- `outbox replay <id>` → reseta mensagem de dead para pending

**Arquivos afetados:**
- `src/CorePulse.Tools.Cli/Commands/OutboxInspectCommand.cs`
- `src/CorePulse.Tools.Cli/Commands/OutboxReplayCommand.cs`

**Critérios de aceite:**
1. [ ] `outbox inspect` lista mensagens reais (não tabela vazia)
2. [ ] `outbox replay <id>` efetivamente reseta o estado
3. [ ] Modo remoto (`--endpoint`) usa CorePulseHttpClient
4. [ ] Modo local (`--connection-string`) acessa storage direto
5. [ ] `--json` retorna dados serializáveis
6. [ ] Teste: `outbox replay` com id inexistente → erro claro

#### Task 9.4 — Implementar `metrics` real

**Descrição:** Comando que obtém snapshot de métricas do app:
- Modo remoto: `GET /corepulse/metrics` via CorePulseHttpClient
- Modo local: lê `MeterListener` ou contadores do processo atual

**Arquivos afetados:**
- `src/CorePulse.Tools.Cli/Commands/MetricsCommand.cs`

**Critérios de aceite:**
1. [ ] `metrics` exibe tabela com Produced, Consumed, DLQ, Outbox Backlog
2. [ ] Dados reais (não zeros)
3. [ ] `--json` retorna snapshot serializável
4. [ ] `--watch` mode atualiza a cada 5s (igual `watch` do dotnet-counters)

#### Task 9.5 — Implementar scaffold `new consumer` e `new producer` reais

**Descrição:** Gerar arquivos .cs no disco com templates:
- `new consumer OrderCreated` → `OrderCreatedConsumer.cs` com classe implementando `IConsumer<OrderCreated>`
- `new producer OrderPlaced` → `OrderPlaced.cs` (event record) + `OrderPlacedProducer.cs` (classe com método Publish)
- Templates embutidos no assembly (string interpolation)
- Namespace derivado do projeto ou argumento `--namespace`

**Arquivos afetados:**
- `src/CorePulse.Tools.Cli/Templates/ConsumerTemplate.cs` — Template embutido
- `src/CorePulse.Tools.Cli/Templates/ProducerTemplate.cs` — Template embutido
- `src/CorePulse.Tools.Cli/Commands/NewConsumerCommand.cs`
- `src/CorePulse.Tools.Cli/Commands/NewProducerCommand.cs`

**Critérios de aceite:**
1. [ ] `new consumer OrderCreated` → `OrderCreatedConsumer.cs` gerado no diretório atual
2. [ ] `new consumer OrderCreated --output ./Consumers` → arquivo em `./Consumers/`
3. [ ] `new producer OrderPlaced` → `OrderPlaced.cs` + `OrderPlacedProducer.cs`
4. [ ] Namespace correto: `--namespace MyApp.Messages` ou detectado do projeto
5. [ ] Arquivos têm usando statements corretos (`CorePulse.Abstractions`, `CorePulse.Contracts`)
6. [ ] Teste: scaffold em pasta temporária → arquivos existem com conteúdo esperado

#### Task 9.6 — Testes da CLI

**Descrição:** Testes unitários para cada comando usando fakes e diretórios temporários.

**Arquivos afetados:**
- `tests/CorePulse.UnitTests/Cli/CliCommandSpecs.cs` — Testes parametrizados

**Critérios de aceite:**
1. [ ] Teste: `info --json` retorna JSON válido
2. [ ] Teste: `doctor` comendpoint mock → checks retornam status esperado
3. [ ] Teste: `new consumer` → arquivo gerado com classe correta
4. [ ] Teste: `new producer` → arquivos gerados com classe correta
5. [ ] Teste: `outbox replay` com id inválido → exit code 1

### 9.4 Dependências

| Task | Depende de |
|------|------------|
| 9.1 | — (HTTP client puro) |
| 9.2 | 9.1 (modo remoto) |
| 9.3 | 9.1 (modo remoto) |
| 9.4 | 9.1 (modo remoto) |
| 9.5 | — (templates independentes) |
| 9.6 | 9.2, 9.3, 9.4, 9.5 |

### 9.5 Estimativa: **Médio** (2 sprints)

### 9.6 Riscos

| Risco | Probabilidade | Impacto | Mitigação |
|-------|---------------|---------|-----------|
| **CLI depende de app rodando** — sem endpoint, comandos não funcionam | Alta | Médio | Modo local com connection string direta ao banco; modo offline com `info` e `doctor` |
| **Scaffold conflict** — sobrescrever arquivos existentes sem aviso | Média | Baixo | Verificar se arquivo existe; prompt de confirmação; flag `--force` |
| **HTTP client sem auth** — endpoint CorePulse exposto sem autenticação | Média | Alto | Documentar que dashboard/auth é responsabilidade do host; CLI não gerencia auth |

---

## Fase 10: OTel Compatível .NET 10

### 10.1 Objetivo de Negócio

Garantir que `AddCorePulseTelemetry()` funcione corretamente com .NET 10 SDK final, e que todos os spans e métricas sigam o semantic convention (semconv) estável de mensageria OpenTelemetry, permitindo tracing distribuído cross-service e monitoramento Prometheus/Grafana.

### 10.2 Situação Atual

- `Directory.Packages.props` referencia `OpenTelemetry` 1.12.0
- `CorePulseTelemetryExtensions.cs` configura `AddOpenTelemetry()`, `WithMetrics()`, `WithTracing()`
- SDK atual é .NET 10 preview/RC
- Há risco de incompatibilidade entre OpenTelemetry 1.12.0 e .NET 10 final
- TelemetryFilter existe (cria spans para publish/send/consume) mas **não é wireado** no pipeline de consume
- ActivitySources "CorePulse.Messaging" e "CorePulse.Outbox" criam spans
- Métricas via `System.Diagnostics.Metrics.Meter` funcionam

### 10.3 Tasks Detalhadas

#### Task 10.1 — Diagnosticar compatibilidade OTel + .NET 10 final

**Descrição:** Quando .NET 10 SDK final for lançado:
1. Atualizar SDK no CI e local
2. Executar smoke test que configura `AddCorePulseTelemetry()` com export OTLP
3. Verificar se spans e métricas são emitidos sem exceção
4. Verificar se Jaeger/Tempo recebe os spans

**Arquivos afetados:**
- `tests/CorePulse.UnitTests/Diagnostics/TelemetrySmokeSpecs.cs` — Smoke test

**Critérios de aceite:**
1. [ ] Smoke test passa com .NET 10 final + OpenTelemetry 1.12.0 (ou versão compatível)
2. [ ] Log de diagnóstico mostra versão do OTel SDK e .NET runtime
3. [ ] Se falha, mensagem clara com versão mínima requerida
4. [ ] CI pipeline testa .NET 10 + última versão OTel disponível

#### Task 10.2 — Atualizar versões do OTel SDK

**Descrição:** Tentar upgrade para última versão do OpenTelemetry disponível no momento da liberação:
- OpenTelemetry 1.13+ / 1.14+ se suportar .NET 10
- OpenTelemetry.Exporter.OpenTelemetryProtocol — mesma versão
- OpenTelemetry.Exporter.Prometheus.AspNetCore — se disponível
- OpenTelemetry.Extensions.Hosting — se necessário

**Arquivos afetados:**
- `Directory.Packages.props` — Atualizar versões
- `src/CorePulse.Core/Diagnostics/CorePulseTelemetryExtensions.cs` — Adaptar se houver breaking changes

**Critérios de aceite:**
1. [ ] Smoke test passa com nova versão
2. [ ] Sem breaking changes na API (ou código adaptado)
3. [ ] Todos os testes de diagnóstico continuam verdes
4. [ ] HelloWorld com Jaeger mostra spans: publish → receive → process → settle

#### Task 10.3 — Verificar spans semconv estável

**Descrição:** Auditar se todos os spans importantes seguem o [semconv mensageria estável](https://opentelemetry.io/docs/specs/semconv/messaging/):

| Operação | Span Name | Tags Obrigatórias | Status |
|----------|-----------|-------------------|--------|
| Publish | `{destination} publish` | `messaging.system`, `messaging.destination.name`, `messaging.operation.type=publish` | ✅ Existe |
| Send | `{destination} send` | `messaging.operation.type=send` | ✅ Existe |
| Receive | `{destination} receive` | `messaging.source.name`, `messaging.operation.type=receive` | ⚠️ Não wireado |
| Process | `{destination} process` | `messaging.consumer.name`, `messaging.operation.type=process` | ⚠️ Não wireado |
| Settle | ack/nack | `messaging.settlement.kind=ack/nack` | ❌ Não existe |

**Arquivos afetados:**
- `src/CorePulse.Core/Diagnostics/TelemetryConsumeFilter.cs` — Garantir spans receive + process + settle
- `src/CorePulse.Core/Diagnostics/CorePulseDiagnostics.cs` — ActivitySource constants
- `tests/CorePulse.UnitTests/Diagnostics/TelemetrySpecs.cs` — Novo teste de semconv

**Critérios de aceite:**
1. [ ] Span `receive` criado com `messaging.operation.type=receive`
2. [ ] Span `process` criado com `messaging.operation.type=process`
3. [ ] Span `settle` criado com `messaging.settlement.kind=ack/nack`
4. [ ] Tags semconv em todos os spans: `messaging.system`, `messaging.destination.name`, `messaging.message.id`
5. [ ] `messaging.message.body.size` presente quando tamanho disponível
6. [ ] Teste: `ActivityListener` captura spans e verifica tags semconv

#### Task 10.4 — Verificar propagação traceparent/baggage

**Descrição:** Garantir que:
- Mensagens publicadas carregam header `traceparent` (W3C)
- Mensagens publicadas carregam header `baggage` (W3C)
- Consumer extrai `traceparent` e cria span filho
- Consumer restaura `Baggage.Current` do header

**Arquivos afetados:**
- `src/CorePulse.Core/Diagnostics/TelemetryFilter.cs` — Propagar no publish
- `src/CorePulse.Core/Consumers/ConsumerHost.cs` — Extrair no consume
- `tests/CorePulse.UnitTests/Diagnostics/PropagationSpecs.cs` — Teste E2E

**Critérios de aceite:**
1. [ ] Header `traceparent` presente na mensagem publicada
2. [ ] Header `baggage` presente na mensagem publicada (se `Baggage.Current` não vazio)
3. [ ] Span de consume herda `traceId` do producer
4. [ ] `Baggage.Current.GetBaggage("tenant")` funciona no consumer
5. [ ] Teste: publish → consume → mesmo traceId

#### Task 10.5 — Documentar workaround (se necessário)

**Descrição:** Se OTel SDK não for compatível com .NET 10 na data da release, documentar workaround. Manter compatibilidade com .NET 8 como target alternativo.

**Arquivos afetados:**
- `docs/opentelemetry-compatibility.md` — Novo (se necessário)

**Critérios de aceite:**
1. [ ] Documento claro com steps de downgrade/workaround
2. [ ] CI testa ambos .NET 8 e .NET 10
3. [ ] HelloWorld funcional nos dois targets

### 10.4 Dependências

| Task | Depende de |
|------|------------|
| 10.1 | — (aguarda .NET 10 final) |
| 10.2 | 10.1 |
| 10.3 | Fase 7 (TelemetryConsumeFilter wireado) |
| 10.4 | Fase 7 (propagação depende de pipeline) |
| 10.5 | 10.1 (se falha) |

### 10.5 Estimativa: **Médio** (1–2 sprints, pode ser bloqueante)

### 10.6 Riscos

| Risco | Probabilidade | Impacto | Mitigação |
|-------|---------------|---------|-----------|
| **Upstream incompatível** — OpenTelemetry SDK não suporta .NET 10 final | Média | Alto | Documentar workaround; manter .NET 8 target funcional |
| **Breaking change na API OTel** — método `AddOtlpExporter` muda assinatura | Média | Médio | Testes de compatibilidade; CI multi-target |
| **Prometheus exporter beta** — versão beta quebra com .NET 10 | Média | Baixo | Remover Prometheus exporter do core; documentar como add-on |

---

## Grafo de Dependências Entre Fases

```
Fase 6 (Inbox) ──────────► Fase 7 (Pipeline Filters)
        │                          │
        │                          ▼
        └─────────────────► Fase 7.1 (InboxFilter é primeiro filtro do pipeline)

Fase 7 (Pipeline) ────────► Fase 10.3 (TelemetryConsumeFilter wireado → spans semconv)
        │
        ▼
Fase 10.4 (Propagação traceparent requer pipeline wireado)

Fase 5 (Outbox Storage) ──► Fase 8.2 (OutboxInspector)
        │                    Fase 9.3 (CLI outbox inspect/replay)
        │
        ▼
Fase 8.3 (Dashboard conectado ao storage)

Fase 7 (OTel Metrics) ────► Fase 8.1 (MetricsCollector)
                             Fase 9.4 (CLI metrics)

Fase 10 (OTel) ───────────── Independente (pode ser paralelo às fases 6-9)
```

### Caminho Crítico

```
Fase 6 → Fase 7 → Fase 8 (Dashboard depende de pipeline + storage)
                            ↘ Fase 9 (CLI depende de storage)
Fase 10 (paralelo, independente)
```

---

## Cronograma Recomendado

| Sprint | Foco | Fases | Entregas Principais |
|--------|------|-------|---------------------|
| 7 | Inbox + Preparação Pipeline | **Fase 6** + Fase 7.1 | InboxFilter wireado no ConsumerHost; ConsumerPipelineFactory |
| 8 | Pipeline de Consume | **Fase 7** (7.2, 7.3) | ConsumerHost usando pipeline; builder ConfigurePipeline; backward compat |
| 9 | Pipeline Finalização | Fase 7 (7.4, 7.5) | Testes de integração; benchmark; ajustes |
| 10 | Dashboard Serviços | **Fase 8** (8.1, 8.2) | IMetricsCollector; IOutboxInspector; serviços reais |
| 11 | Dashboard Páginas | Fase 8 (8.3, 8.4) | Páginas conectadas; SignalR realtime |
| 12 | Dashboard Testes + CLI | Fase 8 (8.5) + **Fase 9** (9.1, 9.5) | Testes Dashboard; CorePulseHttpClient; scaffold real |
| 13 | CLI Comandos | Fase 9 (9.2, 9.3, 9.4) | doctor, outbox inspect/replay, metrics reais |
| 14 | CLI Testes + OTel Diagnóstico | Fase 9 (9.6) + **Fase 10** (10.1, 10.2) | Testes CLI; diagnóstico .NET 10; upgrade OTel |
| 15 | OTel Finalização | Fase 10 (10.3, 10.4, 10.5) | Spans semconv completos; propagação W3C; documentação |
| 16 | Release v1.0 | Todas | HelloWorld final; DocFX; CHANGELOG; artefatos |

---

## Resumo de Esforço Total

| Fase | Esforço | Sprints | Testes a criar | Arquivos a modificar | Histórias Referência |
|------|---------|---------|----------------|----------------------|---------------------|
| 6 — Inbox Filter | Baixo | 1 | ~8 | 3–5 | E6-01, E6-02 |
| 7 — Pipeline Filters | Alto | 2–3 | ~15 | 6–10 | E4-01, E4-02, E4-03, E4-04 |
| 8 — Dashboard UI | Alto | 2–3 | ~10 | 15–25 | E9-01, E9-02 |
| 9 — CLI Funcional | Médio | 2 | ~12 | 10–15 | E8-01 |
| 10 — OTel .NET 10 | Médio | 1–2 | ~8 | 4–8 | E7-01, E7-02, E7-03 |
| **Total** | | **8–11 sprints** | **~53 testes** | **~38–63 arquivos** | **11 histórias** |

---

## Métricas de Sucesso

| Fase | Métrica | Critério |
|------|---------|----------|
| **6** | ConsumerHost com Inbox wireado | Mensagem duplicada → handler executado 1x |
| **6** | Testes de integração Inbox | 3 novos testes verdes |
| **7** | ConsumerHost usa pipeline | Nenhum retry inline restante |
| **7** | Pipeline configurável via builder | `ConfigurePipeline` exposto e testado |
| **7** | Backward compatibility | 137 testes existentes continuam verdes |
| **8** | Dashboard exibe dados reais | Nenhum hardcoded nas páginas |
| **8** | SignalR realtime | Métricas atualizam sem refresh |
| **9** | `doctor` real | Pelo menos 4 checks com probe real |
| **9** | `outbox inspect` real | Retorna dados do storage |
| **9** | Scaffold gera arquivos | `new consumer` escreve arquivo em disco |
| **10** | OTel smoke test | Passa sem exceção no .NET 10 final |
| **10** | Spans semconv completos | 5 spans: create/publish, send, receive, process, settle |
| **10** | Propagação traceparent | Mesmo traceId do producer ao consumer |
| **Global** | Testes totais | ≥ 180 testes passando |
| **Global** | HelloWorld funcional | Publish → consume → dashboard → CLI end-to-end |

---

## Riscos Globais

| Risco | Probabilidade | Impacto | Mitigação |
|-------|---------------|---------|-----------|
| **Escopo excessivo** — 5 fases, 11 sprints, ~53 novos testes | Média | Médio | Priorizar fases 6 (Inbox) e 7 (Pipeline) como caminho crítico; fases 8–9 podem ser reduzidas no MVP |
| **Pipeline regression** — 6 filtros encadeados podem ter interações inesperadas | Média | Alto | Testes de composição (Task 7.5); benchmark contínuo |
| **Dashboard + CLI sem storage** — se outbox não configurado, dashboard/CLI ficam limitados | Alta | Médio | Fallback para "unconfigured"; mensagens claras de configuração |
| **Dependência de terceiros** — OTel SDK, Prometheus, SignalR podem quebrar | Baixa | Alto | CI multi-target; versões fixadas em `Directory.Packages.props` |

---

## Recomendação de Execução

### Sprint 7 (Prioridade Máxima)
1. **Fase 6** completa — InboxFilter wireado (1 sprint, baixo esforço)
2. **Fase 7.1** — ConsumerPipelineFactory (base para toda fase 7)

### Sprints 8–9 (Prioridade Alta)
3. **Fase 7** completa — Pipeline integrado no ConsumerHost

### Sprints 10–13 (Prioridade Média)
4. **Fase 8** — Dashboard real
5. **Fase 9** — CLI real

### Sprints 14–15 (Paralelo / Bloqueante)
6. **Fase 10** — OTel .NET 10 (pode começar antes se SDK final estiver disponível)

### Sprint 16 — Release
7. HelloWorld final, DocFX, CHANGELOG, artefatos NuGet

---

**Gerado por:** Morgan (AIOX Product Manager)
**Data:** 2026-07-15
**Revisões:** v1.0 — Plano de evolução para fases 6–10 do CorePulse Framework
