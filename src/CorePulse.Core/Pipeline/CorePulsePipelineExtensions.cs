using System;
using CorePulse.Context;
using CorePulse.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace CorePulse.Pipeline
{
    public static class CorePulsePipelineExtensions
    {
        public static ICorePulseConfig UseRetry(
            this ICorePulseConfig config,
            Action<RetryPolicyBuilder> configure)
        {
            var builder = new RetryPolicyBuilder(RetryMode.Exponential, TimeSpan.FromMilliseconds(200));
            configure(builder);
            var policy = builder.Build();
            config.Services.AddSingleton(policy);
            config.Services.AddSingleton(typeof(RetryFilter<>));
            return config;
        }

        public static ICorePulseConfig UseCircuitBreaker(
            this ICorePulseConfig config,
            Action<CircuitBreakerOptions>? configure = null)
        {
            var options = new CircuitBreakerOptions();
            configure?.Invoke(options);
            config.Services.AddSingleton(options);
            config.Services.AddSingleton(typeof(CircuitBreakerFilter<>));
            return config;
        }

        public static ICorePulseConfig UseRateLimiter(
            this ICorePulseConfig config,
            Action<RateLimiterOptions>? configure = null)
        {
            var options = new RateLimiterOptions();
            configure?.Invoke(options);
            config.Services.AddSingleton(options);
            config.Services.AddSingleton(typeof(RateLimiterFilter<>));
            return config;
        }

        public static ICorePulseConfig UseDlq(
            this ICorePulseConfig config,
            IDlqRouter? router = null)
        {
            config.Services.AddSingleton(router ?? new DefaultDlqRouter());
            config.Services.AddSingleton(typeof(DlqFilter<>));
            return config;
        }
    }
}
