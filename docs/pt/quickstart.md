# Guia Rápido

Coloque uma aplicação CorePulse para rodar em menos de 10 minutos usando o transporte InMemory (sem dependências externas).

## 1. Crie um novo projeto

```bash
dotnet new console -n MyApp
cd MyApp
dotnet add package CorePulse.Core
dotnet add package CorePulse.Transports.InMemory
```

## 2. Defina uma mensagem

```csharp
using CorePulse.Contracts;

public sealed record PedidoCriado(
    Guid PedidoId,
    string NomeCliente
) : Message, IEvent;
```

## 3. Crie um consumidor

```csharp
using CorePulse.Consumers;
using CorePulse.Context;

public sealed class PedidoCriadoConsumer : IConsumer<PedidoCriado>
{
    public Task Consume(IConsumeContext<PedidoCriado> ctx, CancellationToken ct)
    {
        Console.WriteLine($"Pedido {ctx.Message.PedidoId} recebido de {ctx.Message.NomeCliente}");
        return Task.CompletedTask;
    }
}
```

## 4. Configure e execute

```csharp
using CorePulse;

var builder = WebApplication.CreateSlimBuilder(args);

builder.Services.AddCorePulse(cfg => cfg
    .UseInMemoryTransport()
    .AddConsumer<PedidoCriadoConsumer, PedidoCriado>("pedidos"));

var app = builder.Build();

app.MapPost("/pedidos", async (PedidoCriado cmd, IMessageBus bus) =>
{
    await bus.Publish(cmd);
    return Results.Accepted();
});

app.Run();
```

## 5. Teste

```bash
curl -X POST http://localhost:5000/pedidos \
  -H "Content-Type: application/json" \
  -d '{"pedidoId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","nomeCliente":"Alice"}'
```

## Próximos passos

- Adicione o [transporte RabbitMQ](transports.md) para produção
- Adicione [Outbox](outbox.md) para entrega exatamente-uma-vez
- Habilite [OpenTelemetry](telemetry.md) para tracing e métricas
