# Index — Stories CorePulse v1.0

Total: **27 histórias** BDD-executáveis, derivadas de `docs/prd.md` e `docs/architecture.md`.

## Por épico

| Épico | Histórias | Pontos (soma) |
|-------|-----------|---------------|
| E1 — Abstrações Core | 4 (E1-01..E1-04) | 16 |
| E2 — Transporte RabbitMQ | 4 (E2-01..E2-04) | 26 |
| E3 — Transporte InMemory | 1 (E3-01) | 8 |
| E4 — Pipeline e Filtros | 4 (E4-01..E4-04) | 26 |
| E5 — Outbox | 4 (E5-01..E5-04) | 26 |
| E6 — Inbox/Idempotência | 2 (E6-01..E6-02) | 10 |
| E7 — OpenTelemetry | 3 (E7-01..E7-03) | 16 |
| E8 — CLI | 1 (E8-01) | 13 |
| E9 — Dashboard Blazor | 2 (E9-01..E9-02) | 16 |
| E10 — Docs/Samples | 2 (E10-01..E10-02) | 16 |
| **TOTAL** | **27** | **173 pts** |

## Prioridades (MoSCoW)

- **Must:** 22 histórias (todos E1, E2, E3, E4-01..03, E5-01/02/04, E6-01/02, E7-01/02, E8-01, E10-01/02)
- **Should:** 5 histórias (E4-04, E5-03, E7-03, E9-01, E9-02)
- **Could/Won't:** nenhum (no MVP)

## Mapa de Dependências (topológico)

```
E1-01 ──► E1-02 ──► E1-04 ──┬──► E1-03
                            ├──► E2-01 ──► E2-02 ──► E2-03 ──► E2-04
                            ├──► E3-01                  │
                            ├──► E4-01 (deps E1-04, E2-01) ──► E4-02 ──► E4-03 (deps E2-04) ──► E4-04
                            └──► E5-01 ──► E5-02 ──► E5-04 ──► (E5-03 should)
                                     └────► E6-01 ──► E6-02 (deps E6-01)

E7-01 (deps E4-01, E5-04) ► E7-02 ► E7-03
E8-01 (deps E5-04, E6-02, E7-03)
E9-01 (deps E7-03) ► E9-02 (deps E9-01, E7-02, E5-04)
E10-01 (deps E5-04, E6-02, E7-02, E2-04)
E10-02 (deps E10-01, E8-01, E9-02)
```

## Sugestão de ordem de implementação (Top 10 — caminho crítico MST)

| Ordem | Story | Pontos | Justificativa |
|-------|-------|--------|---------------|
| 1 | E1-01 Abstractions + Primitivas | 3 | Fundação; netstandard2.0; sem deps |
| 2 | E1-02 Contratos de Mensagem | 3 | Records `ICommand`/`IEvent` edifícios sobre E1-01 |
| 3 | E1-04 Contexts + Capabilities | 5 | Base para todo filtro e transporte |
| 4 | E1-03 IMessageBus + IConsumer | 5 | Fecha E1; contratos de uso final |
| 5 | E2-01 ITransport SPI | 5 | Ports que habilitam RabbitMQ + InMemory |
| 6 | E3-01 InMemory Transport | 8 | Crítico para testes determinísticos a partir daqui |
| 7 | E4-01 IFilter + Pipeline Builder | 8 | Cross-cutting backbone de publish/consume |
| 8 | E4-02 Retry Filter | 5 | Primeiro filtro real; valida pipeline; BDD-first |
| 9 | E2-02 RabbitMQ Producer + Topologia | 8 | Transporte produção; integra E2-01 |
| 10 | E2-03 RabbitMQ Consumer | 8 | Faz E2 funcional end-to-end |

**Próximas 5 (11-15):** E5-01 → E5-02 → E6-01 → E6-02 → E5-04 (-fechando Transactional Outbox + Inbox + Dispatcher).

**Próximas 5 (16-20):** E2-04 → E4-03 → E7-01 → E7-02 → E4-04 ou E7-03 (Should).

**Finais (21-27):** E5-03 (Should) → E8-01 CLI → E9-01 → E9-02 → E10-01 → E10-02 → release v1.0.

## Notas para execução

- Cada história **independente testável** + **atomicamente committável** (PR único por story).
- QA (`@aiox-qa`) deve ser **diferente** do dev executor (`@aiox-dev`) — gate de qualidade.
- AIOX `*gate` valida cobertura ≥80% e BDD specs verdes antes de merge.
- Stories Should podem ser paralelizadas a partir do Sprint 8 sem bloquear v1.0.
- `devStoryLocation: docs/stories` conforme `.aiox-core/core-config.yaml`.

---

Gerado por **🌊 River (AIOX Scrum Master)** — 2026-07-14