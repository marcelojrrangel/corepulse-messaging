# CorePulse.Abstractions

Abstrações de mensageria CorePulse — primitivas estáveis consumíveis por qualquer .NET (`netstandard2.0`).

- `MessageId` / `CorrelationId` — readonly structs fortemente tipadas
- `Headers` — wrapper imutável sobre cabeçalhos de mensagem
- `Message` / `ICommand` / `IEvent` / `IRequest<TReply>` — contratos base
- `IMessageBus` — porta principal de publicação/consume
- `IConsumer<T>` — consumidor RPC-style
- `ITransportCapabilities` — capacidades declaradas pelo provedor de transporte

Sem dependências além de BCL + `Microsoft.Bcl.AsyncInterfaces`.