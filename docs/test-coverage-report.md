# Relatório de Cobertura de Testes — CorePulse

**Data:** 2026-07-21 | **Gerado por:** Agente de Revisão de Testes

## Estado Geral

| Métrica | Valor |
|---------|-------|
| Total de testes | 148 |
| Passando | 142 |
| Falhando | 0 |
| Skipped (Docker) | 6 |
| Projetos com teste | 4/10 |
| Cobertura estimada (core) | ~70% |
| Cobertura estimada (geral) | ~35% |

## Cobertura por Projeto

| Projeto | Testes | Cobertura | Status |
|---------|--------|-----------|--------|
| CorePulse.Abstractions | ~30 (indireto) | ✅ Boa | Primitives, contratos, contextos, serialização |
| CorePulse.Core (Builder) | 9 | ✅ Boa | CorePulseBuilderSpecs |
| CorePulse.Core (Bus) | ~20 | ✅ Boa | MessageBusSpecs + ContractSpecs |
| CorePulse.Core (Pipeline) | ~30 | ✅ Boa | Retry, CB, RateLimiter, Inbox, DLQ |
| CorePulse.Core (Diagnostics) | ~15 | ✅ Boa | TelemetrySpecs + MetricsSpecs |
| CorePulse.Core (Outbox/Inbox) | ~15 | ✅ Boa | Dispatcher + retention |
| CorePulse.Transports.InMemory | 8 | ✅ Boa | Único transporte com testes unitários |
| CorePulse.Transports.RabbitMQ | 4 | ⚠️ Parcial | Só RequiresDockerFact, sem unit specs |
| CorePulse.Transports.Kafka | 2 | ⚠️ Parcial | Só RequiresDockerFact |
| CorePulse.Transports.AzureServiceBus | 2 | ⚠️ Parcial | Só naming/options |
| CorePulse.Tools.Cli | 0 | ❌ Nenhum | 7 comandos sem teste |
| CorePulse.Dashboard | 0 | ❌ Nenhum | 5 pages + 2 services + 6 endpoints |
| CorePulse.Storage.EFCore | 0 | ❌ Nenhum | Outbox + Inbox storage reais |
| CorePulse.Storage.Marten | 0 | ❌ Nenhum | Sem testes |

## Lacunas Críticas

### 1. CLI (CorePulse.Tools.Cli) — 7 comandos sem teste
- `info`, `doctor`, `metrics`, `outbox inspect`, `outbox replay`, `new consumer`, `new producer`
- `CorePulseHttpClient` sem teste de unidade
- Sugestão: testar com `StringWriter` + `IConsole` mock do Spectre.Console

### 2. Dashboard (CorePulse.Dashboard) — 0 testes
- 5 Blazor pages (Home, Timeline, Outbox, DLQ, Metrics) sem teste
- `DefaultMetricsCollector` sem teste de concorrência
- `DefaultOutboxInspector` sem teste
- Sugestão: testar serviços com xUnit, pages com bUnit

### 3. RabbitMQ — sem testes unitários (só Docker)
- `RabbitMqOptions` validation, `NamingConvention`, `RabbitMqConnectionManager` (com connection string mock)
- Kafka tem `KafkaUnitSpecs.cs` — RabbitMQ deveria ter `RabbitMqUnitSpecs.cs`

### 4. OutboxDispatcher — zero testes
- `DispatchAsync` usa reflection — propenso a quebra silenciosa
- `OutboxRetentionService` — lógica de purge não testada

### 5. ConsumerHost / ConsumerRegistry — zero testes
- Registration + message routing sem cobertura

## Top 5 Recomendações

1. **Criar `RabbitMqUnitSpecs`** (naming, options, ConnectionManager) — estimativa: 2h
2. **Testar `OutboxDispatcher.DispatchAsync`** com mocks — estimativa: 3h
3. **Testar `DefaultMetricsCollector`** (concorrência + history window) — estimativa: 1h
4. **Testar `DefaultOutboxInspector`** com FakeIOutboxStorage — estimativa: 1h
5. **Testar `CorePulseHttpClient`** com HttpClient mock — estimativa: 2h

**Total estimado para cobertura mínima aceitável:** ~15h
