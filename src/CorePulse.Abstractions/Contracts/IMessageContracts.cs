namespace CorePulse.Contracts
{
    /// <summary>
    /// Marca uma mensagem semântica de comando (intenção imperativa, normalmente um destinatário único).
    /// Recomendado usar em <c>record</c> C# 9+ para imutabilidade e structural equality.
    /// </summary>
    public interface ICommand { }

    /// <summary>
    /// Marca uma mensagem semântica de evento (fato do passado, broadcast a múltiplos consumidores).
    /// Recomendado usar em <c>record</c> C# 9+.
    /// </summary>
    public interface IEvent { }

    /// <summary>
    /// Marca a resposta de <see cref="IRequest{TReply}"/>.
    /// </summary>
    public interface IReply { }

    /// <summary>
    /// Marca uma mensagem request/response — <typeparamref name="TReply"/> é a resposta esperada.
    /// </summary>
    /// <typeparam name="TReply">Tipo de resposta herdado de <see cref="IReply"/>.</typeparam>
    public interface IRequest<TReply> where TReply : IReply { }
}