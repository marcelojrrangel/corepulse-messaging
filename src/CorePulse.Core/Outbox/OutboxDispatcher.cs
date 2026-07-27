using System;
using System.Linq;
using System.Reflection;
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
            var messageType = ResolveType(messageTypeName);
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

        private static Type? ResolveType(string typeName)
        {
            var type = Type.GetType(typeName);
            if (type is not null)
                return type;

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                type = assembly.GetType(typeName);
                if (type is not null)
                    return type;
            }

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                foreach (var exportedType in assembly.GetExportedTypes())
                {
                    if (string.Equals(exportedType.FullName, typeName, StringComparison.Ordinal))
                        return exportedType;
                }
            }

            return null;
        }
    }
}
