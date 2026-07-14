# E8-01: CLI dotnet-corepulse (Spectre.Console + --json)

**Como** DevOps (Felipe) e dev plena (Marina) **quero** uma tool global `dotnet-corepulse` com comandos `info`, `doctor`, `outbox inspect`, `outbox replay`, `metrics`, `new consumer`, `new producer` com saída colorida e modo `--json` scriptável **para** operar e scaffoldar CorePulse via CLI em pipelines CI.

- **Épico pai:** E8 — CLI dotnet-corepulse
- **Pontos:** 13
- **Prioridade:** Must
- **depends_on:** E5-04, E6-02, E7-03

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: CLI dotnet-corepulse
  Como um dev/ops
  Quero uma ferramenta global Spectre.Console com --json
  Para operar CorePulse e scaffoldar via linha de comando

  Scenario: Instalação global via dotnet tool install
    Given um ambiente com .NET 10 SDK
    When `dotnet tool install -g dotnet-corepulse` é executado
    Then `dotnet corepulse info` responde
    E exibe versão e ActivitySources registrados

  Scenario: new consumer gera handler + registro DI
    Given um projeto .NET referenciando CorePulse
    When `dotnet corepulse new consumer OrderCreated --project ./MyApp` é executado
    Then um OrderCreatedConsumer.cs é gerado implementando IConsumer<OrderCreated>
    E o registro AddConsumer<OrderCreatedConsumer>() é adicionado no Program.cs
    E estrutura de pastas segue samples

  Scenario: new producer gera módulo de publicação
    Given um projeto .NET
    When `dotnet corepulse new producer OrderCreated` é executado
    Then OrderCreated.cs (record OrderCreated : IEvent) é gerado
    E um snippet de Publish no README do projeto

  Scenario: doctor valida conexão broker, schema outbox, OTel OTLP
    Given um app CorePulse em execução
    When `dotnet corepulse doctor` é executado
    Then verifica RabbitMQ connection (verde vermelho)
    E verifica schema cp_outbox_messages (verde vermelho)
    E verifica OTLP endpoint reachable (verde vermelho)
    E saída tabular Spectre.Console
    E --json retorna array com {check, status, message}

  Scenario: outbox inspect lista não entregues
    Given 10 rows pending no outbox + 5 dispatched
    When `dotnet corepulse outbox inspect --state pending` é executado
    Then lista 10 rows em tabela Spectre (id, endpoint, created_at, attempts)
    E --json retorna array das 10 rows

  Scenario: outbox replay <id> republica mensagem
    Given uma row state=2 (dead) no outbox
    When `dotnet corepulse outbox replay <id>` é executado
    Then state reseta para 0 e scheduled_for = UtcNow
    E dispatcher retoma e publica
    E saída confirma "Requeued id=...; dispatch=success"
    E --json retorna {replayed=true, dispatched=true}

  Scenario: metrics resume métricas live
    Given um app com OTel habilitado
    When `dotnet corepulse metrics` é executado
    Then exibe tabela com cp.outbox.backlog, messaging.produced.count, messaging.dlq.count
    E --json retorna snapshot em formato serializável

  Scenario: Saída --json em todos comandos
    Given qualquer comando (`info`, `doctor`, `inspect`, `replay`, `metrics`)
    When invocado com flag `--json`
    Then stdout contém JSON válido (parseável por jq)
    E código de saída 0 em sucesso, non-zero em erro
    E mensagens coloridas suprimidas em --json
```

## Tasks técnicas

- [ ] Criar projeto `src/CorePulse.Tools.Cli` (net10.0) como `PackAsTool=true`
- [ ] Adicionar dep `Spectre.Console` 0.49+
- [ ] Implementar command root `dotnet-corepulse` com subcommands via `Spectre.Console.Cli`
- [ ] Implementar `info` (versão, ActivitySources, transports disponíveis)
- [ ] Implementar `doctor` com checks: RabbitMQ ping, schema outbox migrations, OTLP HTTP probe
- [ ] Implementar `outbox inspect` (chama IOutboxInspector injetado/separado por connection string)
- [ ] Implementar `outbox replay <id>` (cancela estado Dead → Pending)
- [ ] Implementar `metrics` (scrapes Prometheus endpoint do app, ou lê IOptions do Telemetry)
- [ ] Implementar `new consumer`/`new producer` (scaffolding usando templates embutidos Roslyn)
- [ ] Suporte a `--json` global (todas commands) usando System.Text.Json
- [ ] Exit codes corretos (0 success, 1 validation, 2 runtime error)
- [ ] Testes unitários para cada command com fake services
- [ ] Testes E2E com app real em container (CI)

## Definition of Done

- [ ] `dotnet tool install` funcional
- [ ] Modo `--json` válido em todos comandos
- [ ] doctor detecta misconfiguration comum (broker caído, schema faltante, OTLP inalcançável)
- [ ] Scaffold `new consumer` testado em projeto vazio
- [ ] Cobertura ≥ 80%
- [ ] README do tool com exemplos copia-e-cola
- [ ] CHANGELOG atualizado