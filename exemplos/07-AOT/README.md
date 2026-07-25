# 07 — Native AOT

Demonstra publicação **Native AOT** com CorePulse + InMemory transport.

## O que este exemplo mostra

| Recurso | Como |
|---------|------|
| **PublishAot** | `<PublishAot>true</PublishAot>` no .csproj |
| **InvariantGlobalization** | Sem dependência de locale |
| **InMemory transport** | Zero dependências externas (ideal para AOT) |
| **OutboxDispatcher** | Usa `PublishRawAsync` (AOT-friendly, sem reflection) |

## Como testar

```bash
# Build normal (debug)
dotnet run --project exemplos/07-AOT

# Publicar como AOT nativo
dotnet publish exemplos/07-AOT -c Release -r win-x64

# Executar o binário nativo
./exemplos/07-AOT/bin/Release/net10.0/win-x64/publish/07-AOT.exe

# Enviar pedido
curl -X POST http://localhost:8080/orders \
  -H "Content-Type: application/json" \
  -d '{"orderId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","customerName":"John Doe","total":99.99}'
```

## Por que AOT?

- **Startup rápido**: sem JIT, sem warm-up
- **Menor memória**: sem runtime CLR completo
- **Container menor**: imagem final sem SDK
- **OutboxDispatcher seguro**: `PublishRawAsync` não usa reflection