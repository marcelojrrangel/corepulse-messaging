using System;

namespace CorePulse.Dashboard;

public sealed class DashboardOptions
{
    /// <summary>
    /// If true, requires authentication via API key.
    /// Default: true (secure by default).
    /// Set to false or use COREPULSE_DASHBOARD_AUTH=false env var to disable.
    /// </summary>
    public bool RequireAuthentication { get; set; } = true;

    /// <summary>API key for simple auth. Requests must include header X-CorePulse-Key.</summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// When true, unauthenticated requests from loopback addresses are allowed
    /// even when RequireAuthentication is true. Useful for local development.
    /// Default: true.
    /// </summary>
    public bool AllowLocalWithoutAuth { get; set; } = true;

    /// <summary>Dashboard path (default: /corepulse).</summary>
    public string Path { get; set; } = "/corepulse";

    /// <summary>Refresh interval for Blazor pages (seconds).</summary>
    public int RefreshIntervalSeconds { get; set; } = 5;
}