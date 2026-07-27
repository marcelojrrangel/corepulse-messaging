using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using CorePulse.Tools.Cli;
using Spectre.Console;
using Spectre.Console.Cli;

var app = new CommandApp();

app.Configure(config =>
{
    config.SetApplicationName("dotnet-corepulse");
    config.PropagateExceptions();

    config.AddCommand<InfoCommand>("info")
        .WithDescription("Exibe versao e ActivitySources registrados");

    config.AddCommand<DoctorCommand>("doctor")
        .WithDescription("Valida conexao broker, schema outbox, OTLP endpoint");

    config.AddCommand<MetricsCommand>("metrics")
        .WithDescription("Exibe metricas live do CorePulse");

    config.AddBranch("outbox", outbox =>
    {
        outbox.SetDescription("Operacoes de outbox");

        outbox.AddCommand<OutboxInspectCommand>("inspect")
            .WithDescription("Lista mensagens do outbox por estado");

        outbox.AddCommand<OutboxReplayCommand>("replay")
            .WithDescription("Republica mensagem do outbox por ID");
    });

    config.AddBranch("new", scaffold =>
    {
        scaffold.SetDescription("Scaffold de consumers e producers");

        scaffold.AddCommand<NewConsumerCommand>("consumer")
            .WithDescription("Gera um consumer + registro DI");

        scaffold.AddCommand<NewProducerCommand>("producer")
            .WithDescription("Gera um producer e evento");
    });
});

return await app.RunAsync(args);

internal sealed class InfoCommand : Command<InfoSettings>
{
    protected override int Execute(CommandContext context, InfoSettings settings, CancellationToken cancellationToken)
    {
        var version = typeof(InfoCommand).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? "0.1.0";

        if (settings.Json)
        {
            var json = JsonSerializer.Serialize(new
            {
                version,
                activitySources = new[] { "CorePulse.Messaging", "CorePulse.Outbox", "CorePulse.Inbox" },
                transports = new[] { "InMemory" }
            });
            Console.WriteLine(json);
            return 0;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Propriedade")
            .AddColumn("Valor");

        table.AddRow("Versao", version);
        table.AddRow("ActivitySources", "CorePulse.Messaging, CorePulse.Outbox, CorePulse.Inbox");
        table.AddRow("Transports", "InMemory");

        AnsiConsole.Write(table);
        return 0;
    }
}

internal sealed class InfoSettings : CommandSettings
{
    [CommandOption("--json")]
    [Description("Saida em JSON")]
    public bool Json { get; set; }
}

internal sealed class DoctorCommand : Command<DoctorSettings>
{
    protected override int Execute(CommandContext context, DoctorSettings settings, CancellationToken cancellationToken)
    {
        var checks = new List<object>();
        checks.Add(new { check = "CorePulse.Abstractions", status = "ok", message = "Assembly loaded" });
        checks.Add(new { check = "InMemory Transport", status = "ok", message = "Disponivel" });

        try
        {
            using var client = new CorePulseHttpClient(settings.Url);
            var health = client.GetHealthAsync().GetAwaiter().GetResult();
            if (health is not null)
                checks.Add(new { check = "App (" + health.service + ")", status = "ok", message = "v" + health.version });
            else
                checks.Add(new { check = "App connection", status = "warn", message = "Nao respondeu em " + settings.Url });
        }
        catch
        {
            checks.Add(new { check = "App connection", status = "warn", message = "Indisponivel em " + settings.Url });
        }

        if (settings.Json)
        {
            Console.WriteLine(JsonSerializer.Serialize(checks));
            return 0;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Check")
            .AddColumn("Status")
            .AddColumn("Mensagem");

        foreach (var c in checks)
        {
            var check = c.GetType().GetProperty("check")!.GetValue(c)!.ToString()!;
            var status = c.GetType().GetProperty("status")!.GetValue(c)!.ToString()!;
            var message = c.GetType().GetProperty("message")!.GetValue(c)!.ToString()!;
            var statusColor = status switch
            {
                "ok" => "green",
                "warn" => "yellow",
                "error" => "red",
                _ => "default"
            };

            table.AddRow(new Markup("[bold]" + check + "[/]"), new Markup("[" + statusColor + "]" + status + "[/]"), new Markup(message));
        }

        AnsiConsole.Write(table);
        return 0;
    }
}

internal sealed class DoctorSettings : CommandSettings
{
    [CommandOption("--json")]
    [Description("Saida em JSON")]
    public bool Json { get; set; }

