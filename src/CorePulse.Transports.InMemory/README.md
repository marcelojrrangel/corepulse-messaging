# CorePulse.Transports.InMemory

Implementação de transporte InMemory para CorePulse — ideal para:

- **Dev local**: sem RabbitMQ/Kafka/Redis necessários
- **Testes determinísticos**: clock virtual injetável (`ITestClock`) substitui `Task.Delay`
- **Fault injection**: `WithFault<T>()` injeta falhas transitórias ou poison
- **DLQ virtual**: fila virtual `{endpoint}_error` para mensagens mortas

## Uso

```csharp
services.AddCorePulse(cfg => cfg
    .UseInMemory(opt =>
    {
        opt.Latency = TimeSpan.Zero;
        opt.PrefetchCount = 4;
        opt.MaxConcurrentConsumers = 2;
    }));
```

## TestHarness (para BDD/Reqnroll)

```csharp
var harness = new TestHarness();
harness.WithFault<TransientThrower, OrderCreated>(times: 2);
harness.WithFault<PoisonThrower, OrderCreated>(times: 99);

await harness.Bus.Publish(new OrderCreated("42"));
await harness.Advance(TimeSpan.FromSeconds(10));

harness.Assert.Consumed<OrderCreated>(within: 1.Seconds());
harness.Assert.Retry(times: 2);
harness.Assert.InDlq<OrderCreated>();
```

Sem `Task.Delay` real — scheduler virtual avança o tempo instantaneamente para testes.