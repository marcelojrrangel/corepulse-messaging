# Retry & DLQ

## Retry Policy

Configure retry behavior for transient failures:

```csharp
var policy = new RetryPolicyBuilder(RetryMode.Exponential, TimeSpan.FromMilliseconds(100))
    .WithMaxAttempts(5)
    .WithMaxDelay(TimeSpan.FromSeconds(30))
    .WithJitter(0.1)
    .Build();
```

## Dead Letter Queue

When a message exhausts its retry attempts or throws a non-transient exception, it is routed to the Dead Letter Queue. In RabbitMQ, this creates a `{queue}.dlx` exchange and `{queue}_error` queue automatically.

## Redelivery

Redelivery allows re-processing messages after a delay, useful for handling transient infrastructure failures:

```csharp
var redeliveryPolicy = new RedeliveryPolicy(
    maxRedeliveries: 3,
    delay: TimeSpan.FromSeconds(10));
```
