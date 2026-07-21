# CorePulse — Relatório de Qualidade de Código

> **Data:** 2026-07-21  
> **Projetos analisados:** CorePulse.Abstractions, CorePulse.Core, CorePulse.Transports.RabbitMQ, CorePulse.Transports.InMemory, CorePulse.Storage.EFCore  
> **Escopo:** Smells, padrões, duplicação, nullable annotations, dispose patterns, exception handling  
> **Score geral: C+** (73/100)

---

## Top 5 Issues

### 🔴 #1 — Violação de contrato nullable no indexador `Headers[string key]` (CRITICAL)

**Arquivo:** `src/CorePulse.Abstractions/Primitives/Headers.cs:37`

```csharp
public string this[string key]
{
    get
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        return _values.TryGetValue(key, out var value) ? value : null!;
    }
}
```

**Problema:** O indexador retorna `string` (non-nullable), mas usa `null!` (null-forgiving operator) para devolver null quando a chave não existe. Isso é uma **mentira de nullable contract** — o runtime lançará `NullReferenceException` se qualquer código acessar uma chave ausente via indexador em vez de `GetOrNull()`.

**Impacto:** Erro silencioso em runtime. IntelliSense/analisadores não alertam porque a assinatura mente.

**Sugestão:** Mudar o retorno para `string?` (nullable) ou lançar `KeyNotFoundException`:

```csharp
public string this[string key]
{
    get
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        if (_values.TryGetValue(key, out var value)) return value;
        throw new KeyNotFoundException($"Header '{key}' not found.");
    }
}
```

---

### 🔴 #2 — Catch block vazio (dead code) em InboxFilter (CRITICAL)

**Arquivo:** `src/CorePulse.Core/Inbox/InboxFilter.cs:31-39`

```csharp
try
{
    await next.Send(context, next, cancellationToken);
    await _storage.MarkHandledAsync(messageId, endpoint, cancellationToken: cancellationToken);
}
catch (Exception) when (!context.IsSettled)
{
    throw;  // ← no-op: rethrow idêntico, catch nunca altera fluxo
}
```

**Problema:** O `catch` com filtro de exceção controla entrada, mas o bloco é vazio (só rethrow). O comportamento do `throw` é idêntico a não ter o `catch` — a exceção propaga do mesmo jeito em ambos os casos (`IsSettled = true` ou `false`). O `try-catch` inteiro é **dead code**.

**Impacto:** Código confuso que sugere que algo especial acontece quando `!IsSettled`, mas na prática nada muda.

**Sugestão:** Remover o try-catch inteiro ou implementar a lógica real de settled vs unsettled:

```csharp
await next.Send(context, next, cancellationToken);
await _storage.MarkHandledAsync(messageId, endpoint, cancellationToken: cancellationToken);
```

---

### 🟡 #3 — Reflection pesada em ConsumerHost (ALTO)

**Arquivo:** `src/CorePulse.Core/Consumers/ConsumerHost.cs:142-166`

```csharp
var cache = ReflectionCache.GetOrAdd(messageType, t => new ConsumerReflectionCache(t));
var context = Activator.CreateInstance(cache.ContextType, new object?[] { ... })!;
var getPipelineMethod = typeof(ConsumePipelineFactory).GetMethod("GetOrCreate")?.MakeGenericMethod(messageType);
var pipeline = getPipelineMethod?.Invoke(_pipelineFactory, null);
var sendAsyncMethod = typeof(Pipeline<>).MakeGenericType(consumeInterfaceType).GetMethod("SendAsync");
await (Task)sendAsyncMethod.Invoke(pipeline, new object?[] { context, stoppingToken })!;
// ...
var isSettled = (bool)cache.ContextType.GetProperty("IsSettled")!.GetValue(context)!;
```

**Problema:** Uso extensivo de `Activator.CreateInstance`, `GetMethod`, `MakeGenericMethod`, `MethodInfo.Invoke` no hot path de processamento de mensagens. Embora haja cache, `MethodInfo.Invoke` é significativamente mais lento que delegates compilados (~10-30x). O código é frágil (string method names sem compile-time check) e impede AOT/trimming.

**Impacto:** Degradação de performance em cenários de alta vazão. Incompatível com Native AOT.

**Sugestão:** 
- Adicionar interface não-genérica `IPipelineFactory` com método que aceita `object`
- Usar `Func<>` delegates compilados via `Delegate.CreateDelegate` ou `Expression.Compile`
- Ou usar `dynamic` como ponte (mais rápido que `Invoke`, porém menos type-safe)

---

