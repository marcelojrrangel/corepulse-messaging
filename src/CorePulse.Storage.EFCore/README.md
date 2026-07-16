# CorePulse.Storage.EFCore

Entity Framework Core storage for CorePulse Outbox and Inbox.

## Usage

```csharp
builder.Services.AddCorePulse(cfg => cfg
    .AddEfCoreOutbox(o => o.ConnectionString = "...")
    .AddEfCoreInbox(o => o.ConnectionString = "..."));
```
