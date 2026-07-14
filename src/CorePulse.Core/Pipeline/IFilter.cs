using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;

namespace CorePulse.Pipeline
{
    /// <summary>
    /// Filtro do pipeline CorePulse — chama <c>next</c>.Send para continuar, ou
    /// short-circuit ao não chamar. Composição estilo decorator (AOT-friendly, sem reflexão).
    ///
    /// Referência: ADR-002 — Pipeline unificado via IFilter&lt;TContext&gt;.
    /// </summary>
    /// <typeparam name="TContext">Tipo do contexto de operação (Publish/Send/Consume).</typeparam>
    public interface IFilter<TContext> where TContext : IContextBase
    {
        /// <summary>Processa o contexto. Chame o filtro <c>next</c>.Send para continuar.</summary>
        Task Send(TContext context, IFilter<TContext> next, CancellationToken cancellationToken);
    }

    /// <summary>Marker para filtros de publish (filtram <c>IPublishContext&lt;T&gt;</c>).</summary>
    public interface IPublishFilter<T> : IFilter<IPublishContext<T>> where T : CorePulse.Contracts.Message, CorePulse.Contracts.IEvent { }

    /// <summary>Marker para filtros de send (filtram <c>ISendContext&lt;T&gt;</c>).</summary>
    public interface ISendFilter<T> : IFilter<ISendContext<T>> where T : CorePulse.Contracts.Message, CorePulse.Contracts.ICommand { }

    /// <summary>Marker para filtros de consume.</summary>
    public interface IConsumeFilter<T> : IFilter<IConsumeContext<T>> where T : CorePulse.Contracts.Message { }

    /// <summary>Filtro terminal (leaf) — não chama <see cref="IFilter{TContext}.Send"/> de um próximo.</summary>
    public abstract class LeafFilter<TContext> : IFilter<TContext> where TContext : IContextBase
    {
        public abstract Task Send(TContext context, IFilter<TContext> next, CancellationToken cancellationToken);

        /// <summary>Não fazer nada caso um leaf receba próximo (normalmente null).</summary>
        protected static Task Pass(TContext context, IFilter<TContext> next, CancellationToken ct) => Task.CompletedTask;
    }
}