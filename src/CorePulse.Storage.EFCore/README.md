# CorePulse.Storage.EFCore

Entity Framework Core storage provider for CorePulse outbox/inbox.

## Supported Providers
- SQL Server (Microsoft.EntityFrameworkCore.SqlServer)
- PostgreSQL (Npgsql.EntityFrameworkCore.PostgreSQL)

## Usage

```csharp
builder.AddCorePulseEFCoreOutbox(options =>
{
    options.ConnectionString = "Server=localhost;Database=corepulse;...";
});
```

Requires an `DbContext` subclassing `CorePulseDbContext`.
