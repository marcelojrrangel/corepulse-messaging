using CorePulse.Outbox;
using CorePulse.Inbox;
using CorePulse.Storage.EFCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CorePulse
{
    public static class CorePulseStorageExtensions
    {
        public static IServiceCollection AddCorePulseEFCoreOutbox<TContext>(this IServiceCollection services)
            where TContext : CorePulseDbContext
        {
            services.AddDbContextFactory<TContext>();
            services.AddSingleton<IOutboxStorage, EFCoreOutboxStorage>();
            return services;
        }

        public static IServiceCollection AddCorePulseEFCoreInbox<TContext>(this IServiceCollection services)
            where TContext : CorePulseDbContext
        {
            services.AddDbContextFactory<TContext>();
            services.AddSingleton<IInboxStorage, EFCoreInboxStorage>();
            return services;
        }
    }
}
