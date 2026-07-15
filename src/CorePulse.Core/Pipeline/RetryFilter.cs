using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Diagnostics;

namespace CorePulse.Pipeline
{
    public sealed class RetryFilter<T> : IConsumeFilter<T> where T : Message
    {
        private readonly RetryPolicy _policy;
        private readonly IExceptionClassifier _classifier;

        public RetryFilter(RetryPolicy policy, IExceptionClassifier? classifier = null)
        {
            _policy = policy ?? throw new ArgumentNullException(nameof(policy));
            _classifier = classifier ?? new DefaultExceptionClassifier();
        }

        public async Task Send(IConsumeContext<T> context, IFilter<IConsumeContext<T>> next, CancellationToken cancellationToken)
        {
            for (int attempt = 1; ; attempt++)
            {
                ConsumeContextExtensions.SetRetryAttempt(context, attempt);

                try
                {
                    await next.Send(context, next, cancellationToken);
                    return;
                }
                catch (Exception ex) when (attempt < _policy.MaxAttempts)
                {
                    var category = _classifier.Classify(ex);
                    if (category != ExceptionCategory.Transient)
                        throw;

                    var destName = context.Endpoint?.Name ?? "unknown";
                    CorePulseDiagnostics.RetryCount.Add(1,
                        new KeyValuePair<string, object?>("messaging.destination.name", destName),
                        new KeyValuePair<string, object?>("messaging.retry.attempt", attempt));

                    var delay = _policy.GetDelay(attempt);
                    if (delay > TimeSpan.Zero)
                        await Task.Delay(delay, cancellationToken);
                }
                catch (Exception) when (attempt >= _policy.MaxAttempts)
                {
                    ConsumeContextExtensions.SetRetryAttempt(context, _policy.MaxAttempts);
                    throw;
                }
            }
        }
    }
}
