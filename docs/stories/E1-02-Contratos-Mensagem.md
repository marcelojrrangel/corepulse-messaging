# E1-02: Contratos de Mensagem (ICommand, IEvent, IRequest, IReply)

**Como** dev plena consumidora (Marina) **quero** contratos de mensagem como records C# para `ICommand`, `IEvent`, `IRequest<TReply>` e `IReply` **para** declarar minhas mensagens em poucas linhas e herdar automaticamente o envelope base (`Message`).

- **Épico pai:** E1 — Abstrações Core
- **Pontos:** 3
- **Prioridade:** Must
- **depends_on:** E1-01

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Contratos de mensagem tipados
  Como uma dev consumidora do framework
  Quero contratos baseados em interfaces marker e Message
  Para que cada tipo de mensagem tenha semântica clara (comando vs evento vs request)

  Scenario: Comando implementa ICommand e herda Message
    Given um record CreateOrder : ICommand
    When uma instância é criada com payload {"orderId":"42"}
    Then ela deve ser atribuível a ICommand
    And deve herdar Message com MessageId automaticamente atribuído
    And Headers不得 estar vazios (inicializam vazio mas não nulo)

  Scenario: Event implementa IEvent e é serializável
    Given um record OrderCreated : IEvent com propriedades simples
    When serializado em JSON via System.Text.Json
    Then o resultado deve conter todas as propriedades públicas
    And a desserialização deve restaurar um objeto equivalente

  Scenario: Request tipa Reply e garante reply herdado de IReply
    Given um record CheckInventory : IRequest<InventoryReply>
    When uma resposta InventoryReply : IReply é criada
    Then InventoryReply deve ser atribuível a IReply
    And deve herdar Headers propagáveis do request

  Scenario: Message expõe timestamp de criação
    Given um novo record OrderShipped : IEvent
    When construído sem argumentos explícitos
    Then CreatedAt deve ser DateTimeOffset.UtcNow (com tolerância de 1s)
    And SourceId deve ser null quando não setado explicitamente

  Scenario: Marker interfaces exigem propriedades imutáveis via record
    Given o contrato ICommand como interface marker sem membros
    When uma classe (não record) implementa ICommand
    Then deve compilar (interface marker não exige record)
    And por convenção samples usam records (guideline em docs)
```

## Tasks técnicas

- [ ] Criar `Message` (abstract class) com `MessageId`, `CorrelationId`, `Headers`, `CreatedAt`, `SourceId` setáveis via init
- [ ] Definir marker interfaces vazias: `ICommand`, `IEvent`, `IReply`
- [ ] Definir `IRequest<TReply> where TReply : IReply`
- [ ] Garantir que `Message` inicializa `Headers = Headers.Empty` por default (nunca null)
- [ ] Adicionar `[JsonDerivedType]` ou `[JsonPolymorphic]` em `Message` quando suportado (condicional ao TFM)
- [ ] Adicionar factory estática `Message.Factory.NewId<T>()` para gerar MessageId consistente
- [ ] Documentar guideline "use records" em xmldoc dos contratos
- [ ] Escrever testes unitários cobrindo os 5 cenários (incluindo roundtrip System.Text.Json)

## Definition of Done

- [ ] Compila em netstandard2.0 + net8.0 + net10.0 (multi-target test project)
- [ ] Cobertura ≥ 90%
- [ ] Sem reflection em caminho quente (compat ATO preliminar)
- [ ] xmldoc XML em cada tipo público
- [ ] CHANGELOG atualizado