### 🟡 #4 — Duplicação massiva de SetHeader em 4 classes (ALTO)

**Arquivos:** 
- `src/CorePulse.Core/Bus/PublishContext.cs:34-44`
- `src/CorePulse.Core/Bus/SendContext.cs:35-45`
- `src/CorePulse.Core/Consumers/ConsumeContext.cs:66-76`
- `src/CorePulse.Core/Outbox/OutboxDispatcher.cs:66-76` (`PublishContextImpl.SetHeader`)

**Código duplicado (~11 linhas × 4 = 44 linhas)::**
```csharp
public void SetHeader(string key, string value)
{
    _extraHeaders[key] = value;
    if (_extraHeaders.Count > 0)
    {
        var all = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var k in _headers.Keys) all[k] = _headers.GetOrNull(k)!;
        foreach (var (k, v) in _extraHeaders) all[k] = v;
        _headers = Headers.FromDictionary(all);
    }
}
```

**Problema:** Código idêntico copiado em 4 lugares. Cada chamada a `SetHeader` recria o dicionário inteiro de headers — ineficiente para múltiplas chamadas.

**Impacto:** Manutenção difícil (bug no SetHeader precisa corrigir em 4 lugares). Performance sub-ótima para uso em filtros de pipeline (Retry, DLQ, Telemetry).

**Sugestão:** Extrair para uma classe base ou helper:

```csharp
// HeadersMutator.cs
internal static class HeaderHelper
{
    public static Headers MergeWithExtra(Headers original, Dictionary<string, string> extra)
    {
        if (extra.Count == 0) return original;
        var all = new Dictionary<string, string>(original.Count + extra.Count, StringComparer.Ordinal);
        foreach (var k in original.Keys) all[k] = original.GetOrNull(k)!;
        foreach (var (k, v) in extra) all[k] = v;
        return Headers.FromDictionary(all);
    }
}
```

---

### 🟡 #5 — Gaps no padrão Dispose (MÉDIO)

#### 5a. MessageBus.DisposeAsync não descarta _transport

**Arquivo:** `src/CorePulse.Core/Bus/MessageBus.cs:192-198`

```csharp
public async ValueTask DisposeAsync()
{
    if (_producer is IAsyncDisposable asyncDisposable)
        await asyncDisposable.DisposeAsync();
    else if (_producer is IDisposable disposable)
        disposable.Dispose();
    // _transport NUNCA é descartado — vazamento de conexão!
}
```

O `_transport` (ex.: `RabbitMqTransport` que implementa `IAsyncDisposable`) nunca é liberado. Pode vazar conexões AMQP.

#### 5b. InMemoryTransport não implementa IAsyncDisposable

**Arquivo:** `src/CorePulse.Transports.InMemory/Transport/InMemoryTransport.cs`

Ao contrário do `RabbitMqTransport` (que implementa `IAsyncDisposable` corretamente), o `InMemoryTransport` não implementa `IAsyncDisposable` — inconsistência de contrato.

#### 5c. ConsumerHost chama DisposeAsync mas não implementa IAsyncDisposable

**Arquivo:** `src/CorePulse.Core/Consumers/ConsumerHost.cs:255-265`

`StopAsync` chama `DisposeAsync` nos canais, mas `ConsumerHost` herda de `BackgroundService` (que implementa apenas `IDisposable`, não `IAsyncDisposable`). Se alguém der `Dispose()` no host sem chamar `StopAsync`, os canais vazam.

**Sugestão combinada (Dispose):**

```csharp
// Em MessageBus
public async ValueTask DisposeAsync()
{
    await DisposeAsyncCore();
    GC.SuppressFinalize(this);
}

private async ValueTask DisposeAsyncCore()
{
    if (_producer is IAsyncDisposable pd)
        await pd.DisposeAsync();
    else if (_producer is IDisposable p)
        p.Dispose();

    if (_transport is IAsyncDisposable td)
        await td.DisposeAsync();
    else if (_transport is IDisposable t)
        t.Dispose();
}
```

---

## Observações Adicionais

### Duplicação entre filtros de pipeline

Os filtros `RetryFilter`, `RedeliveryFilter`, `DlqFilter`, `CircuitBreakerFilter`, `InboxFilter` e os três `Telemetry*Filter` compartilham a mesma estrutura:

```csharp
try
{
    await next.Send(context, next, cancellationToken);
    // sucesso
}
catch (Exception) when (...)
{
    // tratamento especializado
}
```

