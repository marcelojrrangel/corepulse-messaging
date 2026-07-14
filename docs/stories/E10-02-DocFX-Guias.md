# E10-02: DocFX + Guias (Quickstart, Transports, Outbox, OTel, Migration MassTransit)

**Como** dev plena (Marina) e migrante do MassTransit (Ricardo) **quero** documentação PT/EN em DocFX cobrindo quickstart, transports, outbox/inbox, OTel e migration guide MassTransit→CorePulse **para** adotar o framework em <30 min sem chamar especialista.

- **Épico pai:** E10 — Documentação + Samples + Hello World Docker
- **Pontos:** 8
- **Prioridade:** Must
- **depends_on:** E10-01, E8-01, E9-02

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Documentação DocFX
  Como uma dev consumidora
  Quero docs PT/EN com quickstart e migration guide
  Para adotar CorePulse em menos de 30 minutos

  Scenario: Quickstart PT copy-e-cola funciona
    Given um dev com .NET 10 SDK
    When segue o Quickstart em PT
    Then em <=10min tem um app publicando e consumindo
    E sem rodar `docker` (InMemory first)
    E em <30min tem RabbitMQ+Postgres rodando via docker-compose

  Scenario: Guias por feature cobrem todo o framework
    Given a estrutura de docs
    When cada guia é inspecionado
    Then há guias: Quickstart, Transports (RabbitMQ, InMemory), Outbox (EFCore/Marten), Inbox, Telemetry, Retry/RetryPolicy, DLQ, CLI, Dashboard

  Scenario: Migration guide MassTransit→CorePulse mapeia feature-by-feature
    Given o apêndice B da architecture (mapeamento)
    When o migration guide é gerado
    Then tem seções por feature (Publish, Send, RequestClient, Retry, Outbox, DLX, ReceiveEndpoint, Host lifecycle)
    E cada seção tem código MassTransit vs CorePulse lado-a-lado
    E não há gaps identificados pelo checker CI

  Scenario: Docs PT e EN sincronizadas
    Given um arquivo docs/pt/quickstart.md e docs/en/quickstart.md
    When ambos são versionados juntos
    Then frontmatter declare o idioma
    E CI valida que não há links quebrados em ambos
    E sem "TODO traduzir" em estado committed

  Scenario: Quickstart testado em CI (não docs que quebram)
    Given o comando quickstart copy-e-cola do README
    When CI o executa em job `docs-quickstart`
    Then ele passa (não pode ter commands obsoletas)
    E falha a pipeline se quebrar

  Scenario: DocFX build publicável em GitHub Pages
    Given docs/ com docfx.json
    When `docfx build` é rodado
    Then HTML gerado sem warnings críticos
    E deploy GitHub Pages em gh-pages branch via Actions

  Scenario: Logs/mensagens de erro do CorePulse em EN
    Given o código do framework
    When mensagens de exceção/log são auditadas
    Then todas em EN (não PT) para consistência (NFR-17)
    E docs traduzidas separadas (PT/EN)
```

## Tasks técnicas

- [ ] Criar estrutura `docs/` com `docfx.json` e `_include/` (PT/EN)
- [ ] Escrever Quickstart PT + EN (caminho InMemory + docker)
- [ ] Escrever Guides: Transports/Outbox/Inbox/Telemetry/Retry/DLQ/CLI/Dashboard
- [ ] Escrever Migration Guide MassTransit→CorePulse com tabela feature-by-feature + código
- [ ] Mu〈ti-idioma via frontmatter (`lang: pt-br` ou `lang: en-us`)
- [ ] GitHub Action `docs.yml` roda `docfx build` + quickstart smoke
- [ ] Deploy docs em GitHub Pages (gh-pages branch)
- [ ] Checker de links quebrados (docfx lint + custom validation)
- [ ] Validar NFR-17: mensagens de log/exception auditadas em EN
- [ ] README raiz com quickstart testado em CI

## Definition of Done

- [ ] DocFX build sem warnings críticos
- [ ] Quickstart command tested in CI
- [ ] Migration guide aprovação por reviewer (PO/architect)
- [ ] PT + EN sem TODOs pendentes
- [ ] GitHub Pages deployable
- [ ] NFR-17 atendido (erro/log em EN)
- [ ] CHANGELOG atualizado