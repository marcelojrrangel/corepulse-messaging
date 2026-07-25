# 06 — Request/Reply Pattern

Demonstra o padrão **Request/Reply** com RabbitMQ.

## O que este exemplo mostra

| Recurso | Como |
|---------|------|
| **ICommand** | Mensagem `GetOrderPrice` implementa `ICommand` |
| **Bus.Send** | Envia comando (não evento) com `IMessageBus.Send` |
| **Consumer** | `GetOrderPriceConsumer` processa o comando |

## Como testar

```bash
docker compose -f exemplos/06-RequestReply/docker-compose.yml up -d

# Enviar request
curl -X POST http://localhost:8080/orders/price/aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee

# Ver logs
docker compose -f exemplos/06-RequestReply/docker-compose.yml logs app --tail 10
```

## Fluxo

```
POST /orders/price/{id} → MessageBus.Send (ICommand) → RabbitMQ → Consumer → processa
```