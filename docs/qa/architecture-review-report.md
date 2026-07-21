# Relatório de Revisão Arquitetural — CorePulse

**Data:** 2026-07-21
**Versão analisada:** 1.0.0-preview.1
**Escopo:** docs/architecture.md, docs/stories/*, src/{CorePulse.Abstractions, CorePulse.Core, Transports.*, Storage.*}

---

## Sumário Executivo

A arquitetura do CorePulse está bem concebida no papel (ADR-001 a ADR-009), mas a implementação atual apresenta **3 violações críticas**, **5 violações moderadas**, e **3 riscos estruturais**. O principal gap é a discrepância entre o que o `docs/architecture.md` declara e o que o código implementa — notadamente a fusão da camada `Observability.Telemetry` dentro de `Core`, a ausência de transactional outbox real, e o uso de reflexão em hot path que contradiz o princípio AOT-friendly.

---

## 1. VIOLAÇÕES

### 🔴 CRÍTICA — V1: OpenTelemetry embutido no Core (viola Ports & Adapters)

**Onde:** `src/CorePulse.Core/CorePulse.Core.csproj` (linhas 21-26)
**O que diz o architecture.md:**
> "Core depende apenas de Abstractions + BCL + MS DI abstractions (Microsoft.Extensions.DependencyInjection.Abstractions)."
> §7.5 ADR-005: "Nenhum adaptador de OpenTelemetry SDK é dependência obrigatória do app — opt-in via AddCorePulseTelemetry()."

**Realidade:** `Core.csproj` referencia:
- `OpenTelemetry` (1.16.0)
- `OpenTelemetry.Extensions.Hosting` (1.16.0)
- `OpenTelemetry.Exporter.OpenTelemetryProtocol` (1.16.0)
- `OpenTelemetry.Exporter.Prometheus.AspNetCore` (1.16.0)

O projeto separado `CorePulse.Observability.Telemetry` definido no architecture.md **não existe**. A classe `CorePulseTelemetryExtensions` que configura OTel SDK está dentro de `Core`.

**Impacto:**
- Todo adotante carrega OTel SDK mesmo sem usar.
- Trocar OTel por outro provider exige fork do Core.
- Violação direta do ADR-005 e do princípio de Ports & Adapters declarado.

**Recomendação:** Extrair `Diagnostics/CorePulseTelemetryExtensions.cs`, `TelemetryOptions.cs`, e as dependências OTel para um novo projeto `CorePulse.Observability.Telemetry`. Deixar em Core apenas `CorePulseDiagnostics` (que usa `System.Diagnostics.ActivitySource` e `System.Diagnostics.Metrics.Meter` — BCL pura).

---

### 🔴 CRÍTICA — V2: Reflexão no OutboxDispatcher (viola AOT-friendly)

**Onde:** `src/CorePulse.Core/Outbox/OutboxDispatcher.cs` (linhas 17, 27-29)

```csharp
private static readonly MethodInfo PublishAsyncMethod = typeof(IProducer).GetMethod("PublishAsync")!;
var genericMethod = CachedMethods.GetOrAdd(messageType, t => PublishAsyncMethod.MakeGenericMethod(t));
var resultTask = (Task)genericMethod.Invoke(producer, new object[] { context, ct })!;
```

Também `Activator.CreateInstance(contextType, ...)` na linha 36.

**O que diz o architecture.md:**
> "AOT-friendly" (princípio §1.2)
> "Pipeline unificado IFilter<T> — composição declarativa, ordenação previsível, sem reflection" (ADR-002)

**Realidade:** O `OutboxDispatcher` usa `MethodInfo.GetMethod`, `MakeGenericMethod`, `Activator.CreateInstance`, e `MethodInfo.Invoke` — **tudo no hot path de dispatch**. O trimmer/IL linker do AOT não consegue preservar tipos resolvidos por nome (`Type.GetType(messageTypeName)` na linha 22). Isso quebrará em `dotnet publish /p:PublishAot=true`.

**Impacto:**
- `PublishAot` tem alta probabilidade de falha em produção.
- Performance degradada por reflection no caminho quente.
- Anula o esforço de fazer o pipeline IFilter ser AOT-friendly.

**Recomendação:** Substituir por:
1. Um `IDispatchStrategy<T>` genérico registrado em DI por tipo de mensagem.
2. Ou source generator que gera os métodos typed em compile-time.
3. Ou `ITransport.DispatchAsync<T>(byte[] payload, ...)` com callbacks tipados, eliminando `MakeGenericMethod`.

---

### 🔴 CRÍTICA — V3: Transactional Outbox sem transação

**Onde:** `src/CorePulse.Core/Bus/MessageBus.cs` (linhas 49, 59, 79, 89)

```csharp
await _outboxStorage.EnqueueAsync(outboxMessage, transaction: null, cancellationToken);
```

**O que diz o architecture.md:**
> Diagrama §6.1 mostra: `begin tx → BusinessUpdate() → EnqueueAsync(msg, tx) → commit tx`
> §5.1: "Registro da mensagem no outbox faz parte da mesma transação do EF Core."

**Realidade:** O parâmetro `transaction` é sempre `null`. Nem `MessageBus.Publish` nem `MessageBus.Send` recebem ou gerenciam escopo transacional. O `EFCoreOutboxStorage.EnqueueAsync` cria seu próprio `DbContext` e faz `SaveChangesAsync` em escopo isolado — não há atomicidade com a operação de negócio do chamador.

**Impacto:**
- Se o app falha entre a operação de negócio e o outbox enqueue, a mensagem é perdida.
- O pattern transactional outbox inteiro perde sua garantia central.
- `IDbTransaction? transaction` na interface `IOutboxStorage` (linha 11 de `IOutboxStorage.cs`) é dead code — nunca usado.

**Recomendação:** Ou (a) prover um `IOutboxStorage.EnqueueInTransactionAsync` que participa de `DbTransaction` do app, ou (b) adotar Unit of Work pattern onde o outbox enqueue ocorre antes do commit da transação de negócio, compartilhando o mesmo `DbContext`/`DbConnection`.

---

### 🟡 MODERADA — V4: Inconsistência architecture.md vs implementação (dependências)

**Onde:** `docs/architecture.md` §2.2 (linhas 169-176)

**O que diz:**
> "Adapters (Transports.*, Storage.*, Observability.*) dependem de Core + Abstractions."

**Realidade:** Todos os transportes e storages (RabbitMQ, InMemory, Kafka, ASB, EFCore, Marten) dependem **apenas de Abstractions**. Nenhum referencia Core.

**Impacto:**
- A documentação está errada, o que confunde novos contribuidores.
- Na prática, a dependência só de Abstractions é **melhor** que o descrito — as SPIs estão todas em Abstractions. Documentação precisa ser corrigida.

---

### 🟡 MODERADA — V5: Instrumentação duplicada

**Onde:** 
- `src/CorePulse.Core/Bus/MessageBus.cs` (linhas 41-43)
- `src/CorePulse.Core/Diagnostics/TelemetryFilter.cs` (linhas 17, 72, 141)

**Problema:** `MessageBus.Publish` e `MessageBus.Send` já criam activities manualmente. Ao mesmo tempo, `TelemetryPublishFilter` e `TelemetrySendFilter` também criam activities. Dependendo da configuração do pipeline, spans podem ser duplicados.

**Impacto:**
- Spans duplicados no Jaeger/Tempo.
- Métricas infladas (ProducedCount incrementado duas vezes).

**Recomendação:** Remover a instrumentação manual de `MessageBus.cs` e delegar completamente aos filtros de pipeline. Ou marcar a instrumentação do MessageBus como condicional (ex.: só quando não há `TelemetryFilter` registrado).

---

### 🟡 MODERADA — V6: `SystemTextJsonSerializer` sem suporte AOT

**Onde:** `src/CorePulse.Core/Serialization/SystemTextJsonSerializer.cs` (linha 28)

```csharp
public Message Deserialize(byte[] body, Type messageType)
{
    return (Message?)JsonSerializer.Deserialize(body, messageType, Options)
        ?? throw new InvalidOperationException(...);
}
```

**Problema:** `JsonSerializer.Deserialize(body, messageType, Options)` usa o overload não-genérico que depende de reflection em runtime. Para AOT, é necessário usar `JsonSerializer.Deserialize<T>(body, Options)` com source generated contexts.

**Impacto:**
- `PublishAot` pode falhar em runtime para deserialização de mensagens.
- O `Type.GetType(messageTypeName)` no `OutboxDispatcher` (linha 22) agrava ainda mais.

**Recomendação:** Criar um `JsonSerializerContext` source-generated e usar `JsonSerializer.Deserialize(sourceGenContext.GetTypeInfo(messageType), body)`. Ou migrar o serializer para aceitar `JsonSerializerContext` via DI.

---

### 🟡 MODERADA — V7: Request/Reply não implementado

**Onde:** `src/CorePulse.Core/Bus/MessageBus.cs` (linhas 98-113)

```csharp
throw new NotSupportedException("Request/reply not yet implemented.");
```

**Problema:** `CreateRequestClient` lança `NotSupportedException` para todos os overloads. A interface `IMessageBus` na Abstractions expõe o método, mas ele não funciona. Architecture.md e ADRs descrevem o fluxo de request/reply (diagrama §6.3) como parte do MVP.

**Impacto:**
- API incompleta mesmo em preview.
- Adotantes não podem usar request/reply.

---

### 🟡 MODERADA — V8: Serializador injetado vs IoC inconsistente

**Onde:** `src/CorePulse.Core/Builder/CorePulseBuilderExtensions.cs` (linha 32)

```csharp
services.AddSingleton<ISerializer, SystemTextJsonSerializer>();
```

**Problema:** O serializador é registrado automaticamente com implementação concreta `SystemTextJsonSerializer`, não permitindo troca de serializador (MessagePack, Protobuf, etc.). O architecture.md descreve `ISerializer` como SPI, mas não há extensão para trocá-lo.

**Impacto:**
- Limitado a JSON.
- Quem quiser Protobuf/MessagePack precisa substituir a registro manual e pode conflitar com defaults.

**Recomendação:** Adicionar `CorePulseConfig.UseSerializer<T>()` onde T : ISerializer, com override explícito.

---

### 🟡 MODERADA — V9: Kafka/ASB sem testes e sem garantia de funcionamento

**Onde:** `src/CorePulse.Transports.Kafka/*`, `src/CorePulse.Transports.AzureServiceBus/*`

**Evidência:**
- Nenhum dos dois aparece no slnx `tests/` folder.
- `CorePulse.Transports.AzureServiceBus` não tem sequer pasta `obj/` para ambos TFMs (só net10.0).
- `KafkaTransport.StartAsync` é um `return Task.CompletedTask` vazio — não abre conexão real.

**Impacto:**
- Transportes declarados mas não testáveis.
- Risco de breaking changes ao finalizar implementação.

---

## 2. RISCOS

### 🟠 R1 — Acoplamento de versão OTel em Core

Core depende de OpenTelemetry **1.16.0** específica. Se a Microsoft lançar OTel SDK 1.17 com breaking changes ou se o adotante quiser usar uma versão diferente, há conflito de bindings. Como as dependências estão em Core (não em adapter separado), a solução exige release de nova versão do CorePulse.

### 🟠 R2 — `MartenOutboxStorage` bypassa Marten sessions

`src/CorePulse.Storage.Marten/Storage/MartenOutboxStorage.cs` usa `NpgsqlConnection`/`NpgsqlCommand` diretamente, ignorando completamente a `DocumentSession` do Marten. Isso significa:
- Perde tracking de mudanças, eventos, e listeners do Marten.
- A promessa de transactional guarantee via Marten sessions (architecture.md §5.2) não se sustenta.
- O adotante precisa gerenciar manualmente conexões e transações.
- Nome `MartenOutboxStorage` é enganoso — é na verdade um `RawPostgresOutboxStorage`.

### 🟠 R3 — InMemoryTransport referencia namespace `CorePulse.Diagnostics` sem depender de Core

`src/CorePulse.Transports.InMemory/Transport/InMemoryTransport.cs` linha 8:
```csharp
using CorePulse.Diagnostics;
```

O namespace `CorePulse.Diagnostics` existe parcialmente em Abstractions (só `IMessageEnricher`) e principalmente em Core. Atualmente a using não é usada (stale import), mas se alguém adicionar `CorePulseDiagnostics.RetryCount.Add(...)` no `InMemoryTransport`, isso criará uma **dependência circular** se `Core` também referenciasse `InMemoryTransport` indiretamente. Por enquanto é só um _smell_, mas vulnerável a regressão.

---

## 3. PONTOS FORTES

### ✅ PF1 — Abstrações limpas e minimalistas

`CorePulse.Abstractions` (netstandard2.0) depende apenas de `Microsoft.Bcl.AsyncInterfaces` + `Microsoft.Extensions.DependencyInjection.Abstractions` + `System.Text.Json`. As interfaces `IMessageBus`, `ITransport`, `IProducer`, `IConsumerChannel`, `IOutboxStorage`, `IInboxStorage` são coesas, cada uma com responsabilidade única. O namespace estável `CorePulse.Transports`, `CorePulse.Outbox`, `CorePulse.Inbox` permite que adapters implementem SPIs sem depender de Core.

### ✅ PF2 — Pipeline `IFilter<TContext>` bem desenhado

O pattern de middleware com `IFilter<TContext>` + `next.Send()` explícito (ADR-002) é limpo, ordenável, testável, e AOT-friendly por construção. As implementações concretas (`RetryFilter`, `InboxFilter`, `CircuitBreakerFilter`, `RateLimiterFilter`, `TelemetryFilter`, `RedeliveryFilter`, `ConsumerInvokerFilter`) seguem SRP. A separação `IConsumeFilter`, `IPublishFilter`, `ISendFilter` evita ambiguidade de tipos.

### ✅ PF3 — SKIP LOCKED/READPAST corretos em ambos storages

`EFCoreOutboxStorage` implementa corretamente:
- **Postgres:** `UPDATE ... WHERE id IN (SELECT id FROM ... FOR UPDATE SKIP LOCKED LIMIT @batch) RETURNING *`
- **SqlServer:** `SELECT TOP (@batch) ... WITH (UPDLOCK, READPAST) WHERE state = 0`

`MartenOutboxStorage` (embora bypassando Marten) implementa `FOR UPDATE SKIP LOCKED` corretamente via raw Npgsql.

### ✅ PF4 — Inbox com composite key (ADR-004)

`IInboxStorage` com chave `(MessageId, Endpoint[, ConsumerId])` está correta e implementada tanto em EF Core quanto via SQL raw no Marten. Isso permite pub/sub correto sem que um consumer bloqueie a idempotência do outro.

### ✅ PF5 — Transportes seguem SPI fielmente

Todos os 4 transportes implementam `ITransport`, `IProducer`, `IConsumerChannel`, `ITopologyPlanner`, e `ITransportCapabilities`. RabbitMQ e InMemory estão completos com DLX/DLQ, reconexão, e fault injection. Kafka e ASB têm a estrutura básica montada.

### ✅ PF6 — Categorização de exceções robusta

`TransientMessagingException`, `PoisonMessageException`, `BusinessDomainException` com `IExceptionClassifier` configurável. O `RetryFilter` usa a classificação para decidir retentar ou enviar à DLQ. Isso dá controle refinado sem acoplar políticas ao handler de negócio.

### ✅ PF7 — Tratamento de cross-cutting bem planejado

Observabilidade (ActivitySource desde a linha 1, propagação W3C traceparent), graceful shutdown, backpressure, rate limiter, circuit breaker, logging estruturado — todos documentados com implementação presente. A qualidade do `TelemetryFilter` (propagação traceparent/baggage, span links, métricas) é notável.

### ✅ PF8 — CI/CD e testes bem estruturados

4 camadas de testes (unit, in-memory, container Testcontainers, E2E docker-compose), pipeline AOT nightly, ArchUnitNET para verificação de dependências, coverlet com gate ≥80%. O uso de Reqnroll + Testcontainers para BDD de mensageria é uma abordagem madura.

---

## 4. RESUMO POR PRINCÍPIO

| Princípio | Arquitetura Declarada | Implementação Real | Conforme? |
|---|---|---|---|
| **Transport-agnostic** | SPIs em Abstractions; adapters isolados; Core não conhece adapter concreto | ✅ SPIs corretas em Abstractions. Transportes dependem só de Abstractions. | ✅ SIM |
| **AOT-friendly** | Reflexão mínima; pipeline IFilter sem reflection; PublishAot testado | ❌ OutboxDispatcher usa reflection pesada; serializer sem source-gen; Type.GetType() em runtime | ❌ NÃO (V2, V6) |
| **Transactional Outbox** | outbox enqueue na mesma tx da operação de negócio; commit atômico | ❌ `transaction: null` sempre; outbox em DbContext isolado; sem atomicidade | ❌ NÃO (V3) |
| **Ports & Adapters** | Observability separado em adapter; Core sem dependência de OTel | ❌ OTel SDK embutido em Core; projeto Observability.Telemetry não existe | ❌ NÃO (V1) |
| **Clean Architecture** | Dependências apontam para dentro; Abstractions mais estável | ✅ Dependências corretas; Abstractions isolada. | ✅ SIM |
| **SOLID** | ISP, SRP, OCP, LSP, DIP declarados | ✅ Interfaces coesas; filtros SRP; extensões via composição | ✅ SIM |

---

## 5. RECOMENDAÇÕES PRIORITÁRIAS

1. **[P0]** Extrair OpenTelemetry para projeto separado `CorePulse.Observability.Telemetry` — devolver Core ao estado "BCL + DI abstractions only".
2. **[P0]** Substituir reflexão no `OutboxDispatcher` por dispatch tipado com source generator ou DI registry.
3. **[P0]** Implementar transactional outbox real com suporte a `IDbTransaction` / Unit of Work compartilhado.
4. **[P1]** Corrigir instrumentação duplicada (remover activities manuais de MessageBus, delegar a filtros).
5. **[P1]** Adicionar `UseSerializer<T>()` no `CorePulseConfig` para permitir troca de serializador.
6. **[P1]** Migrar `SystemTextJsonSerializer` para source-generated context.
7. **[P1]** Implementar Request/Reply ou marcar como `[Obsolete]` na interface.
8. **[P2]** Corrigir `docs/architecture.md` para refletir dependências reais.
9. **[P2]** Decidir se `MartenOutboxStorage` deve usar Marten DocumentSession ou permanecer raw Npgsql — e renomear adequadamente.
10. **[P2]** Adicionar testes de integração para Kafka e Azure Service Bus.

---

*Relatório gerado por Hermes Agent em 2026-07-21.*
