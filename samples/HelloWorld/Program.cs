using CorePulse;
using CorePulse.Dashboard;
using CorePulse.Diagnostics;
using CorePulse.Samples.HelloWorld.Consumers;
using CorePulse.Samples.HelloWorld.Messages;

var builder = WebApplication.CreateSlimBuilder(args);

builder.Services.AddCorePulse(cfg => cfg
    .UseInMemoryTransport()
    .AddConsumer<OrderCreatedConsumer, OrderCreated>("order-created")
    .AddEfCoreOutbox(o =>
    {
        o.ConnectionString = builder.Configuration.GetConnectionString("CorePulse")
            ?? "Host=localhost;Database=corepulse_hello;Username=corepulse;Password=corepulse";
    })
    .AddEfCoreInbox(o =>
    {
        o.ConnectionString = builder.Configuration.GetConnectionString("CorePulse")
            ?? "Host=localhost;Database=corepulse_hello;Username=corepulse;Password=corepulse";
    }));

builder.Services.AddCorePulseDashboard();
builder.Services.AddCorePulseTelemetry(o =>
{
    o.OtlpEndpoint = builder.Configuration["Otlp:Endpoint"] ?? "http://jaeger:4317";
    o.PrometheusEndpoint = "/metrics";
});

var app = builder.Build();
// app.MapCorePulseDashboard(); // TODO: implementar em E9-02

app.MapPost("/orders", async (OrderCreated cmd, IMessageBus bus) =>
{
    await bus.Publish(cmd);
    return Results.Accepted();
});

app.Run();
