using System;
using System.Collections.Concurrent;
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
        private static readonly MethodInfo PublishAsyncMethod = typeof(IProducer).GetMethod("PublishAsync")!;
        private static readonly ConcurrentDictionary<Type, MethodInfo> CachedMethods = new();

        public static async Task DispatchAsync(IProducer producer, byte[] payload, string messageTypeName, string endpointName, Headers headers, ISerializer serializer, CancellationToken ct)
        {
            var messageType = Type.GetType(messageTypeName);
            if (messageType is null)
                throw new InvalidOperationException($"Cannot resolve message type '{messageTypeName}'");

            var message = serializer.Deserialize(payload, messageType);
            var genericMethod = CachedMethods.GetOrAdd(messageType, t => PublishAsyncMethod.MakeGenericMethod(t));
            var context = CreatePublishContext(message, headers, endpointName);
            var resultTask = (Task)genericMethod.Invoke(producer, new object[] { context, ct })!;
            await resultTask;
        }

        private static object CreatePublishContext(Message message, Headers headers, string endpointName)
        {
            var contextType = typeof(PublishContextImpl<>).MakeGenericType(message.GetType());
            return Activator.CreateInstance(contextType, message, headers, endpointName)
                ?? throw new InvalidOperationException($"Failed to create PublishContext for {message.GetType().Name}");
        }

        private sealed class PublishContextImpl<T> : IPublishContext<T>
            where T : Message
        {
            public T Message { get; }
            public MessageId MessageId { get; }
            public CorrelationId CorrelationId { get; }
            public Headers Headers { get; }
            public EndpointSpec Endpoint { get; }
            public EndpointSpec Destination { get; }
            public CancellationToken CancellationToken { get; }

            public PublishContextImpl(T message, Headers headers, string endpointName)
            {
                Message = message;
                Headers = headers;
                Destination = new EndpointSpec { Name = endpointName, Kind = EndpointKind.Event, Persistent = true };
                Endpoint = Destination;
                MessageId = MessageId.FromGuid(Guid.Parse(
                    headers.GetOrNull(HeaderNames.MessageId) ?? Guid.NewGuid().ToString()));
                CorrelationId = CorrelationId.FromGuid(Guid.Parse(
                    headers.GetOrNull(HeaderNames.CorrelationId) ?? Guid.NewGuid().ToString()));
            }

            public void SetHeader(string key, string value) { }
        }
    }
}
