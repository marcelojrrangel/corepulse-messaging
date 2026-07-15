// Aspirational sample — demonstrates the intended API once the DI builder
// (AddCorePulse, UseInMemoryTransport, AddConsumer, AddEfCoreOutbox, etc.)
// is implemented in CorePulse.Core/Builder/.
//
// Until then, run tests under tests/ to validate the framework.

using CorePulse;

// ── Messages ──────────────────────────────────────────────
// public sealed record OrderCreated(
//     Guid OrderId, string CustomerName, decimal Total
// ) : Message, IEvent;

// ── Consumer ──────────────────────────────────────────────
// public sealed class OrderCreatedConsumer
//     : IConsumer<OrderCreated>
// {
//     public Task Consume(IConsumeContext<OrderCreated> ctx, CancellationToken ct)
//     {
//         Console.WriteLine($"Order {ctx.Message.OrderId} received");
//         return Task.CompletedTask;
//     }
// }

// ── Startup (when DI builder is available) ────────────────
// var builder = WebApplication.CreateSlimBuilder(args);
// builder.Services.AddCorePulse(cfg => cfg
//     .UseInMemoryTransport()
//     .AddConsumer<OrderCreatedConsumer, OrderCreated>("order-created")
//     .AddEfCoreOutbox(o => o.ConnectionString = "…")
//     .AddEfCoreInbox(o => o.ConnectionString = "…"));
// builder.Services.AddCorePulseDashboard();
//
// var app = builder.Build();
// app.MapPost("/orders", async (OrderCreated cmd, IMessageBus bus) =>
// {
//     await bus.Publish(cmd);
//     return Results.Accepted();
// });
// app.Run();

Console.WriteLine("CorePulse HelloWorld — build pending DI builder.");
Console.WriteLine("See tests/CorePulse.UnitTests for framework validation.");
