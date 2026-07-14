using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Outbox;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CorePulse.Outbox
{
    public sealed class OutboxRetentionService : BackgroundService
    {
        private readonly IOutboxStorage _storage;
        private readonly OutboxOptions _options;
        private readonly ILogger<OutboxRetentionService> _logger;

        public OutboxRetentionService(IOutboxStorage storage, OutboxOptions options, ILogger<OutboxRetentionService> logger)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("OutboxRetentionService started (Retention={Retention})", _options.Retention);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromHours(24), stoppingToken);

                    var olderThan = DateTimeOffset.UtcNow - _options.Retention;
                    var removed = await _storage.PurgeAsync(olderThan, stoppingToken);
                    if (removed > 0)
                        _logger.LogInformation("Retention cleanup removed {Count} dispatched messages older than {Date}", removed, olderThan);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Retention cleanup error");
                }
            }
        }
    }
}
