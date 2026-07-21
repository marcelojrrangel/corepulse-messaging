using System;

namespace CorePulse.Exceptions
{
    /// <summary>
    /// Lançada quando um publish em modo mandatory não encontra rota (BasicReturn do broker).
    /// Herda de <see cref="BusinessDomainException"/> — configuração incorreta, não deve ser retentada.
    /// </summary>
    public sealed class NoRouteException : Exception
    {
        /// <summary>Exchange onde o publish foi enviado.</summary>
        public string Exchange { get; }

        /// <summary>Routing key que não encontrou destino.</summary>
        public string RoutingKey { get; }

        public NoRouteException(string exchange, string routingKey, string replyText)
            : base($"No route for message: exchange='{exchange}', routingKey='{routingKey}', reason='{replyText}'")
        {
            Exchange = exchange;
            RoutingKey = routingKey;
        }

        public NoRouteException(string exchange, string routingKey, string replyText, Exception innerException)
            : base($"No route for message: exchange='{exchange}', routingKey='{routingKey}', reason='{replyText}'", innerException)
        {
            Exchange = exchange;
            RoutingKey = routingKey;
        }
    }
}
