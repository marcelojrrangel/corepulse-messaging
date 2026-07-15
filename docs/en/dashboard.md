# Dashboard

CorePulse includes a Blazor RCL (Razor Class Library) dashboard for real-time monitoring.

## Setup

```csharp
builder.Services.AddCorePulseDashboard();
app.MapCorePulseDashboard();
```

## Pages

| Page | Description |
|------|-------------|
| Home | Overview of transport, storage, and uptime |
| Timeline | Real-time message flow visualization |
| Outbox Backlog | Pending and dead outbox messages |
| DLQ | Dead letter queue browser |
| Metrics | Charts for produced, consumed, retry counts |

The dashboard supports dark and light themes.
