using CorePulse.Dashboard;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Dashboard;

public sealed class DashboardAuthSpecs
{
    [Fact]
    public void Default_options_require_authentication()
    {
        var opts = new DashboardOptions();
        opts.RequireAuthentication.Should().BeTrue();
    }

    [Fact]
    public void AllowLocalWithoutAuth_defaults_to_true()
    {
        var opts = new DashboardOptions();
        opts.AllowLocalWithoutAuth.Should().BeTrue();
    }

    [Fact]
    public void ApiKey_defaults_to_null()
    {
        var opts = new DashboardOptions();
        opts.ApiKey.Should().BeNull();
    }
}
