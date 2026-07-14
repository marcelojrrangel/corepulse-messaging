# E4-01: IFilter<TContext> e Pipeline Builder

**Como** arquiteto (Ricardo) **quero** um pipeline unificado baseado em `IFilter<TContext>` com `next` explícito (decorator-like) e `IPipelineConfigurator` fluente **para** compor cross-cutting (telemetry, outbox, retry, inbox) de forma ordenada e testável (ADR-002).

- **Épico pai:** E4 — Pipeline de Middleware e Filtros
- **Pontos:** 8
- **Prioridade:** Must
- **depends_on:** E1-04, E2-01

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Pipeline de filtros composável
  Como um arquiteto
  Quero filtros composáveis com ordem explícita
  Para que cross-cutting seja testável e AOT-friendly

  Scenario: Filtros executam na ordem declarada
    Given um pipeline configurado UseA().UseB().UseC()
    When o pipeline é invocado para um contexto
    Then a ordem de execução observada é A.B.C.C.B.A
    E cada filtro chama next.Send() exatamente uma vez

  Scenario: Filtro pode short-circuit sem chamar next
    Given um filtro UseInbox que detecta duplicata
    When o contexto já foi handled
    Then o filtro retorna sem chamar next
    E filtros seguintes não executam

  Scenario: Ordem default do pipeline de publish
    Given um pipeline de publish com defaults
    When Publish é invocado
    Then a ordem é Telemetry → Outbox → Retry → ConcurrencyLimit → TransportPublish
    E TransportPublish é leaf filter (não chama next)

  Scenario: Ordem default do pipeline de consume
    Given um pipeline de consume com defaults
    When Consume é invocado
    Then a ordem é Telemetry → Inbox → ConcurrencyLimit → Retry → Redelivery → CircuitBreaker → Consumer

  Scenario: Builder fluente aceita configuração custom
    Given um builder ConfigurePipeline(p => p.UseRetry(r => r.Exponential(50, 5s).MaxAttempts(5))))
    When o pipeline é construído
    Then o RetryFilter é registrado com política exponencial
    E MaxAttempts=5

  Scenario: Filtros resolvidos via DI keyed por contexto
    Given registros IPublishFilter e IConsumeFilter em DI
    When o dispatcher cria o pipeline
    Then cada filtro é resolvido por DI (Transient por default)
    E ordem é derivada do configurador
```

## Tasks técnicas

- [ ] Criar projeto `src/CorePulse.Core` (net10.0; net8.0)
- [ ] Declarar `IFilter<in TContext> where TContext : IContextBase` com `Send(TContext, IFilter<TContext> next, CancellationToken)`
- [ ] Declarar `IPublishFilter`, `IConsumeFilter`, `ISendFilter` (marker)
- [ ] Implementar `Pipeline<TContext>` que encadeia filtros via `IFilter<T>` decorator
- [ ] Implementar `IPipelineConfigurator` com DSL `Use<T>()`, `UseTelemetry()`, `UseRetry(...)`, etc.
- [ ] Implementar `IFilterRegistry` (mapeamento tipo-contexto → fila ordenada)
- [ ] Implementar `IMessageBusBuilder.ConfigurePipeline(Action<IPipelineConfigurator>)`
- [ ] Implementar `TransportPublishFilter`/`ConsumerFilter` leaf (não chama next)
- [ ] Definir ordem default em `DefaultPipelineFactory`
- [ ] Testes unitários cobrindo ordem, short-circuit, builder fluente

## Definition of Done

- [ ] Sem reflexão em caminho de execução (AOT-friendly)
- [ ] Ordem default documentada em xmldoc e architecture.md
- [ ] Cobertura ≥ 90%
- [ ] ADR-002 referenciado no xmldoc
- [ ] CHANGELOG atualizado