# CorePulse

[![License: Apache 2.0](https://img.shields.io/badge/License-Apache_2.0-blue.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0%20%7C%208.0%20LTS-512BD4)](https://dotnet.microsoft.com/)
[![CI](https://github.com/marcelojrrangel/corepulse-messaging/actions/workflows/ci.yml/badge.svg)](https://github.com/marcelojrrangel/corepulse-messaging/actions/workflows/ci.yml)

---

## 🇧🇷 Português

> Framework .NET 10 de mensageria agnóstico a transporte, substituto open-source do MassTransit.

**Visão**: CorePulse é um framework de mensageria para .NET com **Transport Agnostic**, **Outbox Pattern**, **OpenTelemetry nativo** e **BDD-first** (Reqnroll + Testcontainers). Substitui o MassTransit com licença Apache 2.0, foco em DX e observabilidade desde a primeira linha.

**Por que CorePulse?**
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

---

## 🇺🇸 English

> Transport-agnostic .NET 10 messaging framework, open-source MassTransit alternative.

**Vision**: CorePulse is a .NET messaging framework with **Transport Agnostic architecture**, **Outbox/Inbox patterns**, **native OpenTelemetry**, and **BDD-first** development (Reqnroll + Testcontainers). It replaces MassTransit under Apache 2.0 license, focusing on developer experience and observability from line one.

**Why CorePulse?**
- **Transport Agnostic**: `IMessageBus` with `Publish<T>` / `Consume<T>` — switch between RabbitMQ, Kafka, Redis, Azure Service Bus without changing business code.
- **Outbox + Inbox**: guaranteed delivery even if broker or database fails (at-least-once + exactly-once-effect via inbox).
- **OpenTelemetry native**: semantic convention-compliant spans (`create`/`send`/`receive`/`process`/`settle`), metrics, and W3C traceparent/baggage propagation from line one.
- **.NET 10-first + AOT-friendly**: abstractions in `netstandard2.0` for maximum compatibility.
- **DX first**: CLI `dotnet-corepulse` (Spectre.Console) + embedded Blazor Server Dashboard.
- **BDD-first**: Reqnroll + Testcontainers as first-class citizens.

**Current status**: MVP in development — see [`docs/prd.md`](docs/prd.md) and [`docs/architecture.md`](docs/architecture.md).
Executable stories at [`docs/stories/`](docs/stories/).

---

## Roadmap

| Version | Scope |
|---------|-------|
| **v1.0 (MVP)** | Abstractions, RabbitMQ + InMemory, Pipeline/Retry/DLQ, Outbox (EF Core + Marten), Inbox, OTel, CLI, Dashboard, Samples + Docs |
| **v1.1** | Kafka + Azure Service Bus transports |
| **v1.2** | Sagas / State Machines |
| **v2.0** | Routing Slips, Process Managers, Job Consumers, CDC Outbox |

## Contributing

🇧🇷 Veja [CONTRIBUTING.md](CONTRIBUTING.md) para guia de contribuição.
🇺🇸 See [CONTRIBUTING.md](CONTRIBUTING.md) for contribution guidelines.

Report vulnerabilities at [SECURITY.md](SECURITY.md).
All contributors must follow the [Code of Conduct](CODE_OF_CONDUCT.md).

## License

[Apache 2.0](LICENSE) © 2026 CorePulse Contributors