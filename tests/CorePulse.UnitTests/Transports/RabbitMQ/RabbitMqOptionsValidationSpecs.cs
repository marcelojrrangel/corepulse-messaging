using CorePulse.Transports.RabbitMQ;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Transports.RabbitMQ;

public sealed class RabbitMqOptionsValidationSpecs
{
    [Fact]
    public void Guest_credentials_on_localhost_is_valid()
    {
        var opts = new RabbitMqOptions { Username = "guest", Password = "guest" };
        opts.ValidateForEndpoint("localhost").Should().BeNull();
    }

    [Fact]
    public void Guest_credentials_on_loopback_is_valid()
    {
        var opts = new RabbitMqOptions { Username = "guest", Password = "guest" };
        opts.ValidateForEndpoint("127.0.0.1").Should().BeNull();
    }

    [Fact]
    public void Guest_credentials_on_remote_host_is_invalid()
    {
        var opts = new RabbitMqOptions { Username = "guest", Password = "guest" };
        opts.ValidateForEndpoint("rabbitmq.prod.internal")
            .Should().Contain("guest/guest");
    }

    [Fact]
    public void Custom_credentials_on_remote_host_is_valid()
    {
        var opts = new RabbitMqOptions { Username = "prod-user", Password = "s3cret!" };
        opts.ValidateForEndpoint("rabbitmq.prod.internal").Should().BeNull();
    }

    [Fact]
    public void Empty_username_is_invalid()
    {
        var opts = new RabbitMqOptions { Username = "", Password = "pass" };
        opts.ValidateForEndpoint("localhost").Should().Contain("Username");
    }

    [Fact]
    public void Empty_password_is_invalid()
    {
        var opts = new RabbitMqOptions { Username = "user", Password = "" };
        opts.ValidateForEndpoint("localhost").Should().Contain("Password");
    }
}
