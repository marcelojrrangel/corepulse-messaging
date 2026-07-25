using System;

namespace CorePulse.Dashboard;

public sealed class DashboardOptions
{
    /// <summary>If true, requires authentication via API key or custom policy.</summary>
    public bool RequireAuthentication { get; set; }

    /// <summary>API key for simple auth. If set, requests must include header X-CorePulse-Key.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Dashboard path (default: /corepulse).</summary>
    public string Path { get; set; } = "/corepulse";

    /// <summary>Refresh interval for Blazor pages (seconds).</summary>
    public int RefreshIntervalSeconds { get; set; } = 5;
}