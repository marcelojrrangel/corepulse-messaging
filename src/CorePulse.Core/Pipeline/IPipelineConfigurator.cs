using System;
using System.Collections.Generic;
using CorePulse.Context;

namespace CorePulse.Pipeline
{
    /// <summary>
    /// Configurador fluente do pipeline CorePulse — aceita registro de filtros por nome semântico
    /// (Telemetry/Outbox/Retry/Inbox/ConcurrencyLimit/Redelivery/CircuitBreaker/Transport).
    /// </summary>
    /// <typeparam name="TContext">Tipo do contexto do pipeline.</typeparam>
    public interface IPipelineConfigurator<TContext> where TContext : IContextBase
    {
        /// <summary>Adiciona um filtro na ordem declarada.</summary>
        IPipelineConfigurator<TContext> Use(IFilter<TContext> filter);

        /// <summary>Adiciona um filtro leaf (final).</summary>
        IPipelineConfigurator<TContext> UseTerminal(IFilter<TContext> filter);

        /// <summary>Retorna a lista atual de filtros registrados em ordem.</summary>
        IReadOnlyList<IFilter<TContext>> Filters { get; }
    }

    /// <summary>Implementação default do <see cref="IPipelineConfigurator{TContext}"/>.</summary>
    public sealed class PipelineConfigurator<TContext> : IPipelineConfigurator<TContext>
        where TContext : IContextBase
    {
        private readonly PipelineBuilder<TContext> _builder = new PipelineBuilder<TContext>();

        public IPipelineConfigurator<TContext> Use(IFilter<TContext> filter)
        {
            _builder.Use(filter);
            return this;
        }

        public IPipelineConfigurator<TContext> UseTerminal(IFilter<TContext> filter)
        {
            _builder.UseTerminal(filter);
            return this;
        }

        public IReadOnlyList<IFilter<TContext>> Filters => _builder.FiltersSnapshot;

        /// <summary>Constrói o <see cref="Pipeline{TContext}"/>.</summary>
        public Pipeline<TContext> Build() => _builder.Build();
    }
}