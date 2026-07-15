# Retry & DLQ

## Política de Retry

Configure o comportamento de retry para falhas transientes:

```csharp
var policy = new RetryPolicyBuilder(RetryMode.Exponential, TimeSpan.FromMilliseconds(100))
    .WithMaxAttempts(5)
    .Build();
```

## Dead Letter Queue

Quando uma mensagem excede as tentativas de retry ou lança uma exceção não-transiente, ela é roteada para a Dead Letter Queue.
