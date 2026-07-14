# E7-03: AddCorePulseTelemetry() Extension + IMessageEnricher

**Como** dev plena (Marina) **quero** uma extensão `AddCorePulseTelemetry(Action<TelemetryOptions>)` que configura ActivitySource, métricas e exporters (OTLP, Prometheus) sem sobrescrever SDK existente, e um `IMessageEnricher` para customizar atributos de span **para** plugar observabilidade em 1 linha sem perder configuração anterior.

- **Épico pai:** E7 — OpenTelemetry Nativo
- **Pontos:** 3
- **Prioridade:** Should
- **depends_on:** E7-02

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: AddCorePulseTelemetry e IMessageEnricher
  Como uma dev consumidora
  Quero uma extensão que configure OTel e enriquecedor custom
  Para que eu não precise configurar spans manualmente

  Scenario: AddCorePulseTelemetry registra ActivitySources sem sobrescrever SDK
    Given um host já com TracerProvider de outro componente
    When AddCorePulseTelemetry(t => t.AddOtlpExporter()) é invocado
    Then ActivitySources "CorePulse.Messaging" e "CorePulse.Outbox" são adicionados
    E TracerProvider anterior permanece intacto
    E os spans anteriores continuam sendo emitidos

  Scenario: AddCorePulseTelemetry aceita AddPrometheusExporter com path
    Given um app ASP.NET Core
    When AddCorePulseTelemetry(t => t.AddPrometheusExporter("/metrics")) é invocado
    Then o endpoint /metrics expõe métricas Prometheus
    E AddOtlpExporter e AddPrometheusExporter podem coexistir

  Scenario: IMessageEnricher default adiciona tenant.id e correlation.id
    Given um IPublishContext com header "x-tenant"="acme"
    When o TelemetryFilter invoca o default enricher
    Then o span recebe atributo "tenant.id"="acme"
    E "messaging.correlation.id" presente

  Scenario: IMessageEnricher custom substitui default
    Given um enricher custom que adiciona "deployment.environment"
    When registrado em DI como IMessageEnricher
    Then spans gerados pelo CorePulse contêm "deployment.environment"="prod"
    E o default enricher é substituído (não duplica)

  Scenario: AddCorePulseTelemetry sem exporters emite apenas saída ActivityListener in-process
    Given um host dev/test sem OTLP/Prometheus configurado
    When AddCorePulseTelemetry(_ => {}) é invocado
    Then ActivitySources ainda são registrados
    E testes com ActivityListener podem capturar spans
```

## Tasks técnicas

- [ ] Implementar `TelemetryOptions` (AddOtlpExporter, AddPrometheusExporter, AddConsoleExporter, AddCustom)
- [ ] Implementar `AddCorePulseTelemetry(this IServiceCollection, Action<TelemetryOptions>)`
- [ ] Reusar `TracerProviderBuilder` existente se já em DI (não criar novo provider)
- [ ] Implementar `IMessageEnricher` interface com `Enrich(Activity, IContextBase)`
- [ ] Implementar `DefaultMessageEnricher` (tenant.id, messaging.correlation.id)
- [ ] Permitir override via DI `services.AddSingleton<IMessageEnricher, CustomEnricher>()`
- [ ] Expor `ActivitySource.Names` pública para adotantes registrarem externamente
- [ ] Documentar interoperabilidade com OTel SDK existente (sem duplicação)

## Definition of Done

- [ ] Não há configuração duplicada quando OTel SDK já presente
- [ ] Custom enricher demonstrado em sample
- [ ] Tests validam que ActivitySources cocreativos sobrevivem à extensão
- [ ] CHANGELOG atualizado