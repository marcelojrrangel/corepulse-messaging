using System.Threading;

namespace CorePulse.Samples.HelloWorld;

public sealed class MessageCounter
{
    private long _published;
    public long Published => Interlocked.Read(ref _published);
    public void IncrementPublished() => Interlocked.Increment(ref _published);
}
