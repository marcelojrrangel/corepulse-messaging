using System;

namespace CorePulse.Dashboard;

public sealed class DashboardOptions
{
    public bool RequireAuthentication { get; set; }
    public string Path { get; set; } = "/corepulse";
    public int RefreshIntervalSeconds { get; set; } = 5;
}
