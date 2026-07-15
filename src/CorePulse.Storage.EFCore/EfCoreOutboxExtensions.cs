using CorePulse.Outbox;
using CorePulse.Storage.EFCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CorePulse
{
    public static class EfCoreOutboxExtensions
    {
        public static ICorePulseConfig AddEfCoreOutbox(
            this ICorePulseConfig config,
            Action<OutboxOptions>? configure = null)
        {
            var options = new OutboxOptions();
            configure?.Invoke(options);

            var connectionString = options.ConnectionString
                ?? throw new InvalidOperationException("OutboxOptions.ConnectionString must be configured when using AddEfCoreOutbox.");

            config.Services.AddSingleton(options);
            config.Services.AddDbContextFactory<CorePulseDbContext>(db =>
                db.UseNpgsql(connectionString));
            config.Services.AddSingleton<IOutboxStorage, EFCoreOutboxStorage>();
            config.IsOutboxEnabled = true;

            return config;
        }
    }
}
