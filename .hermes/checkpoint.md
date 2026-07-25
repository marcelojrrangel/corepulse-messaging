# CorePulse — Checkpoint 2026-07-21

## Concluído
- **24/24 histórias** (E1-E10) implementadas
- **7 PRs mergedos** (#1 a #7)
- Testes flaky corrigidos (CollectionDefinition)
- RabbitMQ com Docker funcional (Rancher Desktop)
- Release v0.1.0 (tag + GitHub Release)
- Time de revisão: 5 relatórios de auditoria
- Exemplos P0: HelloWorld corrigido + 02-HelloWorld-RabbitMQ
- ADR-005: OTel separado do Core (PR #6)
- OutboxDispatcher AOT-friendly (PR #7)
- IProducer.PublishRawAsync em todos os transportes

## Pendente (7 itens)
| # | Item | Esforço | Branch |
|---|------|---------|--------|
| 3 | Exemplo 03-Outbox-Inbox (Postgres+EFCore) | ~5h | feature/exemplo-outbox-inbox |
| 4 | Exemplo 04-Resiliencia (Retry, CB, DLQ) | ~4h | feature/exemplo-resiliencia |
| 5 | Exemplo 05-Telemetria (Jaeger+CLI+Dashboard) | ~3h | feature/exemplo-telemetria |
| 6 | Azure SB connection string hardcoded | ~1h | fix/azure-sb-connection-string |
| 7 | Dashboard sem auth | ~2h | fix/dashboard-auth |
| 8 | CI com Docker (RabbitMQ tests) | ~2h | ci/docker-tests |
| 9 | Exemplos P2 (Request/Reply, AOT) | ~6h | feature/exemplos-p2 |

## Workflow
branch → commit → push → `gh pr create` → `gh pr merge --squash --delete-branch`

## Ambiente
- .NET 10 SDK
- Rancher Desktop (Docker disponível)
- Remote: https://github.com/marcelojrrangel/corepulse-messaging
- Build: 0 warnings, 0 errors
- Testes: 139 unit + 4 RabbitMQ Docker = 143 total
