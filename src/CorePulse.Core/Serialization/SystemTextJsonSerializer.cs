using System;
using System.Text;
using System.Text.Json;
using CorePulse.Contracts;
using CorePulse.Serialization;

namespace CorePulse.Core.Serialization
{
    public sealed class SystemTextJsonSerializer : ISerializer
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        public byte[] Serialize<T>(T message) where T : Message
        {
            return JsonSerializer.SerializeToUtf8Bytes(message, Options);
        }

        public T Deserialize<T>(byte[] body) where T : Message
        {
            return JsonSerializer.Deserialize<T>(body, Options) ?? throw new InvalidOperationException($"Failed to deserialize {typeof(T).Name}: result was null");
        }

        public Message Deserialize(byte[] body, Type messageType)
        {
            return (Message?)JsonSerializer.Deserialize(body, messageType, Options)
                ?? throw new InvalidOperationException($"Failed to deserialize {messageType.Name}: result was null");
        }
    }
}
