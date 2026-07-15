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
            return JsonSerializer.Deserialize<T>(body, Options)!;
        }

        public Message Deserialize(byte[] body, Type messageType)
        {
            return (Message)JsonSerializer.Deserialize(body, messageType, Options)!;
        }
    }
}
