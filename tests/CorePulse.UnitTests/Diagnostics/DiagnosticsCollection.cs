using Xunit;

namespace CorePulse.UnitTests.Diagnostics;

/// <summary>
/// Collection definition para testes de diagnóstico (Telemetry, Metrics).
/// Força execução sequencial porque compartilham ActivitySource/Meter estáticos
/// em CorePulseDiagnostics — paralelismo causa race conditions.
/// </summary>
[CollectionDefinition("Diagnostics", DisableParallelization = true)]
public sealed class DiagnosticsCollection : ICollectionFixture<object>
{
    // No fixture needed — only serves to group tests for sequential execution
}
