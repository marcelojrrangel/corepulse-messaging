using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Diagnostics;
using CorePulse.Outbox;
using CorePulse.Primitives;
using CorePulse.Serialization;
using CorePulse.Transports;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CorePulse.Outbox
{
    public sealed class OutboxDispatcherService : BackgroundService
    {
        private readonly IOutboxStorage _storage;
        private readonly ITransport? _transport;
        private readonly ISerializer? _serializer;
        private readonly OutboxOptions _options;
        private readonly ILogger<OutboxDispatcherService> _logger;

        public OutboxDispatcherService(IOutboxStorage storage, OutboxOptions options, ILogger<OutboxDispatcherService> logger, ITransport? transport = null, ISerializer? serializer = null)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _transport = transport;
            _serializer = serializer;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("OutboxDispatcherService started (PollInterval={PollInterval}, BatchSize={BatchSize}, MaxConcurrency={MaxConcurrency}, Transport={Transport})",
                _options.PollInterval, _options.BatchSize, _options.MaxConcurrency, _transport?.Name ?? "none");

            var producer = _transport is not null ? await _transport.CreateProducerAsync(stoppingToken) : null;

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var leased = await _storage.LeaseAsync(_options.BatchSize, stoppingToken);

                    CorePulseDiagnostics.OutboxBacklog.Add(leased.Count);

                    if (leased.Count == 0)
                    {
                        await Task.Delay(_options.PollInterval, stoppingToken);
                        continue;
                    }

                    await Parallel.ForEachAsync(leased, new ParallelOptions
                    {
                        MaxDegreeOfParallelism = _options.MaxConcurrency,
                        CancellationToken = stoppingToken
                    }, async (msg, ct) =>
                    {
                        using var activity = CorePulseDiagnostics.Outbox.StartActivity("outbox.dispatch");
                        if (activity is not null)
                        {
                            activity.SetTag("messaging.outbox.message_id", msg.MessageId);
                            activity.SetTag("messaging.outbox.endpoint", msg.Endpoint);
                        }

                        var sw = Stopwatch.StartNew();
                        try
                        {
                            if (producer is not null && _serializer is not null)
                            {
                                var headers = new HeadersBuilder()
                                    .WithMessageId(MessageId.FromGuid(Guid.TryParse(msg.MessageId, out var mid) ? mid : Guid.NewGuid()))
                                    .WithCorrelationId(CorrelationId.FromGuid(Guid.TryParse(msg.CorrelationId, out var cid) ? cid : Guid.NewGuid()))
                                    .Build();

                                await OutboxDispatcher.DispatchAsync(producer, msg.Payload, msg.Type, msg.Endpoint, headers, _serializer, ct);
                            }
                            await _storage.MarkDispatchedAsync(msg.Id, ct);
                            sw.Stop();
                            activity?.SetStatus(ActivityStatusCode.Ok);
                            _logger.LogDebug("Dispatched outbox msg {MessageId} ({Id}) to endpoint {Endpoint}", msg.MessageId, msg.Id, msg.Endpoint);
                        }
                        catch (Exception ex)
                        {
                            sw.Stop();
                            activity?.SetStatus(ActivityStatusCode.Error, ExceptionSanitizer.ToSafeReason(ex));
                            activity?.AddException(ex);
                            _logger.LogWarning(ex, "Failed to dispatch outbox msg {MessageId} ({Id}), attempt {Attempt}",
                                msg.MessageId, msg.Id, msg.DispatchAttempts + 1);
                            await _storage.IncrementAttemptAsync(msg.Id, ExceptionSanitizer.ToSafeLastError(ex), ct);

                            if (msg.DispatchAttempts + 1 >= _options.MaxAttempts)
                            {
                                await _storage.MarkDeadAsync(msg.Id, ct);
                                CorePulseDiagnostics.OutboxDeadCount.Add(1,
                                    new KeyValuePair<string, object?>("messaging.outbox.endpoint", msg.Endpoint));
                                _logger.LogError("Outbox msg {MessageId} ({Id}) marked dead after {MaxAttempts} attempts",
                                    msg.MessageId, msg.Id, _options.MaxAttempts);
                            }
                        }
                        finally
                        {
                            CorePulseDiagnostics.OutboxBacklog.Add(-1);
                            CorePulseDiagnostics.OutboxDispatchDuration.Record(sw.Elapsed.TotalMilliseconds,
                                new KeyValuePair<string, object?>("messaging.outbox.endpoint", msg.Endpoint));
                        }
                    });
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Unexpected error in OutboxDispatcherService loop");
                    await Task.Delay(_options.PollInterval, stoppingToken);
                }
            }

            _logger.LogInformation("OutboxDispatcherService stopped");
        }
    }
}
