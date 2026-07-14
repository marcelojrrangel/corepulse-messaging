using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Outbox;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CorePulse.Outbox
{
    public sealed class OutboxDispatcherService : BackgroundService
    {
        private readonly IOutboxStorage _storage;
        private readonly OutboxOptions _options;
        private readonly ILogger<OutboxDispatcherService> _logger;

        public OutboxDispatcherService(IOutboxStorage storage, OutboxOptions options, ILogger<OutboxDispatcherService> logger)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("OutboxDispatcherService started (PollInterval={PollInterval}, BatchSize={BatchSize}, MaxConcurrency={MaxConcurrency})",
                _options.PollInterval, _options.BatchSize, _options.MaxConcurrency);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var leased = await _storage.LeaseAsync(_options.BatchSize, stoppingToken);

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
                        try
                        {
                            await _storage.MarkDispatchedAsync(msg.Id, ct);
                            _logger.LogDebug("Dispatched outbox msg {MessageId} ({Id})", msg.MessageId, msg.Id);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Failed to dispatch outbox msg {MessageId} ({Id}), attempt {Attempt}",
                                msg.MessageId, msg.Id, msg.DispatchAttempts + 1);
                            await _storage.IncrementAttemptAsync(msg.Id, ex.Message, ct);

                            if (msg.DispatchAttempts + 1 >= _options.MaxAttempts)
                            {
                                await _storage.MarkDeadAsync(msg.Id, ct);
                                _logger.LogError("Outbox msg {MessageId} ({Id}) marked dead after {MaxAttempts} attempts",
                                    msg.MessageId, msg.Id, _options.MaxAttempts);
                            }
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
