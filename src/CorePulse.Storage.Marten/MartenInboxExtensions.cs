using CorePulse.Inbox;
using CorePulse.Storage.Marten;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CorePulse
{
    public static class MartenInboxExtensions
    {
        public static IServiceCollection AddCorePulseMartenInbox(
            this IServiceCollection services,
            string connectionString)
        {
            services.AddSingleton<IInboxStorage>(sp =>
            {
                var logger = sp.GetRequiredService<ILogger<MartenInboxStorage>>();
                var storage = new MartenInboxStorage(connectionString, logger);
                storage.InitializeAsync().GetAwaiter().GetResult();
                return storage;
            });
            return services;
        }
    }
}
