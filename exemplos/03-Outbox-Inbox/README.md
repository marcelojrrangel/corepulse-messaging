# 03 — Outbox + Inbox Pattern

Demonstra o padrão **Transactional Outbox** com **Inbox** (exactly-once) usando Postgres + EF Core + RabbitMQ.

## O que este exemplo mostra

| Recurso | Como |
|---------|------|
| **Outbox Pattern** | `AddEfCoreOutbox()` — mensagens persistidas no Postgres antes do commit |
| **Outbox Dispatcher** | BackgroundService que lê o outbox e publica no RabbitMQ |
| **Inbox Pattern** | `AddEfCoreInbox()` — dedup exactly-once no consumer |
| **Auto-create schema** | `EnsureCreatedAsync()` na inicialização |
| **Dashboard** | Métricas + outbox backlog em tempo real |

## Como testar

```bash
# Subir tudo (app + RabbitMQ + Postgres)
docker compose -f exemplos/03-Outbox-Inbox/docker-compose.yml up -d

# Enviar pedido (passa pelo outbox → dispatcher → RabbitMQ → consumer)
curl -X POST http://localhost:8080/orders \
  -H "Content-Type: application/json" \
  -d '{"orderId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","customerName":"John Doe","total":99.99}'

# Ver logs
docker compose -f exemplos/03-Outbox-Inbox/docker-compose.yml logs app --tail 20

# Dashboard
open http://localhost:8080/corepulse

# Health
curl http://localhost:8080/health
```

## Fluxo

```
POST /orders → MessageBus.Publish → Outbox (Postgres) → Dispatcher → RabbitMQ → Consumer → Inbox dedup → OrderCreatedConsumer
```

### Por que Outbox?

Sem outbox, se o `Publish` falhar após o commit do banco, a mensagem é perdida.
Com outbox, a mensagem é persistida na mesma transação do banco — se a publicação falhar, o dispatcher re-tenta.

### Por que Inbox?

Sem inbox, se o consumer processar mas o ACK falhar, a mensagem é re-entregue e processada duplicada.
Com inbox, cada mensagem é processada exatamente uma vez — dedup via `MessageId + Endpoint`.