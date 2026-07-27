using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Pipeline;
using CorePulse.Primitives;

namespace CorePulse.Diagnostics
{
    public sealed class TelemetryPublishFilter<T> : IPublishFilter<T>
        where T : Message, IEvent
    {
        public async Task Send(IPublishContext<T> context, IFilter<IPublishContext<T>> next, CancellationToken cancellationToken)
        {
            var activity = CorePulseDiagnostics.Messaging.StartActivity($"{context.Destination.Name} publish");
            if (activity is not null)
            {
                activity.SetTag("messaging.system", "corepulse");
                activity.SetTag("messaging.destination.name", context.Destination.Name);
                activity.SetTag("messaging.operation.type", "publish");
                activity.SetTag("messaging.message.id", context.MessageId.ToString());

                if (Activity.Current?.Id is not null)
                    context.SetHeader(HeaderNames.Traceparent, Activity.Current.Id);

                if (Activity.Current?.TraceStateString is not null)
                    context.SetHeader(HeaderNames.Tracestate, Activity.Current.TraceStateString);

                var baggageActivity = Activity.Current?.Baggage;
                if (baggageActivity is not null)
                {
                    var parts = baggageActivity.Select(kvp => $"{kvp.Key}={kvp.Value}");
                    context.SetHeader(HeaderNames.Baggage, string.Join(",", parts));
                }
            }

            CorePulseDiagnostics.InflightCount.Add(1);

            var sw = Stopwatch.StartNew();
            try
            {
                await next.Send(context, next, cancellationToken);
                activity?.SetStatus(ActivityStatusCode.Ok);
            }
            catch (Exception ex)
            {
                activity?.SetStatus(ActivityStatusCode.Error, ExceptionSanitizer.ToSafeReason(ex));
                activity?.AddException(ex);
                throw;
            }
            finally
            {
                sw.Stop();
                CorePulseDiagnostics.InflightCount.Add(-1);
                activity?.Dispose();
                CorePulseDiagnostics.ProducedCount.Add(1,
                    new KeyValuePair<string, object?>("messaging.system", "corepulse"),
                    new KeyValuePair<string, object?>("messaging.destination.name", context.Destination.Name));
                CorePulseDiagnostics.Duration.Record(sw.Elapsed.TotalMilliseconds,
                    new KeyValuePair<string, object?>("messaging.operation.type", "publish"));
            }
        }
    }

    public sealed class TelemetrySendFilter<T> : ISendFilter<T>
        where T : Message, ICommand
    {
        public async Task Send(ISendContext<T> context, IFilter<ISendContext<T>> next, CancellationToken cancellationToken)
        {
            var activity = CorePulseDiagnostics.Messaging.StartActivity($"{context.Destination.Name} send");
            if (activity is not null)
            {
                activity.SetTag("messaging.system", "corepulse");
                activity.SetTag("messaging.destination.name", context.Destination.Name);
                activity.SetTag("messaging.operation.type", "send");
                activity.SetTag("messaging.message.id", context.MessageId.ToString());

                if (Activity.Current?.Id is not null)
                    context.SetHeader(HeaderNames.Traceparent, Activity.Current.Id);

                if (Activity.Current?.TraceStateString is not null)
                    context.SetHeader(HeaderNames.Tracestate, Activity.Current.TraceStateString);

                var baggageActivity = Activity.Current?.Baggage;
                if (baggageActivity is not null)
                {
                    var parts = baggageActivity.Select(kvp => $"{kvp.Key}={kvp.Value}");
                    context.SetHeader(HeaderNames.Baggage, string.Join(",", parts));
                }
            }

            CorePulseDiagnostics.InflightCount.Add(1);

            var sw = Stopwatch.StartNew();
            try
            {
                await next.Send(context, next, cancellationToken);
                activity?.SetStatus(ActivityStatusCode.Ok);
            }
            catch (Exception ex)
            {
                activity?.SetStatus(ActivityStatusCode.Error, ExceptionSanitizer.ToSafeReason(ex));
                activity?.AddException(ex);
                throw;
            }
            finally
            {
                sw.Stop();
                CorePulseDiagnostics.InflightCount.Add(-1);
                activity?.Dispose();
                CorePulseDiagnostics.ProducedCount.Add(1,
                    new KeyValuePair<string, object?>("messaging.system", "corepulse"),
                    new KeyValuePair<string, object?>("messaging.destination.name", context.Destination.Name));
                CorePulseDiagnostics.Duration.Record(sw.Elapsed.TotalMilliseconds,
                    new KeyValuePair<string, object?>("messaging.operation.type", "send"));
            }
        }
    }

    public sealed class TelemetryConsumeFilter<T> : IConsumeFilter<T>
        where T : Message
    {
        public async Task Send(IConsumeContext<T> context, IFilter<IConsumeContext<T>> next, CancellationToken cancellationToken)
        {
            var traceparent = context.Headers.GetOrNull(HeaderNames.Traceparent);
            var tracestate = context.Headers.GetOrNull(HeaderNames.Tracestate);
            var baggageStr = context.Headers.GetOrNull(HeaderNames.Baggage);

            if (baggageStr is not null && Activity.Current is not null)
            {
                foreach (var part in baggageStr.Split(','))
                {
                    var eq = part.IndexOf('=');
                    if (eq > 0)
                        Activity.Current.AddBaggage(part[..eq].Trim(), part[(eq + 1)..].Trim());
                }
            }

            var activity = CorePulseDiagnostics.Messaging.StartActivity($"{context.Endpoint.Name} process");
            if (activity is not null)
            {
                activity.SetTag("messaging.system", "corepulse");
                activity.SetTag("messaging.destination.name", context.Endpoint.Name);
                activity.SetTag("messaging.operation.type", "process");
                activity.SetTag("messaging.message.id", context.MessageId.ToString());

                if (traceparent is not null && Activity.Current is not null)
                    activity.SetParentId(traceparent);

                if (tracestate is not null)
                    activity.TraceStateString = tracestate;
            }

            CorePulseDiagnostics.InflightCount.Add(1);

            var sw = Stopwatch.StartNew();
            try
            {
                await next.Send(context, next, cancellationToken);
                activity?.SetStatus(ActivityStatusCode.Ok);
                CorePulseDiagnostics.ConsumedCount.Add(1,
                    new KeyValuePair<string, object?>("messaging.system", "corepulse"),
                    new KeyValuePair<string, object?>("messaging.destination.name", context.Endpoint.Name));
            }
            catch (Exception ex)
            {
                activity?.SetStatus(ActivityStatusCode.Error, ExceptionSanitizer.ToSafeReason(ex));
                activity?.AddException(ex);
                throw;
            }
            finally
            {
                sw.Stop();
                CorePulseDiagnostics.InflightCount.Add(-1);
                activity?.Dispose();
                CorePulseDiagnostics.Duration.Record(sw.Elapsed.TotalMilliseconds,
                    new KeyValuePair<string, object?>("messaging.operation.type", "process"));
            }
        }
    }
}
