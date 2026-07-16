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

### 1. Com RabbitMQ

```bash
# Terminal 1 - Inicie o RabbitMQ
docker run -d --name rabbit -p 5672:5672 -p 15672:15672 rabbitmq:3-management

# Terminal 2 - Execute o exemplo
# Edite Program.cs: deixe `var transport = "rabbitmq";`
dotnet run
```

```bash
# Terminal 3 - Envie um pedido
curl -X POST http://localhost:5000/pedidos \
  -H "Content-Type: application/json" \
  -d '{"pedidoId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","cliente":"Maria","total":199.90}'
```

Saída esperada no console:
```
info: Pedido 3fa85f64-5717-4562-b3fc-2c963f66afa6 de Maria no valor R$ 199,90 recebido com sucesso!
```

### 2. Com Kafka

```bash
# Terminal 1 - Inicie o Kafka
docker run -d --name kafka -p 9092:9092 apache/kafka

# Terminal 2 - Execute o exemplo
# Edite Program.cs: deixe `var transport = "kafka";`
dotnet run
```

O mesmo comando curl produz o mesmo resultado. Zero alterações no código além da string.

## Estrutura do Projeto

```
troca-transporte/
├── Program.cs         # Toda a aplicacao (~70 linhas)
├── troca-transporte.csproj  # Dependencias
└── README.md          # Esta documentacao
```

## O que o CorePulse Faz por Voce

| Aspecto | RabbitMQ | Kafka | CorePulse |
|---------|----------|-------|-----------|
| Topologia | Declara fila, exchange, binding | Cria tópico | Automático via `ITopologyPlanner` |
| Publicação | `channel.BasicPublish` | `producer.ProduceAsync` | `IMessageBus.Publish()` |
| Consumo | `BasicConsume` | `consumer.Subscribe` | `IConsumer<T>.Consume()` |
| ACK | `basicAck` | `consumer.Commit()` | `channel.AcknowledgeAsync()` |
| DLQ | DLX + dead letter queue | Tópico `-dead` | Automático via configuração |
| Headers | `IBasicProperties.Headers` | `Message.Headers` | `IPublishContext.SetHeader()` |
| Serialização | JSON manual | JSON manual | `ISerializer` (JSON default) |
| Health checks | Conexão e canal | AdminClient + producer | `/health/ready` e `/health/live` |
| DI | Registro manual | Registro manual | `AddCorePulse()` |

## Dependências

O `.csproj` referencia apenas os projetos necessários:

```xml
<ItemGroup>
    <ProjectReference Include="..\..\src\CorePulse.Core\CorePulse.Core.csproj" />
    <ProjectReference Include="..\..\src\CorePulse.Transports.RabbitMQ\..." />
    <ProjectReference Include="..\..\src\CorePulse.Transports.Kafka\..." />
</ItemGroup>
```

Para remover um transporte, basta deletar a linha do `.csproj` e a chamada
`Use*Transport()` no `Program.cs`.

## Para Produção

Em produção, a escolha do transporte pode vir de configuração:

```csharp
var transport = builder.Configuration["Messaging:Transport"]; // "rabbitmq" ou "kafka"

builder.Services.AddCorePulse(cfg =>
{
    if (transport == "kafka")
        cfg.UseKafkaTransport();
    else
        cfg.UseRabbitMqTransport();
});
```

Sem precisar recompilar. A mesma aplicação funciona em ambientes diferentes
apenas mudando um `appsettings.json`.