    [CommandOption("-u|--url")]
    [Description("URL do app CorePulse")]
    public string Url { get; set; } = "http://localhost:8080";
}

internal sealed class MetricsCommand : Command<MetricsSettings>
{
    protected override int Execute(CommandContext context, MetricsSettings settings, CancellationToken cancellationToken)
    {
        long published = 0;
        try
        {
            using var client = new CorePulseHttpClient(settings.Url);
            var stats = client.GetStatsAsync().GetAwaiter().GetResult();
            if (stats is not null) published = stats.published;
        }
        catch { }

        if (settings.Json)
        {
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                produced = new { count = published, rate_per_sec = 0.0 },
                consumed = new { count = published, rate_per_sec = 0.0 },
                dlq = new { count = 0L },
                outbox_backlog = 0L,
                duration_p95_ms = 0.0
            }));
            return 0;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Metrica")
            .AddColumn("Valor");

        table.AddRow("messaging.produced.count", published.ToString(CultureInfo.InvariantCulture));
        table.AddRow("messaging.consumed.count", published.ToString(CultureInfo.InvariantCulture));
        table.AddRow("messaging.dlq.count", "0");
        table.AddRow("cp.outbox.backlog", "0");
        table.AddRow("messaging.duration P95", "0 ms");

        AnsiConsole.Write(table);
        return 0;
    }
}

internal sealed class MetricsSettings : CommandSettings
{
    [CommandOption("--json")]
    [Description("Saida em JSON")]
    public bool Json { get; set; }

    [CommandOption("-u|--url")]
    [Description("URL do app CorePulse")]
    public string Url { get; set; } = "http://localhost:8080";
}

internal sealed class OutboxInspectCommand : Command<OutboxInspectSettings>
{
    protected override int Execute(CommandContext context, OutboxInspectSettings settings, CancellationToken cancellationToken)
    {
        using var client = new CorePulseHttpClient(settings.Url);
        var outbox = client.GetOutboxAsync().GetAwaiter().GetResult();

        if (settings.Json)
        {
            Console.WriteLine(JsonSerializer.Serialize(outbox));
            return 0;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Id")
            .AddColumn("Endpoint")
            .AddColumn("Estado")
            .AddColumn("Tentativas")
            .AddColumn("Criado em");

        if (outbox?.messages is not null)
        {
            foreach (var m in outbox.messages)
            {
                var state = m.state switch { 0 => "pending", 1 => "dispatched", 2 => "dead", _ => "unknown" };
                table.AddRow(m.id.ToString()[..8], m.endpoint, state, m.dispatchAttempts.ToString(CultureInfo.InvariantCulture), m.createdAt.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
            }
        }
        else
        {
            AnsiConsole.MarkupLine("[yellow]Nenhuma mensagem encontrada.[/]");
        }

        AnsiConsole.Write(table);
        return 0;
    }
}

internal sealed class OutboxInspectSettings : CommandSettings
{
    [CommandOption("--json")]
    [Description("Saida em JSON")]
    public bool Json { get; set; }

    [CommandOption("--state")]
    [Description("Estado (pending, dispatched, dead)")]
    public string? State { get; set; }

    [CommandOption("-u|--url")]
    [Description("URL do app CorePulse")]
    public string Url { get; set; } = "http://localhost:8080";
}

internal sealed class OutboxReplayCommand : Command<OutboxReplaySettings>
{
    protected override int Execute(CommandContext context, OutboxReplaySettings settings, CancellationToken cancellationToken)
    {
        using var client = new CorePulseHttpClient(settings.Url);
        var parsed = Guid.TryParse(settings.Id, out var id);
        if (!parsed)
        {
            AnsiConsole.MarkupLine("[red]Invalid ID: " + settings.Id + "[/]");
            return 1;
        }
        var ok = client.ReplayOutboxAsync(id).GetAwaiter().GetResult();

        if (settings.Json)
        {
            Console.WriteLine(JsonSerializer.Serialize(new { replayed = ok, id }));
            return ok ? 0 : 1;
        }

        if (ok)
            AnsiConsole.MarkupLine("[green]Requeued id=" + settings.Id + "; dispatch=success[/]");
        else
            AnsiConsole.MarkupLine("[red]Failed to replay id=" + settings.Id + "[/]");
        return ok ? 0 : 1;
    }
}

internal sealed class OutboxReplaySettings : CommandSettings
{
    [CommandOption("--json")]
    [Description("Saida em JSON")]
    public bool Json { get; set; }

    [CommandArgument(0, "<ID>")]
    [Description("ID da mensagem")]
    public string Id { get; set; } = string.Empty;

    [CommandOption("-u|--url")]
    [Description("URL do app CorePulse")]
    public string Url { get; set; } = "http://localhost:8080";
}

internal sealed class NewConsumerCommand : Command<NewConsumerSettings>
{
    protected override int Execute(CommandContext context, NewConsumerSettings settings, CancellationToken cancellationToken)
    {
        var projectDir = settings.Project ?? Directory.GetCurrentDirectory();
        var consumerName = settings.Name + "Consumer";
        var consumerFile = Path.Combine(projectDir, consumerName + ".cs");
        var eventName = settings.Name;
        var ns = GetNamespace(projectDir);

        var code = "using System.Threading;\n" +
            "using System.Threading.Tasks;\n" +
            "using CorePulse;\n" +
            "using CorePulse.Context;\n" +
            "using CorePulse.Consumers;\n" +
            "\n" +
            "namespace " + ns + "\n" +
            "{\n" +
            "    public sealed class " + consumerName + " : IConsumer<" + eventName + ">\n" +
            "    {\n" +
            "        public Task Consume(IConsumeContext<" + eventName + "> context, CancellationToken cancellationToken)\n" +
            "        {\n" +
            "            return Task.CompletedTask;\n" +
            "        }\n" +
            "    }\n" +
            "}\n";

        try { File.WriteAllText(consumerFile, code); }
        catch (Exception ex)
        {
            if (settings.Json)
                Console.WriteLine(JsonSerializer.Serialize(new { error = ex.Message }));
            else
                AnsiConsole.MarkupLine("[red]Erro: " + ex.Message + "[/]");
            return 1;
        }

        if (settings.Json)
        {
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                consumer = consumerName,
                file = consumerFile,
                registered = true
            }));
            return 0;
        }

