using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;

namespace CorePulse.Pipeline
{
    /// <summary>
    /// Builder fluente para composição de pipeline. Use <see cref="Use"/> para adicionar
    /// filtros (na ordem declarada), ou use <see cref="UseTerminal"/> para configurar
    /// um filtro leaf (último).
    /// </summary>
    /// <typeparam name="TContext">Tipo do contexto do pipeline.</typeparam>
    public sealed class PipelineBuilder<TContext> where TContext : IContextBase
    {
        private readonly List<IFilter<TContext>> _filters = new List<IFilter<TContext>>();

        public PipelineBuilder<TContext> Use(IFilter<TContext> filter)
        {
            if (filter is null) throw new System.ArgumentNullException(nameof(filter));
            _filters.Add(filter);
            return this;
        }

        public PipelineBuilder<TContext> UseTerminal(IFilter<TContext> filter)
        {
            if (filter is null) throw new System.ArgumentNullException(nameof(filter));
            _filters.Add(filter);
            return this;
        }

        /// <summary>Constrói o <see cref="Pipeline{TContext}"/> encadeado (head = primeiro).</summary>
        public Pipeline<TContext> Build()
        {
            if (_filters.Count == 0) return new Pipeline<TContext>(NoopFilter.Instance);

            // Encadeia como decorators: head → next → next → leaf
            // Cada filtro chamado com seu "next" sendo o filtro seguinte na lista.
            IFilter<TContext> chain = new EndFilter();
            for (int i = _filters.Count - 1; i >= 0; i--)
            {
                chain = new WrapperFilter(_filters[i], chain);
            }
            return new Pipeline<TContext>(chain);
        }

        private sealed class WrapperFilter : IFilter<TContext>
        {
            private readonly IFilter<TContext> _current;
            private readonly IFilter<TContext> _next;
            public WrapperFilter(IFilter<TContext> current, IFilter<TContext> next) { _current = current; _next = next; }
            public Task Send(TContext context, IFilter<TContext> ignoredNext, CancellationToken cancellationToken)
                => _current.Send(context, _next, cancellationToken);
        }

        private sealed class EndFilter : IFilter<TContext>
        {
            public Task Send(TContext context, IFilter<TContext> next, CancellationToken cancellationToken) => Task.CompletedTask;
        }

        private sealed class NoopFilter : IFilter<TContext>
        {
            public static readonly NoopFilter Instance = new NoopFilter();
            public Task Send(TContext context, IFilter<TContext> next, CancellationToken cancellationToken) => Task.CompletedTask;
        }

        public IReadOnlyList<IFilter<TContext>> FiltersSnapshot => _filters;
    }
}