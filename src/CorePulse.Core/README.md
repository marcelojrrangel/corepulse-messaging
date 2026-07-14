# CorePulse.Core

Pipeline de middleware, dispatcher, filtros e DI extensions do CorePulse.

## Pipeline

O `Pipeline<TContext>` encadeia filtros `IFilter<TContext>` estilo decorator — cada filtro
recebe o contexto e o próximo filtro (`next`). Pode:

- Executar lógica pré-`next.Send`
- Short-circuit (não chamar `next`)
- Executar lógica pós-`next.Send` (trata retorno/exceptions)

Ordem default do pipeline de **publish**:
```
Telemetry → Outbox → Retry → ConcurrencyLimit → TransportPublish(leaf)
```

Ordem default do pipeline de **consume**:
```
Telemetry → Inbox → ConcurrencyLimit → Retry → Redelivery → CircuitBreaker → Consumer(leaf)
```

## Configuração

```csharp
services.AddCorePulse(cfg => cfg
    .UseInMemory()
    .ConfigurePipeline(p => p
        .UseRetry(r => r.Exponential(50, TimeSpan.FromSeconds(5)).MaxAttempts(5))
        .UseTelemetry()));
```