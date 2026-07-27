using CorePulse.Context;
using CorePulse.Pipeline;

namespace CorePulse.UnitTests.Helpers;

public sealed class DelegateFilter<TContext> : IFilter<TContext> where TContext : IContextBase
{
    private readonly Func<TContext, IFilter<TContext>, CancellationToken, Task> _handler;
    public DelegateFilter(Func<TContext, IFilter<TContext>, CancellationToken, Task> handler) => _handler = handler;
    public Task Send(TContext context, IFilter<TContext> next, CancellationToken cancellationToken)
        => _handler(context, next, cancellationToken);
}
