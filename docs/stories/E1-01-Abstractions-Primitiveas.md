# E1-01: Pacote CorePulse.Abstractions + Primitivas Base

**Como** arquiteto de mensageria (Ricardo) **quero** um pacote `CorePulse.Abstractions` em `netstandard2.0` com primitivas fortemente tipadas (`MessageId`, `CorrelationId`, `Headers`) **para** estabelecer o polo mais estável do framework, consumível por libs legadas e .NET Framework, sem dependências de implementação.

- **Épico pai:** E1 — Abstrações Core
- **Pontos:** 3
- **Prioridade:** Must
- **depends_on:** (nenhum — fundação)

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Primitivas base de Abstractions
  Como um arquiteto de mensageria
  Quero primitivas fortemente tipadas para identidade e cabeçalhos
  Para que toda mensagem tenha identidade rastreável e headers imutáveis

  Scenario: MessageId gerado respeita valor determinístico quando fornecido
    Given uma entidade de domínio Order com id "ord-42"
    When um MessageId é gerado a partir de "ord-42"
    Then o MessageId resultante deve ser igual em chamadas sucessivas
    And o MessageId deve expor ToString no formato "ord-42"

  Scenario: MessageId aleatório quando fonte não fornecida
    When um MessageId é gerado sem fonte
    Then o valor deve ser único a cada nova geração
    And deve expor um Guid subjacente

  Scenario: CorrelationId propagado quando ausente recebe novo valor
    Given uma operação inicial sem CorrelationId
    When o contexto é criado
    Then um novo CorrelationId é atribuído
    And operações filhas herdam o mesmo CorrelationId

  Scenario: Headers imutáveis aceitam chave reservada traceparent
    Given um conjunto vazio de Headers
    When a chave "traceparent" é atribuída com valor "00-{traceId}-{spanId}-01"
    Then Headers["traceparent"] deve retornar o valor atribuído
    And Headers não deve permitir modificação direta da coleção interna

  Scenario: Headers preserva chaves case-sensitive e duplicadas rejeitadas
    Given um conjunto de Headers com "X-Tenant" = "acme"
    When "x-tenant" (minúsculo) é consultado
    Then deve retornar null (case-sensitive)
    And ao inserir "X-Tenant" novamente deve lançar ArgumentException
```

## Tasks técnicas

- [ ] Criar projeto `src/CorePulse.Abstractions` com `<TargetFrameworks>netstandard2.0</TargetFrameworks>`
- [ ] Adicionar `Microsoft.Bcl.AsyncInterfaces` como dep para netstandard2.0 (polyValuetTask)
- [ ] Implementar `MessageId` como readonly struct com `Guid` + valor opcional string determinístico (hashlivestable)
- [ ] Implementar `CorrelationId` (readonly struct) com gerador default (`Guid.NewGuid()`)
- [ ] Implementar `IMessageIdGenerator` (interface) e `DefaultMessageIdGenerator` em Abstractions
- [ ] Implementar `Headers` como `IReadOnlyDictionary<string, string>` wrapper imutável + builder mutável interno `HeadersBuilder`
- [ ] Definir constantes `HeaderNames` (Traceparent, Tracestate, Baggage, CorrelationId, MessageId, Tenant, PartitionKey)
- [ ] Definir `MessageIdEqualityComparer`, operadores `==`/`!=`, `IEquatable<MessageId>`
- [ ] Configurar `<Nullable>enable</Nullable>`, `<LangVersion>latest</LangVersion>`, `<Deterministic>true</Deterministic>`
- [ ] Criar `tests/CorePulse.UnitTests` com testes xUnit + FluentAssertions cobrindo os 5 cenários
- [ ] Adicionar `.editorconfig` + `Directory.Build.props` (nullable, warnings)
- [ ] Habilitar SourceLink + DeterministicBuild no csproj

## Definition of Done

- [ ] `dotnet build -WarnAsError` verde em netstandard2.0
- [ ] Testes unitários passam (`dotnet test`)
- [ ] Cobertura ≥ 90% no projeto Abstractions (NFR-14 para contratos)
- [ ] Sem dependências além de BCL + `Microsoft.Bcl.AsyncInterfaces`
- [ ] CHANGELOG.md atualizado com seção "Added"
- [ ] Pacote NuGet empacotável (`dotnet pack`) com README + símbolos