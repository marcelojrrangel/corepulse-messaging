# Outbox

O padrão Outbox garante entrega exatamente-uma-vez armazenando mensagens na mesma transação do banco de dados que a operação de negócio.

## Provedores de Armazenamento

### EF Core (PostgreSQL / SQL Server)

```csharp
builder.Services.AddCorePulse(cfg => cfg
    .AddEfCoreOutbox(o =>
    {
        o.ConnectionString = builder.Configuration.GetConnectionString("Default")!;
    }));
```

### Marten (PostgreSQL)

```csharp
builder.Services.AddCorePulse(cfg => cfg
    .AddMartenOutbox(o =>
    {
        o.ConnectionString = builder.Configuration.GetConnectionString("Default")!;
    }));
```
