namespace CorePulse.Outbox
{
    public enum OutboxState
    {
        Pending = 0,
        Dispatched = 1,
        Dead = 2
    }
}
