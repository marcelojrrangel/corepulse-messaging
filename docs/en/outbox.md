# Outbox

The Outbox pattern ensures exactly-once delivery by storing messages in the same database transaction as the business operation.

## Storage Providers

### EF Core (PostgreSQL / SQL Server)

```csharp
builder.Services.AddCorePulse(cfg => cfg
    .AddEfCoreOutbox(o =>
    {
        o.ConnectionString = builder.Configuration.GetConnectionString("Default")!;
    }));
```

Add the `CorePulseDbContext` to your application and run migrations:

```bash
dotnet ef migrations add AddOutbox
dotnet ef database update
```

### Marten (PostgreSQL)

```csharp
builder.Services.AddCorePulse(cfg => cfg
    .AddMartenOutbox(o =>
    {
        o.ConnectionString = builder.Configuration.GetConnectionString("Default")!;
    }));
```

## How it works

1. Your handler writes to the database and enqueues an OutboxMessage within the same transaction
2. `OutboxDispatcherService` polls pending messages using `SKIP LOCKED` (Postgres) or `READPAST` (SqlServer)
3. Messages are dispatched to the transport
4. On success, the message is marked as dispatched
5. After max retries, the message is marked as dead and moved to the dead letter queue
