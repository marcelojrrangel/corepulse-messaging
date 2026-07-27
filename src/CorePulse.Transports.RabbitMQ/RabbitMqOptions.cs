using System;
using System.Collections.Generic;

namespace CorePulse.Transports.RabbitMQ;

public sealed class RabbitMqOptions
{
    public List<ConnectionEntry> Connections { get; set; } = new()
    {
        new ConnectionEntry { Host = "localhost", Port = 5672 }
    };

    public string VirtualHost { get; set; } = "/";
    public string Username { get; set; } = "guest";
    public string Password { get; set; } = "guest";

    internal string? ValidateForEndpoint(string host)
    {
        const string defaultUser = "guest";
        const string defaultPass = "guest";

        if (string.Equals(Username, defaultUser, StringComparison.Ordinal) &&
            string.Equals(Password, defaultPass, StringComparison.Ordinal) &&
            !string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase))
        {
            return "Default guest/guest credentials cannot be used with non-localhost hosts. " +
                   "Set explicit Username and Password in RabbitMqOptions.";
        }

        if (string.IsNullOrWhiteSpace(Username))
            return "Username must not be empty.";

        if (string.IsNullOrWhiteSpace(Password))
            return "Password must not be empty.";

        return null;
    }

    public int PrefetchCount { get; set; } = 64;
    public int MaxConcurrentConsumers { get; set; } = Environment.ProcessorCount * 2;

    public bool PublisherConfirms { get; set; } = true;
    public bool Mandatory { get; set; } = true;

    public int ConnectionTimeoutSeconds { get; set; } = 10;
    public int AutomaticRecoveryIntervalSeconds { get; set; } = 5;

    public TlsOptions? Tls { get; set; }

    public sealed class ConnectionEntry
    {
        public string Host { get; set; } = "localhost";
        public int Port { get; set; } = 5672;
    }

    public sealed class TlsOptions
    {
        public bool Enabled { get; set; }
        public string? ServerName { get; set; }
        public string? CertPath { get; set; }
        public string? CertPassphrase { get; set; }
    }
}
