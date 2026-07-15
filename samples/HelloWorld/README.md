# HelloWorld Sample

Sample end-to-end CorePulse application with RabbitMQ + PostgreSQL + Jaeger + Prometheus.

## Status

**⚠️ Aspirational.** O `Program.cs` mostra a API **alvo** do CorePulse (`AddCorePulse`, `UseInMemoryTransport`, `AddConsumer`, etc.), mas o Builder de DI ainda não foi implementado. O sample compila e roda, mas apenas exibe uma mensagem de placeholder.

Para validar o framework hoje, execute os testes unitários:

```
dotnet test tests/CorePulse.UnitTests
```

(117 testes, todos verdes)

## Estrutura

```
samples/HelloWorld/
├── Program.cs             # Código aspiracional (comentado) + placeholder
├── HelloWorld.csproj      # Referencia todos os pacotes CorePulse
├── Dockerfile             # Multi-stage build para Linux
├── docker-compose.yml     # RabbitMQ + Postgres + Jaeger + app
└── README.md
```

## docker-compose

Sobe a stack completa com 4 containers:

| Serviço    | Portas                    | Função                     |
|------------|---------------------------|----------------------------|
| `postgres` | `5432`                    | Banco Outbox/Inbox         |
| `rabbitmq` | `5672` (AMQP), `15672` (HTTP) | Transporte de mensagens |
| `jaeger`   | `16686` (UI), `4317` (gRPC)   | Tracing distribuído    |
| `app`      | `8080`                    | Aplicação CorePulse        |

```bash
docker compose -f samples/HelloWorld/docker-compose.yml up -d
```

## Fluxo esperado (quando o Builder estiver pronto)

```mermaid
sequenceDiagram
    Client->>+app: POST /orders (OrderCreated)
    app->>+postgres: INSERT pedido + cp.outbox_messages (tx)
    app-->>-Client: 202 Accepted
    OutboxDispatcher->>+postgres: SELECT ... SKIP LOCKED
    OutboxDispatcher->>+rabbitmq: BasicPublish OrderCreated
    rabbitmq->>+app: BasicDeliver (consumer)
    app->>+postgres: INSERT cp.inbox_messages
    app->>app: Executa OrderCreatedConsumer
    app-->>jaeger: Span "order-created process"
```

## Como testar

Com a stack rodando:

```bash
# Health check
curl http://localhost:8080/health

# Publicar um pedido
curl -X POST http://localhost:8080/orders \
  -H "Content-Type: application/json" \
  -d '{"orderId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","customerName":"Alice","total":150.00}'

# Ver traces no Jaeger
open http://localhost:16686

# Ver filas no RabbitMQ
open http://localhost:15672  # guest/guest
```

## AOT

O sample está preparado para publicação AOT:

```bash
dotnet publish samples/HelloWorld/HelloWorld.csproj \
  -c Release -r linux-x64 /p:PublishAot=true
```
