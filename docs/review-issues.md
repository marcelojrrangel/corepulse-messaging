# Revisão Total do Projeto — Issues

## P0 — Bloqueantes

| # | Área | Issue | Local | Proposta |
|---|------|-------|-------|----------|
| 1 | Código | `ConsumerHost` usa reflection intensa (6x MakeGeneric) | `ConsumerHost.cs:135-174` | Extrair `ConsumerInvoker<T>` não-genérico, cache por type |
| 2 | Código | `OutboxDispatcher.PublishContextImpl.SetHeader` ainda é no-op | `OutboxDispatcher.cs:59` | Implementar igual aos outros contextos |
| 3 | Testes | Kafka tests dependem de Docker mas não têm skip automático | `KafkaTransportSpecs.cs` | Adicionar `SkipUnlessDockerRunning` |

## P1 — Importantes

| # | Área | Issue | Local | Proposta |
|---|------|-------|-------|----------|
| 4 | Código | `InMemoryTransport.NackAsync` reenfileira mas não há verificação de entrega duplicada | `InMemoryTransport.cs:173-184` | Adicionar dedup check no DeliverOnce |
| 5 | Docs | 6 projetos sem README.md | `Dashboard`, `Kafka`, `RabbitMQ`, `EFCore`, `Marten`, `CLI` | Criar READMEs mínimos |
| 6 | Código | `MessageBus.cs` com 244 linhas — acumula Publish, Send, contextos internos | `MessageBus.cs` | Extrair Publish/SendContext para arquivos separados |
| 7 | Testes | Nenhum teste para Dashboard ou CLI | `tests/` | Adicionar smoke tests |

## P2 — Melhorias

| # | Área | Issue | Local | Proposta |
|---|------|-------|-------|----------|
| 8 | Perf | `ConsumerHost.Deserialize` aloca `List<byte>` desnecessário | `ConsumerHost.cs:122` | Usar `byte[]` direto ou span |
| 9 | Código | `ITransport.CreateProducerAsync` cria producer toda vez (RabbitMQ/Kafka) | `RabbitMqTransport.cs:69`, `KafkaTransport.cs:63` | Cache singleton igual InMemory |
| 10 | Testes | Cobertura desigual — Pipeline tem 5 arquivos, Kafka tem 1 | `tests/` | Adicionar testes unitários para Kafka sem Docker |
