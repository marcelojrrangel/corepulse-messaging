using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;

namespace CorePulse.Pipeline
{
    /// <summary>
    /// Pipeline encadeado de filtros <see cref="IFilter{TContext}"/> estilo decorator.
    /// Construído por <see cref="PipelineBuilder{TContext}"/> a partir de uma lista ordenada.
    /// O último filtro pode short-circuit (leaf), não chamando <c>next</c>.
    /// </summary>
    public sealed class Pipeline<TContext> where TContext : IContextBase
    {
        private readonly IFilter<TContext> _head;

        internal Pipeline(IFilter<TContext> head) { _head = head; }

        /// <summary>Executa o pipeline invocando o primeiro filtro.</summary>
        public Task SendAsync(TContext context, CancellationToken cancellationToken = default)
        {
            // Terminal "noop" — referência estável para o final da cadeia.
            return _head.Send(context, TerminalFilter.Instance, cancellationToken);
        }

        private sealed class TerminalFilter : IFilter<TContext>
        {
            public static readonly TerminalFilter Instance = new TerminalFilter();
            private TerminalFilter() { }
            public Task Send(TContext context, IFilter<TContext> next, CancellationToken cancellationToken) => Task.CompletedTask;
        }
    }
}