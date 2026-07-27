# CorePulse.Storage.Marten

Marten (PostgreSQL + DocumentDB) storage provider for CorePulse outbox/inbox.

## Features
- PostgreSQL-backed outbox storage
- DocumentDB-style message persistence
- Event store integration

## Usage

```csharp
builder.AddCorePulseMartenOutbox(options =>
{
    options.ConnectionString = "Host=localhost;Database=corepulse";
});
```
