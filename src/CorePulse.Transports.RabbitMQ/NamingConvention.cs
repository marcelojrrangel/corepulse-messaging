using System;
using System.Text.RegularExpressions;

namespace CorePulse.Transports.RabbitMQ;

public sealed class NamingConvention
{
    public static readonly NamingConvention KebabCase = new(
        name => Regex.Replace(name, "([a-z])([A-Z])", "$1-$2").ToLowerInvariant());

    public static readonly NamingConvention SnakeCase = new(
        name => Regex.Replace(name, "([a-z])([A-Z])", "$1_$2").ToLowerInvariant());

    private readonly Func<string, string> _transform;

    public NamingConvention(Func<string, string> transform)
    {
        _transform = transform ?? throw new ArgumentNullException(nameof(transform));
    }

    public string Apply(string name) => _transform(name);

    public string ExchangeName(string endpointName) => Apply(endpointName);
    public string QueueName(string endpointName, string consumerId) => $"{Apply(endpointName)}:{consumerId}";
    public string DlqExchangeName(string endpointName, string consumerId) => $"{QueueName(endpointName, consumerId)}.dlx";
    public string DlqQueueName(string endpointName, string consumerId) => $"{QueueName(endpointName, consumerId)}_error";
}
