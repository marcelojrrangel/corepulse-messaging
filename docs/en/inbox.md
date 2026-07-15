# Inbox

The Inbox pattern provides idempotent message processing by deduplicating incoming messages.

```csharp
builder.Services.AddCorePulse(cfg => cfg
    .AddEfCoreInbox(o =>
    {
        o.ConnectionString = builder.Configuration.GetConnectionString("Default")!;
    }));
```

The Inbox filter runs before your consumer. It checks if a message with the same `MessageId` has already been processed. If so, the message is silently acknowledged without invoking the consumer.
