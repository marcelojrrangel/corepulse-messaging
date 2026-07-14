namespace CorePulse.Primitives
{
    /// <summary>Gerador default — usa <see cref="MessageId.NewGuid"/> (aleatório, não determinístico).</summary>
    public sealed class DefaultMessageIdGenerator : IMessageIdGenerator
    {
        public MessageId Create() => MessageId.NewGuid();
    }
}