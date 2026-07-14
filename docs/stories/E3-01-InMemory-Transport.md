# E3-01: Transporte InMemory com Clock Virtual e Latência

**Como** QA BDD (Beatriz) **quero** um transporte InMemory puro-gerenciado com `ITestClock` virtual e latência programável **para** escrever testes determinísticos de retry/timeout/redelivery sem `Task.Delay` e sem Docker.

- **Épico pai:** E3 — Transporte InMemory
- **Pontos:** 8
- **Prioridade:** Must
- **depends_on:** E2-01

## Critérios de Aceite (BDD — Reqnroll)

```gherkin
Feature: Transporte InMemory determinístico
  Como uma qa engineer
  Quero um transporte InMemory com clock virtual
  Para que testes de retry/timeout sejam determinísticos

  Scenario: Publish→Consume básico sem latência
    Given um TestHarness com InMemory e latência 0
    When bus.Publish(new OrderCreated()) é chamado
    Then o handler OrderConsumer.Consume é invocado em até 1ms
    E harness.Assert.Consumed<OrderCreated>(within: 1.Seconds()) passa

  Scenario: Latência programável respeitada sem Task.Delay real
    Given um harness com Latency=50ms
    When Publish é chamado
    Then a entrega ocorre em >=50ms de wall clock
    E nenhum Thread.SleepStackTrace aparece no call stack

  Scenario: Clock virtual bloqueia entrega até Advance
    Given um harness com ITestClock travado em t0
    And uma mensagem agendada para t0+10s (redelivery)
    When Advance(TimeSpan.FromSeconds(10)) é invocado
    Then a entrega dispara APENAS neste momento
    E antes do Advance, harness.Assert.Consumed deve falhar com timeout

  Scenario: Concorrência respeita PrefetchCount
    Given um InMemory com PrefetchCount=4 e MaxConcurrentConsumers=2
    When 100 mensagens são publicadas
    Then nunca mais que 4 simultâneas em processamento
    E ordem dentro do endpoint é preservada por partition key

  Scenario: Fault injection força transient 2x depois success
    Given um harness com WithFault<TransientThrower>(typeof(OrderCreated), times: 2)
    When Publish é chamado
    Then o handler falha nas 2 primeiras tentativas
    E a 3ª tentativa (via retry filter) success
    E harness.Assert.Retry(times: 2) passa
    E Assert.NotInDlq<OrderCreated>() passa

  Scenario: InMemory DLQ virtual por endpoint
    Given uma mensagem venen via WithFault(times: 999)
    When o pipeline esgota retry
    Then a mensagem aparece em "order-created_error" (fila virtual)
    E harness.Assert.InDlq<OrderCreated>() passa
```

## Tasks técnicas

- [ ] Criar projeto `src/CorePulse.Transports.InMemory` (net10.0; net8.0)
- [ ] Implementar `InMemoryTransport : ITransport` com `ConcurrentDictionary<string, Channel<DeliveredMessage>>`
- [ ] Implementar `ITestClock` com `AdvanceTo`, `Advance`, `Now` e scheduler interno
- [ ] Implementar `InMemoryOptions` (Latency, EnableFaultInjection, PrefetchCount)
- [ ] Implementar `InMemoryConsumerChannel` com prefetch via `BoundedChannel`
- [ ] Implementar fila virtual DLQ `{endpoint}_error`
- [ ] Criar `CorePulse.Testing.TestHarness` com `WithFault<TThrower>`, `Assert.Consumed/Retry/InDlq/NotInDlq`
- [ ] Implementar `IFaultInjector` interface + `TransientThrower`, `PoisonThrower`
- [ ] Implementar extensão `UseInMemory(Action<InMemoryOptions>)` no builder
- [ ] Substituir todos `Task.Delay` por scheduler do `ITestClock` no projeto
- [ ] Testes BDD Reqnroll em `tests/CorePulse.Specs/InMemory/*`

## Definition of Done

- [ ] Nenhum `Task.Delay` real em caminho quente do InMemory
- [ ] Testes determinísticos (executam em <1s sem flakiness)
- [ ] Cobertura ≥ 90% (transporte critico para testes)
- [ ] Hello World ALT (sem RabbitMQ) demonstra o uso
- [ ] Documentar padrão de uso em README do Testing
- [ ] CHANGELOG atualizado