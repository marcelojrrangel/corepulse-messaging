using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace CorePulse.Tools.Cli;

internal sealed class CorePulseHttpClient : IDisposable
{
    private readonly HttpClient _http;

    public CorePulseHttpClient(string? baseUrl = null)
    {
        _http = new HttpClient { BaseAddress = new Uri(baseUrl ?? "http://localhost:8080"), Timeout = TimeSpan.FromSeconds(5) };
    }

    public async Task<HealthResponse?> GetHealthAsync()
    {
        try
        {
            var json = await _http.GetStringAsync("/corepulse/health");
            return JsonSerializer.Deserialize<HealthResponse>(json);
        }
        catch { return null; }
    }

    public async Task<StatsResponse?> GetStatsAsync()
    {
        try
        {
            var json = await _http.GetStringAsync("/stats");
            return JsonSerializer.Deserialize<StatsResponse>(json);
        }
        catch { return null; }
    }

    public void Dispose() => _http.Dispose();

    public sealed record HealthResponse(string status, string service, string version);
    public sealed record StatsResponse(long published, string time);
}
