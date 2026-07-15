# Transports

CorePulse suporta múltiplos transportes através da SPI `ITransport`.

## InMemory

Para desenvolvimento e testes. Sem dependências externas.

```csharp
builder.Services.AddCorePulse(cfg => cfg.UseInMemoryTransport());
```

## RabbitMQ

Transporte pronto para produção com planejamento de topologia, canais de consumo e suporte a DLX/DLQ.

```csharp
builder.Services.AddCorePulse(cfg => cfg.UseRabbitMqTransport(host =>
{
    host.Host = "localhost";
    host.Port = 5672;
    host.Username = "guest";
    host.Password = "guest";
}));
```
