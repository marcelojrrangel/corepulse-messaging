# Exemplo: Trocando de Transporte com CorePulse

Este exemplo demonstra como o CorePulse abstrai o transporte de mensagens,
permitindo alternar entre **RabbitMQ** e **Kafka** alterando **UMA LINHA** de código.

## O Conceito

Em frameworks tradicionais, trocar de mensageria exige reescrever:

- Configuração de topologia (filas vs tópicos)
- Código de publicação (channel.BasicPublish vs producer.ProduceAsync)
- Código de consumo (BasicConsume vs Subscribe)
- Tratamento de ACK/NACK/DLQ
- Headers e correlação

**Com CorePulse, você só muda a extensão do builder:**

```csharp
// RabbitMQ
cfg.UseRabbitMqTransport();

// → vira isto ←

// Kafka
cfg.UseKafkaTransport();
```

## Como Testar

### Usando Docker Compose (recomendado)

O projeto inclui `docker-compose.yml` com RabbitMQ, Kafka e o app.

```bash
# Sobe tudo (app + rabbitmq + kafka)
docker compose -f exemplos/troca-transporte/docker-compose.yml up -d

# Testar (funciona com qualquer transporte)
curl -X POST http://localhost:8080/pedidos \
  -H "Content-Type: application/json" \
  -d '{"pedidoId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","cliente":"Maria","total":199.90}'

# Ver logs
docker compose -f exemplos/troca-transporte/docker-compose.yml logs app

# Para trocar o transporte, edite docker-compose.yml ou use env:
# environment:
#   TRANSPORT: rabbitmq   # ou kafka
```

Saída esperada:
```
info: Pedido 3fa85f64-5717-4562-b3fc-2c963f66afa6 de Maria no valor R$ 199,90 recebido com sucesso!
```

### Testando Localmente (sem Docker)

```bash
# Requer: Docker para o broker + dotnet run para o app

# Terminal 1 - Broker
docker run -d --name kafka -p 9092:9092 apache/kafka

# Terminal 2 - App
TRANSPORT=kafka dotnet run --project exemplos/troca-transporte

# Terminal 3 - Teste
curl -X POST http://localhost:5000/pedidos \
  -H "Content-Type: application/json" \
  -d '{"pedidoId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","cliente":"Maria","total":199.90}'
```

### Trocando o Transporte

| Método | RabbitMQ | Kafka | Azure Service Bus |
|--------|----------|-------|-------------------|
| `docker-compose.yml` | `TRANSPORT: rabbitmq` | `TRANSPORT: kafka` | `TRANSPORT: azuresb` |
| Variável de ambiente | `TRANSPORT=rabbitmq` | `TRANSPORT=kafka` | `TRANSPORT=azuresb` |
| Código (Program.cs) | `"rabbitmq"` | `"kafka"` | `"azuresb"` |

### Testando com Azure Service Bus

O Azure Service Bus Emulator da Microsoft requer SQL Server. O `docker-compose.yml` inclui ambos.

```bash
# 1. Edite exemplos/troca-transporte/docker-compose.yml:
#    TRANSPORT: azuresb

# 2. Suba SQL Server + emulator + app
docker compose -f exemplos/troca-transporte/docker-compose.yml up -d

# 3. Teste (após ~2min de inicialização)
curl -X POST http://localhost:8080/pedidos -H "Content-Type: application/json" \
  -d '{"pedidoId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","cliente":"Maria","total":199.90}'
```

**Nota:** O emulator ASB depende de SQL Server e pode levar vários minutos para iniciar.
Para testes rápidos, use RabbitMQ ou Kafka.

**Alternativa direta na nuvem:**

```bash
$env:TRANSPORT="azuresb"
$env:AZURE_SB_CONNECTION_STRING="Endpoint=sb://seunamespace.servicebus.windows.net;..."
dotnet run --project exemplos/troca-transporte
```

## Estrutura do Projeto

```
troca-transporte/
├── Program.cs         # Toda a aplicacao (~70 linhas)
├── troca-transporte.csproj  # Dependencias
└── README.md          # Esta documentacao
```

## O que o CorePulse Faz por Voce

| Aspecto | RabbitMQ | Kafka | Azure SB | CorePulse |
|---------|----------|-------|----------|-----------|
| Topologia | Declara fila, exchange, binding | Cria tópico | Cria topic + subscription | Automático via `ITopologyPlanner` |
| Publicação | `channel.BasicPublish` | `producer.ProduceAsync` | `sender.SendMessageAsync` | `IMessageBus.Publish()` |
| Consumo | `BasicConsume` | `consumer.Subscribe` | `processor.StartProcessing` | `IConsumer<T>.Consume()` |
| ACK | `basicAck` | `consumer.Commit()` | `CompleteMessageAsync` | `channel.AcknowledgeAsync()` |
| DLQ | DLX + dead letter | Tópico `-dead` | Built-in (`$DeadLetterQueue`) | Automático via configuração |
| Headers | `IBasicProperties` | `Message.Headers` | `ApplicationProperties` | `IPublishContext.SetHeader()` |
| Serialização | JSON | JSON | JSON | `ISerializer` (JSON default) |
| Health checks | Conexão | AdminClient | Cliente + admin | `/health/ready` e `/health/live` |
| Registro DI | Manual | Manual | Manual | `AddCorePulse()` |

## Dependências

O `.csproj` referencia apenas os projetos necessários:

```xml
<ItemGroup>
    <ProjectReference Include="..\..\src\CorePulse.Core\CorePulse.Core.csproj" />
    <ProjectReference Include="..\..\src\CorePulse.Transports.RabbitMQ\..." />
    <ProjectReference Include="..\..\src\CorePulse.Transports.Kafka\..." />
    <ProjectReference Include="..\..\src\CorePulse.Transports.AzureServiceBus\..." />
</ItemGroup>
```

Para remover um transporte, basta deletar a linha do `.csproj` e a chamada
`Use*Transport()` no `Program.cs`.

## Para Produção

Em produção, a escolha do transporte pode vir de configuração:

```csharp
var transport = builder.Configuration["Messaging:Transport"]; // "rabbitmq", "kafka" ou "azuresb"

builder.Services.AddCorePulse(cfg =>
{
    if (transport == "kafka")
        cfg.UseKafkaTransport();
    else if (transport == "azuresb")
        cfg.UseAzureServiceBusTransport();
    else
        cfg.UseRabbitMqTransport();
});
```

Sem precisar recompilar. A mesma aplicação funciona em ambientes diferentes
apenas mudando um `appsettings.json`.