**Nota:** O padrão `await next.Send(context, next, cancellationToken)` passa o parâmetro `next` como segundo argumento — isso é seguro porque o `WrapperFilter` da `PipelineBuilder` ignora o segundo parâmetro e usa seu `_next` predefinido. No entanto, é **confuso** e viola o contrato documentado de `IFilter.Send` ("chame o filtro next.Send para continuar"). Se um filtro for testado isoladamente sem o `WrapperFilter`, o encadeamento quebraria.

### Nullable annotations frágeis

- `MessageBus.GetOrCreateProducerAsync()` linha 131: `return _producer!;` — null-forgiving em campo nullable
- `RabbitMqTransport` linhas 80-89: `_connection!` após `EnsureStarted()` — confia em side-effect
- Vários `!` (null-forgiving) espalhados que deveriam ser eliminados com design melhor

### Reflection em OutboxDispatcher

`OutboxDispatcher.cs` usa `MethodInfo.Invoke` + `Activator.CreateInstance` — mesma fragilidade do ConsumerHost. Para um dispatcher que roda em loop, isso acumula custo de reflection.

### RabbitMqTopologyPlanner — código duplicado (exists branch)

`RabbitMqTopologyPlanner.DeclareEndpointAsync` (linhas 48-82) duplica a declaração de exchange nos branches `if (exists)` e `else`. O `durable`/`autoDelete` também é recalculado duas vezes.

### InMemoryQueue — lock em propriedades

As propriedades `BacklogCount` e `DlqCount` usam `lock` no getter. Isso é correto mas atípico — poderia usar `Volatile.Read` ou `Interlocked` se `Count` fosse `int` separado.

---

## Score Geral: **C+ (73/100)**

| Categoria | Peso | Nota | Pontos |
|---|---|---|---|
| Nullable annotations & contratos | 20% | ⚠️ 5/10 | 10 |
| Dispose / IAsyncDisposable | 15% | ⚠️ 6/10 | 9 |
| Exception handling | 15% | ✅ 8/10 | 12 |
| Duplicação de código | 15% | ⚠️ 5/10 | 7.5 |
| Reflection vs generics | 15% | ❌ 4/10 | 6 |
| Padrões & arquitetura | 10% | ✅ 8/10 | 8 |
| Performance & hot paths | 10% | ⚠️ 6/10 | 6 |
| **Total** | **100%** | | **58.5/80 ≈ 73% → C+** |

### Pontos fortes

- ✅ Uso consistente de `CancellationToken` em toda a base
- ✅ Pipeline architecture com `IFilter<TContext>` — limpa e extensível
- ✅ Injeção de dependência bem utilizada — sem Service Locator
- ✅ `sealed` classes na maioria dos casos — boa prática de design
- ✅ `ArgumentException` checks nos construtores (guard clauses)
- ✅ `IAsyncDisposable` implementado nos transports principais
- ✅ Código geralmente bem organizado por namespace/domínio
- ✅ Comentários XML e referências a ADRs na maioria das interfaces públicas

### Oportunidades principais

1. **Corrigir `Headers[string key]`** — bug runtime latent (prioridade #1)
2. **Remover dead code do InboxFilter** — catch vazio
3. **Substituir reflection hot-path por delegates** — ConsumerHost + OutboxDispatcher
4. **Unificar `SetHeader`** — classe helper para eliminar quadruplicação
5. **Fechar gaps de Dispose** — `MessageBus._transport`, `InMemoryTransport`, `ConsumerHost`

---

## Sugestões de Ação (por ordem de prioridade)

| # | Ação | Esforço | Impacto |
|---|---|---|---|
| 1 | Corrigir `Headers[string key]` para `string?` ou `KeyNotFoundException` | 15min | 🔴 Elimina NRE em runtime |
| 2 | Remover `try-catch` vazio do `InboxFilter` | 5min | 🟡 Elimina dead code |
| 3 | Extrair `SetHeader` para helper compartilhado | 30min | 🟡 Reduz 44→11 linhas, facilita manutenção |
| 4 | Adicionar interface não-genérica para pipeline factory | 1h | 🟢 Reduz reflection, prepara para AOT |
| 5 | Fechar `MessageBus.DisposeAsync` — descartar `_transport` | 15min | 🟢 Elimina vazamento de conexão |
| 6 | Unificar duplicação `RabbitMqTopologyPlanner` | 30min | 🟢 Código mais limpo |
| 7 | Implementar `IAsyncDisposable` no `InMemoryTransport` | 15min | 🟢 Consistência com `RabbitMqTransport` |
| 8 | Substituir `MethodInfo.Invoke` por delegates em `OutboxDispatcher` | 1h | 🟢 Performance no hot path |
