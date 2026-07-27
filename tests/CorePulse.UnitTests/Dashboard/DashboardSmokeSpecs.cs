using CorePulse.Dashboard;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace CorePulse.UnitTests.Dashboard;

public sealed class DashboardSmokeSpecs
{
    [Fact]
    public void AddCorePulseDashboard_registers_options()
    {
        var services = new ServiceCollection();
        services.AddCorePulseDashboard();
        var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<DashboardOptions>>();
        options.Value.RequireAuthentication.Should().BeTrue();
    }

    [Fact]
    public void AddCorePulseDashboard_does_not_throw()
    {
        var services = new ServiceCollection();
        var act = () => services.AddCorePulseDashboard();
        act.Should().NotThrow();
    }
}