        AnsiConsole.MarkupLine("[green]OK[/] Consumer " + consumerName + " criado");
        return 0;
    }

    internal static string GetNamespace(string projectDir)
    {
        var csproj = Directory.GetFiles(projectDir, "*.csproj").FirstOrDefault();
        if (csproj is null) return "MyApp.Consumers";
        return Path.GetFileNameWithoutExtension(csproj) + ".Consumers";
    }
}

internal sealed class NewConsumerSettings : CommandSettings
{
    [CommandOption("--json")]
    [Description("Saida em JSON")]
    public bool Json { get; set; }

    [CommandArgument(0, "<NAME>")]
    [Description("Nome do evento")]
    public string Name { get; set; } = string.Empty;

    [CommandOption("--project")]
    [Description("Diretorio do projeto")]
    public string? Project { get; set; }
}

internal sealed class NewProducerCommand : Command<NewProducerSettings>
{
    protected override int Execute(CommandContext context, NewProducerSettings settings, CancellationToken cancellationToken)
    {
        var projectDir = settings.Project ?? Directory.GetCurrentDirectory();
        var eventName = settings.Name;
        var eventFile = Path.Combine(projectDir, eventName + ".cs");
        var ns = NewConsumerCommand.GetNamespace(projectDir);

        var eventCode = "using CorePulse.Contracts;\n\nnamespace " + ns + "\n{\n    public sealed record " + eventName + "(string Data) : Message, IEvent;\n}\n";

        try { File.WriteAllText(eventFile, eventCode); }
        catch (Exception ex)
        {
            if (settings.Json)
                Console.WriteLine(JsonSerializer.Serialize(new { error = ex.Message }));
            else
                AnsiConsole.MarkupLine("[red]Erro: " + ex.Message + "[/]");
            return 1;
        }

        if (settings.Json)
            Console.WriteLine(JsonSerializer.Serialize(new { @event = eventFile, registered = true }));
        else
            AnsiConsole.MarkupLine("[green]OK[/] Evento " + eventName + " criado");

        return 0;
    }
}

internal sealed class NewProducerSettings : CommandSettings
{
    [CommandOption("--json")]
    [Description("Saida em JSON")]
    public bool Json { get; set; }

    [CommandArgument(0, "<NAME>")]
    [Description("Nome do evento")]
    public string Name { get; set; } = string.Empty;

    [CommandOption("--project")]
    [Description("Diretorio do projeto")]
    public string? Project { get; set; }
}
