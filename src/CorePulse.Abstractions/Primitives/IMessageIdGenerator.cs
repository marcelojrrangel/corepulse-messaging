namespace CorePulse.Primitives
{
    /// <summary>Estratégia de geração de <see cref="MessageId"/> — substituível p/ testes/seq/UUIDv7.</summary>
    public interface IMessageIdGenerator
    {
        /// <summary>Gera um novo <see cref="MessageId"/>.</summary>
        MessageId Create();
    }
}