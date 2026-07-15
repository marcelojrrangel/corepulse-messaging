// ═══════════════════════════════════════════════════════════════════════════════
//  CorePulse HelloWorld — Sample aspiracional
// ═══════════════════════════════════════════════════════════════════════════════
//
//  STATUS ATUAL
//  ────────────
//  Este arquivo é um modelo do que a aplicação final será. O código abaixo está
//  comentado porque o Builder de DI (AddCorePulse, UseInMemoryTransport,
//  AddConsumer, AddEfCoreOutbox etc.) AINDA NÃO FOI IMPLEMENTADO.
//
//  O que fazer quando o Builder existir:
//  1. Descomentar todo o código abaixo
//  2. Criar a mensagem OrderCreated (herdando de Message, implementando IEvent)
//  3. Criar o consumer OrderCreatedConsumer (implementando IConsumer<T>)
//  4. Rodar `docker compose up` para subir RabbitMQ + Postgres + Jaeger
//  5. Compilar e testar com os comandos curl descritos no README.md
//
//  Enquanto o Builder não existe, este projeto compila normalmente e exibe
//  uma mensagem informativa. A validação do framework é feita pelos testes
//  unitários em tests/CorePulse.UnitTests/ (117 testes, todos verdes).
//
// ═══════════════════════════════════════════════════════════════════════════════

using CorePulse;

// ═══════════════════════════════════════════════════════════════════════════════
//  1. DEFINIÇÃO DA MENSAGEM
// ═══════════════════════════════════════════════════════════════════════════════
//
// Toda mensagem CorePulse deve herdar de CorePulse.Contracts.Message.
// Eventos de domínio (broadcast) implementam IEvent.
// Comandos (destinatário único) implementam ICommand.
//
//   public sealed record OrderCreated(
//       Guid OrderId,
//       string CustomerName,
//       decimal Total
//   ) : Message, IEvent;
//
// ═══════════════════════════════════════════════════════════════════════════════

// ═══════════════════════════════════════════════════════════════════════════════
//  2. CONSUMER
// ═══════════════════════════════════════════════════════════════════════════════
//
// O consumer implementa IConsumer<T> do namespace CorePulse.Consumers.
// O método Consume recebe um IConsumeContext<T> com a mensagem, headers,
// e métodos para Acknowledge/Negate/Fault.
//
//   public sealed class OrderCreatedConsumer
//       : IConsumer<OrderCreated>
//   {
//       private readonly ILogger<OrderCreatedConsumer> _logger;
//
//       public OrderCreatedConsumer(ILogger<OrderCreatedConsumer> logger)
//       {
//           _logger = logger;
//       }
//
//       public Task Consume(IConsumeContext<OrderCreated> ctx, CancellationToken ct)
//       {
//           _logger.LogInformation(
//               "Order {OrderId} from {CustomerName} for {Total:C} received",
//               ctx.Message.OrderId,
//               ctx.Message.CustomerName,
//               ctx.Message.Total);
//           return Task.CompletedTask;
//       }
//   }
//
// ═══════════════════════════════════════════════════════════════════════════════

// ═══════════════════════════════════════════════════════════════════════════════
//  3. STARTUP (WEB APPLICATION)
// ═══════════════════════════════════════════════════════════════════════════════
//
// Quando o Builder de DI estiver implementado, o código será:
//
//   var builder = WebApplication.CreateSlimBuilder(args);
//
//   builder.Services.AddCorePulse(cfg => cfg
//       .UseInMemoryTransport()
//       .AddConsumer<OrderCreatedConsumer, OrderCreated>("order-created")
//       .AddEfCoreOutbox(o => o.ConnectionString = "…")
//       .AddEfCoreInbox(o => o.ConnectionString = "…"));
//
//   builder.Services.AddCorePulseDashboard();
//   builder.Services.AddCorePulseTelemetry(o =>
//   {
//       o.OtlpEndpoint = "http://jaeger:4317";
//       o.PrometheusEndpoint = "/metrics";
//   });
//
//   var app = builder.Build();
//   app.MapCorePulseDashboard();
//
//   app.MapPost("/orders", async (OrderCreated cmd, IMessageBus bus) =>
//   {
//       await bus.Publish(cmd);
//       return Results.Accepted();
//   });
//
//   app.Run();
//
// ═══════════════════════════════════════════════════════════════════════════════

// ═══════════════════════════════════════════════════════════════════════════════
//  4. PLACEHOLDER (ENQUANTO O BUILDER NÃO EXISTE)
// ═══════════════════════════════════════════════════════════════════════════════

Console.WriteLine("╔══════════════════════════════════════════════════════╗");
Console.WriteLine("║        CorePulse HelloWorld — Sample Aspiracional   ║");
Console.WriteLine("╠══════════════════════════════════════════════════════╣");
Console.WriteLine("║  O Builder de DI (AddCorePulse) ainda não existe.   ║");
Console.WriteLine("║  Veja os comentários em Program.cs para detalhes.   ║");
Console.WriteLine("║                                                    ║");
Console.WriteLine("║  Para validar o framework HOJE, execute:            ║");
Console.WriteLine("║    dotnet test tests/CorePulse.UnitTests            ║");
Console.WriteLine("║                                                    ║");
Console.WriteLine("║  117 testes — todos verdes.                        ║");
Console.WriteLine("╚══════════════════════════════════════════════════════╝");
