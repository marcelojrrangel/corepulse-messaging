using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;

namespace CorePulse.Pipeline
{
    public interface IDlqRouter
    {
        Task RouteToDlqAsync<T>(IConsumeContext<T> context, Exception exception, CancellationToken cancellationToken)
            where T : Message;
    }
}
