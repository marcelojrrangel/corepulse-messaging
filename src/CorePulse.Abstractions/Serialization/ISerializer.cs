using System;
using CorePulse.Contracts;

namespace CorePulse.Serialization
{
    public interface ISerializer
    {
        byte[] Serialize<T>(T message) where T : Message;

        T Deserialize<T>(byte[] body) where T : Message;

        Message Deserialize(byte[] body, Type messageType);
    }
}
