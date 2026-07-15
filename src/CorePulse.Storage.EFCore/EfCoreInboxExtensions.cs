using CorePulse.Inbox;
using CorePulse.Storage.EFCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CorePulse
{
    public static class EfCoreInboxExtensions
    {
        public static ICorePulseConfig AddEfCoreInbox(
            this ICorePulseConfig config,
            Action<InboxOptions>? configure = null)
        {
            var options = new InboxOptions();
            configure?.Invoke(options);

            var connectionString = options.ConnectionString
                ?? throw new InvalidOperationException("InboxOptions.ConnectionString must be configured when using AddEfCoreInbox.");

            config.Services.AddSingleton(options);
            config.Services.AddDbContextFactory<CorePulseDbContext>(db =>
                db.UseNpgsql(connectionString));
            config.Services.AddSingleton<IInboxStorage, EFCoreInboxStorage>();
            config.IsInboxEnabled = true;

            return config;
        }
    }
}
