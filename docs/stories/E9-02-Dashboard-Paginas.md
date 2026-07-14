# E9-02: Páginas Dashboard (Timeline, Outbox Backlog, DLQ, Métricas, Search)

**Como** SRE (Felipe) **quero** páginas no dashboard Blazor mostrando timeline por MessageId/CorrelationId, backlog de outbox/DLQ, métricas live (P95, throughput, retry count) e busca multi-critério **para** diagnosticar produção visualmente sem sair do app.

- **Épico pai:** E9 — Dashboard Blazor Server Embarcado
- **Pontos:** 8
- **Prioridade:** Should
- **depends_on:** E9-01, E7-02, E5-04

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Páginas do dashboard
  Como um SRE
  Quero timeline, outbox backlog, DLQ, métricas e search
  Para diagnosticar produção sem ferramenta externa

  Scenario: Timeline por CorrelationId mostra todos spans
    Given um trace com CorrelationId "X" e 5 mensagens
    When SRE busca "X" na página timeline
    Then 5 cards de spans são exibidos ordenados por timestamp
    E cada card mostra operation.type, endpoint, status, duração
    E clicking abre trace completo redirecionando ao Jaeger

  Scenario: Search por MessageId localiza entrega atual
    Given uma mensagem "msg-42" entregue há 2 min
    When busca "msg-42" é submetida
    Then card mostra Publish + Receive + Process + Settle
    E inbox-hit flag visível se aplicável
    E endpoint linkável

  Scenario: Outbox backlog atualiza via SignalR em realtime
    Given backlog inicial = 100
    When 30 mensagens são dispatchadas
    Then página atualiza via SignalR sem refresh
    E contador mostra 70
    E sparkline em SVG atualiza progressão

  Scenario: DLQ view lista mensagens com retry-attempts e last_error
    Given 5 mensagens em DLQ "{queue}_error"
    When DLQ page é aberta
    Then tabela com id, endpoint, attempt_count, last_error, enqueued_at
    E botão "Replay" em cada row
    E Replay invoca `outbox replay <id>` equivalente

  Scenario: Métricas live exibem P95 throughput
    Given app com ~100 msg/s por 60s
    When metrics page é aberta
    Then cards mostram messaging.produced.count, messaging.duration P95, messaging.dlq.count
    E gráfico SVG sparkline dos últimos 60s
    E atualiza a cada 1s via SignalR

  Scenario: Filtros por tenant em timeline
    Given mensagens com header x-tenant="acme" e "globex"
    When filter tenant=acme é aplicado
    Then apenas spans com tenant.id="acme" aparecem
    E contadores recalculam

  Scenario: Acessível sem JavaScript crawlers (server-side render)
    Given um cliente HTTP simples
    When GET /corepulse/outbox é feito
    Then HTML server-rendered sem JS necessário
    E dados principais visíveis
    E SignalR é progressive enhancement
```

## Tasks técnicas

- [ ] Implementar `Timeline.razor` com search input (MessageId/CorrelationId)
- [ ] Implementar `OutboxBacklog.razor` com SignalR stream de `cp.outbox.backlog`
- [ ] Implementar `Dlq.razor` com `IOutboxInspector.ListDeadAsync` + botão Replay (chama IOutboxInspector.Replay)
- [ ] Implementar `Metrics.razor` com cards + sparkline SVG lendo `IMetricsCollector`
- [ ] Implementar `IMetricsCollector` (delegates para MeterListener interno)
- [ ] Implementar `IOutboxInspector` (list pending, list dead, replay)
- [ ] Implementar `HubCorePulseMetrics : Hub` para push realtime
- [ ] Implementar filter por tenant e endpoint
- [ ] Todos componentes server-rendered (Static SSR) com Progressive SignalR enhancement
- [ ] Testes Blazor via `bUnit`

## Definition of Done

- [ ] Timeline renderiza traces completos (publish→receive→process→settle)
- [ ] SignalR realtime atualiza backlog + métricas
- [ ] Replay invoca o mesmo path que CLI
- [ ] Acessível (aria labels, contraste)
- [ ] Cobertura ≥ 80%
- [ ] CHANGELOG atualizado