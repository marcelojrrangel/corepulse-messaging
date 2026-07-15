# HelloWorld Sample

Sample end-to-end CorePulse application with InMemory transport. Runs with zero external dependencies — no database, no message broker, no tracing backend required.

## Status

**✅ Funcional.** O Builder de DI (`AddCorePulse`, `UseInMemoryTransport`, `AddConsumer`) está implementado e o fluxo publish→consume funciona end-to-end via `ConsumerHost` (BackgroundService que faz pump das filas InMemory).

## Estrutura

```
samples/HelloWorld/
├── Program.cs             # API fluent + endpoints /orders, /stats, /test
├── Messages/
│   └── OrderCreated.cs    # Mensagem de exemplo (IEvent)
├── Consumers/
│   └── OrderCreatedConsumer.cs  # Consumer com LoggerMessage pattern
├── Dockerfile             # Multi-stage build para Linux
├── docker-compose.yml     # App + RabbitMQ + Postgres (opcionais)
├── test-evidence.txt      # Log de teste bem-sucedido
└── README.md
```

## Como testar

```bash
# Build + start
docker compose -f samples/HelloWorld/docker-compose.yml up -d app

# Enviar um pedido (202 Accepted = mensagem publicada e consumida)
curl -s -X POST http://localhost:8080/orders \
  -H "Content-Type: application/json" \
  -d '{"orderId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","customerName":"John Doe","total":99.99}'

# Ver logs do consumer
docker compose -f samples/HelloWorld/docker-compose.yml logs app --tail 10

# Ver estatísticas
curl http://localhost:8080/stats

# Enviar lote de 5 mensagens
curl -X POST http://localhost:8080/test
```

Exemplo de saída nos logs:
```
info: CorePulse.Samples.HelloWorld.Consumers.OrderCreatedConsumer[1]
      Order aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee from John Doe for $99.99 received
info: CorePulse.Consumers.ConsumerHost[0]
      ConsumerHost: processed OrderCreated on order-created
```

## Fluxo

```
Client → POST /orders → MessageBus.Publish → InMemoryTransport → ConsumerHost (pump) → OrderCreatedConsumer.Consume
```

Sem dependências externas. O `ConsumerHost` é um `BackgroundService` registrado automaticamente pelo `AddCorePulse`. Para cada `AddConsumer`, ele cria um canal no `ConsumerRegistry`, faz pump da fila e invoca o `IConsumer<T>` via DI.

## docker-compose

O `docker-compose.yml` também inclui RabbitMQ e Postgres para quando o sample for configurado com transporte RabbitMQ + Outbox. Para usar apenas o app com InMemory:

```bash
docker compose -f samples/HelloWorld/docker-compose.yml up -d app
```
