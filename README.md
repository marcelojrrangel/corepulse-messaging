# CorePulse

> Framework .NET 10 de mensageria agnóstico a transporte, substituto open-source do MassTransit.

[![License: Apache 2.0](https://img.shields.io/badge/License-Apache_2.0-blue.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0%20%7C%208.0%20LTS-512BD4)](https://dotnet.microsoft.com/)
[![Status](https://img.shields.io/badge/status-MVP%20em%20desenvolvimento-orange)]()

## Visão

CorePulse é um framework de mensageria para .NET com **Transport Agnostic**, **Outbox Pattern**, **OpenTelemetry nativo** e **BDD-first** (Reqnroll + Testcontainers). Substitui o MassTransit com licença Apache 2.0, foco em DX e observabilidade desde a primeira linha.

## Por que CorePulse?

- **Transport Agnostic**: `IMessageBus` com `Publish<T>` / `Consume<T>` — troque RabbitMQ, Kafka, Redis, ASB sem quebrar código de negócio.
- **Outbox + Inbox**: garanta entrega mesmo se o DB ou broker falhar (at-least-once + exactly-once-effect via inbox).
- **OpenTelemetry semconv-native**: spans `create`/`send`/`receive`/`process`/`settle`, métricas e propagação W3C traceparent/baggage desde a linha 1.
- **.NET 10-first + AOT-friendly**: abstrações em `netstandard2.0` para adoção máxima.
- **DX primeiro**: CLI `dotnet-corepulse` (Spectre.Console) + Dashboard Blazor Server embarcado.
- **BDD-first**: testes Reqnroll + Testcontainers como cidadão oficial.

## Quickstart

Registre o CorePulse com o transporte InMemory e um consumer:

```csharp
builder.Services.AddCorePulse(cfg => cfg
    .UseInMemoryTransport()
    .AddConsumer<OrderCreatedConsumer, OrderCreated>("order-created"));

builder.Services.AddCorePulseDashboard();

var app = builder.Build();

app.MapCorePulseDashboard();
```

Publique mensagens via `IMessageBus`:

```csharp
app.MapPost("/orders", async (OrderCreated cmd, IMessageBus bus) =>
{
    await bus.Publish(cmd);
    return Results.Accepted();
});
```

Exemplo completo e executável em [`samples/HelloWorld`](samples/HelloWorld).

## Estado atual

MVP em desenvolvimento — ver [`docs/prd.md`](docs/prd.md) e [`docs/architecture.md`](docs/architecture.md).
Histórias executáveis em [`docs/stories/`](docs/stories/).
FAQ de operação do Outbox/Inbox em [`docs/faq-operacao-outbox-inbox.md`](docs/faq-operacao-outbox-inbox.md).

## Roadmap

| Versão | Escopo |
|--------|--------|
| **v1.0 (MVP)** | Abstrações, RabbitMQ + InMemory, Pipeline/Retry/DLQ, Outbox (EF Core + Marten), Inbox, OTel, CLI, Dashboard, Samples + Docs |
| **v1.1** | Kafka + Azure Service Bus transports |
| **v1.2** | Sagas / State Machines |
| **v2.0** | Routing Slips, Process Managers, Job Consumers, CDC Outbox |

## Licença

[Apache 2.0](LICENSE) © 2026 CorePulse Contributors