using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace CorePulse.Diagnostics
{
    public static class CorePulseTelemetryExtensions
    {
        public static IServiceCollection AddCorePulseTelemetry(
            this IServiceCollection services,
            Action<TelemetryOptions>? configure = null)
        {
            var options = new TelemetryOptions();
            configure?.Invoke(options);

            services.TryAddSingleton<IMessageEnricher, DefaultMessageEnricher>();
            services.AddSingleton(options);

            if (options.EnableMetrics || options.EnableMessagingSource || options.EnableOutboxSource || options.EnableInboxSource)
            {
                try
                {
                    var openTelemetry = services.AddOpenTelemetry();

                    if (options.EnableMetrics)
                    {
                        openTelemetry.WithMetrics(metrics =>
                        {
                            metrics.AddMeter(CorePulseDiagnostics.MeterName);
                            if (!string.IsNullOrEmpty(options.OtlpEndpoint))
                                metrics.AddOtlpExporter(o => ConfigureOtlp(o, options));
                            if (!string.IsNullOrEmpty(options.PrometheusEndpoint))
                                metrics.AddPrometheusExporter(o => { o.ScrapeEndpointPath = options.PrometheusEndpoint; });
                        });
                    }

                    openTelemetry.WithTracing(tracing =>
                    {
                        tracing.AddSource(CorePulseDiagnostics.MessagingSourceName);
                        tracing.AddSource(CorePulseDiagnostics.OutboxSourceName);
                        tracing.AddSource(CorePulseDiagnostics.InboxSourceName);
                        if (!string.IsNullOrEmpty(options.OtlpEndpoint))
                            tracing.AddOtlpExporter(o => ConfigureOtlp(o, options));
                    });
                }
                catch (Exception)
                {
                    // OTel .NET 10 compatibility: exporter pode falhar silenciosamente.
                    // O framework continua funcionando sem tracing/metrics externos.
                }
            }

            return services;
        }

        private static void ConfigureOtlp(OtlpExporterOptions o, TelemetryOptions options)
        {
            o.Endpoint = new Uri(options.OtlpEndpoint!);
            o.Protocol = OtlpExportProtocol.Grpc;
        }
    }
}
