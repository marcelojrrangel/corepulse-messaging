using CorePulse;
using CorePulse.Dashboard;
using CorePulse.Inbox;
using CorePulse.Outbox;
using CorePulse.Samples.OutboxInbox.Consumers;
using CorePulse.Samples.OutboxInbox.Messages;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddFilter("CorePulse", LogLevel.Information);

var postgresConn = builder.Configuration.GetConnectionString("Postgres")
    ?? "Host=localhost;Port=5432;Database=corepulse_outbox;Username=corepulse;Password=corepulse123";

builder.Services.AddCorePulse(cfg => cfg
    .UseRabbitMqTransport(rmq =>
    {
        rmq.Connections[0].Host = builder.Configuration.GetValue<string>("RabbitMQ:Host") ?? "localhost";
        rmq.PublisherConfirms = true;
        rmq.PrefetchCount = 32;
    })
    .AddEfCoreOutbox(opts =>
    {
        opts.ConnectionString = postgresConn;
        opts.PollInterval = TimeSpan.FromSeconds(2);
        opts.BatchSize = 50;
    })
    .AddEfCoreInbox(opts =>
    {
        opts.ConnectionString = postgresConn;
    })
    .AddConsumer<OrderCreatedConsumer, OrderCreated>("order-created"));

builder.Services.AddCorePulseDashboard();

var app = builder.Build();

// Auto-create database tables
using (var scope = app.Services.CreateScope())
{
    var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<CorePulse.Storage.EFCore.CorePulseDbContext>>();
    await using var db = await dbFactory.CreateDbContextAsync();
    await db.Database.EnsureCreatedAsync();
}

app.MapCorePulseDashboard();

app.MapPost("/orders", async (OrderCreated cmd, IMessageBus bus, CancellationToken ct) =>
{
    await bus.Publish(cmd, ct);
    return Results.Accepted($$"""{"orderId":"{{cmd.OrderId}}","status":"queued via outbox"}""");
});

app.MapGet("/health", () => Results.Ok(new { status = "healthy", time = DateTimeOffset.UtcNow }));

app.Run();