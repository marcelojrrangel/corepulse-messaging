# E9-01: MapCorePulseDashboard + DI Extension (infra)

**Como** arquiteto (Ricardo) **quero** uma RCL Blazor Server `CorePulse.Dashboard` ativável via `AddCorePulseDashboard()` + `MapCorePulseDashboard("/corepulse")` no host ASP.NET Core **para** que times embarquem observabilidade visual sem SPA externa (ADR-008).

- **Épico pai:** E9 — Dashboard Blazor Server Embarcado
- **Pontos:** 8
- **Prioridade:** Should
- **depends_on:** E7-03

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Dashboard Blazor embarcado (infra)
  Como um arquiteto
  Quero AddCorePulseDashboard e MapCorePulseDashboard
  Para que UI de observabilidade viva no host ASP.NET Core

  Scenario: AddCorePulseDashboard registra serviços Blazor
    Given um app ASP.NET Core com AddCorePulse
    When `services.AddCorePulseDashboard()` é invocado
    Then serviços IMetricsCollector, IOutboxInspector, IDlqInspector são registrados
    E AddRazorComponents + AddServerSideBlazor são chamados

  Scenario: MapCorePulseDashboard expõe rota "/corepulse"
    Given um app com AddCorePulseDashboard middleware configurado
    When `app.MapCorePulseDashboard("/corepulse")` é invocado
    Then GET /corepulse retorna 200 com HTML do Blazor
    E assets estáticos (CSS/JS) carregam
    E SignalR hub /corepulse/_blazor conectado

  Scenario: Auth desativada por default com override hook
    Given Dashboard sem configuração explicita
    When o endpoint /corepulse é acessado
    Then é acessível sem login (default)
    E RequireAuthentication=false default
    E setting Dashboard:RequireAuthentication=true requer auth ASP.NET Core

  Scenario: Componente principal renderiza layout responsivo
    Given dashboard carregado
    When navegador acessa /corepulse
    Then layout com sidebar (timeline/outbox/dlq/metrics)renderiza
    E tema claro/escuro auto-detect prefer-color-scheme
    E works em mobile (responsive breakpoints)

  Scenario: Dashboard opt-in não polui pipeline ASP.NET Core
    Given um app sem AddCorePulseDashboard
    When o mesmo app roda
    Then nenhuma rota /corepulse exposta
    E nenhum serviço IMetricsCollector registrado
    E overhead zero
```

## Tasks técnicas

- [ ] Criar projeto `src/CorePulse.Dashboard` (net10.0) como Razor Class Library (RCL)
- [ ] Implementar `AddCorePulseDashboard(this IServiceCollection, Action<DashboardOptions>)`
- [ ] Implementar `MapCorePulseDashboard(this WebApplication, string path="/corepulse")`
- [ ] Registrar `IMetricsCollector`, `IOutboxInspector`, `IDlqInspector` interfaces (default impl lê telemetry/outbox)
- [ ] Layout `App.razor` + `MainLayout.razor` com sidebar
- [ ] Componente root que renderiza Home.razor
- [ ] Endpoint estáticos via `MapStaticAssets` ou `UseStaticFiles` embarcados
- [ ] Configurar Blazor Server (AddRazorComponents().AddInteractiveServer)
- [ ] Auth hook: opcional `[Authorize]` se `DashboardOptions.RequireAuthentication=true`
- [ ] Tema claro/escuro CSS via `prefers-color-scheme`
- [ ] Testes com `WebApplicationFactory<Program>` verificando endpoint 200

## Definition of Done

- [ ] `MapCorePulseDashboard` expõe /corepulse com status 200
- [ ] Assets estáticos carregam em `dotnet run`
- [ ] Auth opt-in via Options valida
- [ ] Sem dor de configure quando dashboard não adicionado
- [ ] Cobertura ≥ 80%
- [ ] ADR-008 referenciado
- [ ] CHANGELOG atualizado