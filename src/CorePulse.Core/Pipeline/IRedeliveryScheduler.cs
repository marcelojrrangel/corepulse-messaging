using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;

namespace CorePulse.Pipeline
{
    public interface IRedeliveryScheduler
    {
        Task ScheduleRedeliveryAsync<T>(IConsumeContext<T> context, CancellationToken cancellationToken)
            where T : Message;
    }
}
