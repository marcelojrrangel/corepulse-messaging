using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Primitives;
using CorePulse.Serialization;
using CorePulse.Transports;

namespace CorePulse.Outbox
{
    internal static class OutboxDispatcher
    {
        public static async Task DispatchAsync(IProducer producer, byte[] payload, string messageTypeName, string endpointName, Headers headers, ISerializer serializer, CancellationToken ct)
        {
            var messageType = Type.GetType(messageTypeName);
            if (messageType is null)
                throw new InvalidOperationException($"Cannot resolve message type '{messageTypeName}'");

            var destination = new EndpointSpec
            {
                Name = endpointName,
                Kind = EndpointKind.Event,
                Persistent = true
            };

            await producer.PublishRawAsync(messageType, payload, headers, destination, ct);
        }
    }
}
