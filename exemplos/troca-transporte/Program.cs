// ============================================================================
// Exemplo: Trocando de Transporte com CorePulse
// ============================================================================
// 
// Este arquivo mostra como é simples alternar entre RabbitMQ, Kafka e
// Azure Service Bus no CorePulse. A ÚNICA linha que muda é a string
// `transport` (linha 49).
// 
// == RabbitMQ (transport = "rabbitmq") ==
//   Requer: docker run -p 5672:5672 -p 15672:15672 rabbitmq:3-management
//
// == Kafka (transport = "kafka") ==
//   Requer: docker run -p 9092:9092 apache/kafka:latest
//
// == Azure Service Bus (transport = "azuresb") ==
//   Requer: docker compose up mssql azure-sb (SQL Server + emulator)
//   Ou: connection string do Azure Service Bus na nuvem
//
// Para testar:
//   $env:TRANSPORT="azuresb"
//   dotnet run --project exemplos/troca-transporte
//   curl -X POST http://localhost:5000/pedidos -H "Content-Type: application/json" \
//     -d '{"pedidoId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","cliente":"Maria","total":199.90}'
// ============================================================================

using CorePulse;
using CorePulse.Consumers;
using CorePulse.Context;
using CorePulse.Contracts;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddConsole();
builder.Logging.AddFilter("CorePulse", LogLevel.Information);

// =======================================================================
 // PASSO 1: Configure o CorePulse com o transporte desejado
 // =======================================================================
 // A VARIAVEL `transport` abaixo é a UNICA coisa que voce precisa mudar
 // para trocar de RabbitMQ para Kafka (ou vice-versa).
 //
 // CorePulse cuida de todo o resto: topologia, consumo, serializacao,
 // headers, DLQ, health checks, etc.
 // =======================================================================

 // --- Opcao: variavel de ambiente (usado pelo docker-compose) ----------
 // docker compose up -d  → usa o valor da env TRANSPORT
 //
 // Valores: "rabbitmq", "kafka" ou "azuresb" (default: rabbitmq)
 // =======================================================================
  var transport = builder.Configuration["TRANSPORT"] ?? "rabbitmq";

 // --- Nao mexa daqui para baixo ---------------------------------------
 // O codigo abaixo funciona IDENTICAMENTE com RabbitMQ, Kafka ou
 // Azure Service Bus. A unica diferenca e a string `transport` acima.
 // =======================================================================

 builder.Services.AddCorePulse(cfg =>
 {
     var kafkaBootstrap = builder.Configuration["KAFKA_BOOTSTRAP_SERVERS"] ?? "localhost:9092";
     var rabbitHost = builder.Configuration["RABBITMQ_HOST"] ?? "localhost";
     var azureSbConnectionString = builder.Configuration["AZURE_SB_CONNECTION_STRING"]
         ?? "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";

     // --- Configuracao do transporte -----------------------------------
     // Esta e a UNICA linha que muda. O resto e IDENTICO.
     // ===================================================================
     if (transport == "rabbitmq")
         cfg.UseRabbitMqTransport(o => o.Connections[0].Host = rabbitHost);
     else if (transport == "kafka")
         cfg.UseKafkaTransport(o => o.BootstrapServers = kafkaBootstrap);
     else
         cfg.UseAzureServiceBusTransport(o => o.ConnectionString = azureSbConnectionString);

     // --- Consumer ------------------------------------------------------
     // Registra o consumer para processar PedidoCriado.
     // Funciona igual nos dois transportes.
     // ===================================================================
     cfg.AddConsumer<PedidoConsumer, PedidoCriado>("pedido-criado");
 });

 var app = builder.Build();

 // =======================================================================
 // PASSO 2: Endpoint HTTP que publica a mensagem
 // =======================================================================
 // Nao importa se o transporte e RabbitMQ ou Kafka — voce chama
 // sempre `IMessageBus.Publish()` e o CorePulse roteia corretamente.
 // =======================================================================

 app.MapPost("/pedidos", async (PedidoCriado cmd, IMessageBus bus) =>
 {
     await bus.Publish(cmd);
     return Results.Accepted();
 });

 app.Run();

// ============================================================================
// PASSO 3: Defina a mensagem e o consumer
// ============================================================================
// Estes tipos sao 100% independentes do transporte escolhido.
// A mesma mensagem e o mesmo consumer funcionam com RabbitMQ, Kafka
// ou InMemory sem alteracao.
// ============================================================================

/// <summary>
/// Mensagem de exemplo: representa um pedido criado.
/// Herda de <see cref="Message"/> e implementa <see cref="IEvent"/>.
/// </summary>
public sealed record PedidoCriado(
    Guid PedidoId,     // Identificador unico do pedido
    string Cliente,    // Nome do cliente
    decimal Total      // Valor total do pedido
) : Message, IEvent;

/// <summary>
/// Consumer que processa PedidoCriado.
/// O mesmo consumer funciona com RabbitMQ, Kafka ou InMemory.
/// </summary>
public sealed class PedidoConsumer : IConsumer<PedidoCriado>
{
    private readonly ILogger<PedidoConsumer> _logger;

    public PedidoConsumer(ILogger<PedidoConsumer> logger) => _logger = logger;

    public Task Consume(IConsumeContext<PedidoCriado> context, CancellationToken cancellationToken)
    {
        // Esta mensagem chegou via RabbitMQ, Kafka ou Azure Service Bus
        // — voce nao precisa saber qual. O CorePulse abstrai o transporte.
        Log.PedidoRecebido(_logger, context.Message.PedidoId, context.Message.Cliente, context.Message.Total);

        // IMPORTANTE: Acknowledge() informa ao CorePulse que a mensagem foi
        // processada com sucesso. Sem isso, o framework entende que houve
        // falha e faz Nack (retry ou DLQ).
        context.Acknowledge();

        return Task.CompletedTask;
    }
}

internal static partial class Log
{
    [LoggerMessage(LogLevel.Information, "Pedido {PedidoId} de {Cliente} no valor {Total} recebido com sucesso!")]
    internal static partial void PedidoRecebido(ILogger logger, Guid PedidoId, string Cliente, decimal Total);
}
