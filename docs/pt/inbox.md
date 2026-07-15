# Inbox

O padrão Inbox fornece processamento idempotente de mensagens através da deduplicação.

```csharp
builder.Services.AddCorePulse(cfg => cfg
    .AddEfCoreInbox(o =>
    {
        o.ConnectionString = builder.Configuration.GetConnectionString("Default")!;
    }));
```
