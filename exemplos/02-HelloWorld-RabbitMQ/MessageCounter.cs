using System.Threading;

namespace CorePulse.Samples.HelloWorldRabbitMQ;

public sealed class MessageCounter
{
    private long _published;
    private long _consumed;

    public long Published => Interlocked.Read(ref _published);
    public long Consumed => Interlocked.Read(ref _consumed);

    public void IncrementPublished() => Interlocked.Increment(ref _published);
    public void IncrementConsumed() => Interlocked.Increment(ref _consumed);
}
