# 04 — Resiliência (Retry, CircuitBreaker, DLQ)

Demonstra **Retry com backoff exponencial**, **CircuitBreaker** e **DLQ** (Dead Letter Queue).

## O que este exemplo mostra

| Recurso | Configuração |
|---------|-------------|
| **RetryFilter** | Exponencial: 200ms → 400ms → 800ms, max 3 tentativas, jitter 20% |
| **CircuitBreaker** | Threshold: 5 falhas, Cooldown: 15s |
| **DLQ/DLX** | Dead letter queue automático via topologia RabbitMQ |
| **Simulação de falha** | `ShouldFail=true` no payload → consumer lança exceção |

## Como testar

```bash
# Subir tudo
docker compose -f exemplos/04-Resiliencia/docker-compose.yml up -d

# Pedido normal (sucesso imediato)
curl -X POST http://localhost:8080/orders \
  -H "Content-Type: application/json" \
  -d '{"orderId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","customerName":"John Doe","total":99.99,"shouldFail":false}'

# Pedido que vai falhar (retry → DLQ)
curl -X POST http://localhost:8080/orders/fail

# Ver logs (retry + DLQ)
docker compose -f exemplos/04-Resiliencia/docker-compose.yml logs app --tail 30

# Dashboard
open http://localhost:8080/corepulse

# Ver DLQ no RabbitMQ Management
open http://localhost:15672 (corepulse / corepulse123)
```

## Fluxo

### Pedido normal
```
POST /orders → Bus.Publish → RabbitMQ → Consumer → sucesso → ACK
```

### Pedido com falha
```
POST /orders/fail → Bus.Publish → RabbitMQ → Consumer → throw
  → RetryFilter: tentativa 1 (200ms delay) → throw
  → RetryFilter: tentativa 2 (400ms delay) → throw
  → RetryFilter: tentativa 3 (800ms delay) → throw
  → Max attempts reached → DLQ → ordem-dead queue
```