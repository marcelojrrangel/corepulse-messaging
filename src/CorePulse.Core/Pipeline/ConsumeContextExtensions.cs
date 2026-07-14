using CorePulse.Context;
using CorePulse.Contracts;
using CorePulse.Primitives;

namespace CorePulse.Pipeline
{
    public static class ConsumeContextExtensions
    {
        public static int GetRetryAttempt<T>(this IConsumeContext<T> context) where T : Message
        {
            var raw = context.Headers.GetOrNull(HeaderNames.RetryAttempts);
            return int.TryParse(raw, out var val) ? val : 0;
        }

        internal static void SetRetryAttempt<T>(IConsumeContext<T> context, int attempt) where T : Message
        {
            context.SetHeader(HeaderNames.RetryAttempts, attempt.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
