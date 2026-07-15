# Plano de Evolução — CorePulse Framework

**Autor:** Morgan (AIOX Product Manager)
**Data:** 2026-07-15
**Status:** Draft v1.0
**Baseado em:** Análise de codebase (132 testes passando, publish→consume funcional em InMemory, builder DI operacional)

---

## Roadmap Visual

```
v0.1-atual                  v0.2                         v0.3                         v1.0-rc
────────────────────   ────────────────────   ─────────────────────   ─────────────────────
│ Fluxo base         │   │ Outbox integrado  │   │ Pipeline maduro   │   │ Prod ready        │
│ Publish→Consume    │──>│ no pipeline       │──>│ Redelivery c/     │──>│ OTel fixo         │
│ 132 testes verdes  │   │ Serializer        │   │   backoff + DLG   │   │ Dashboard + CLI   │
│ DI builder ok      │   │   extensível      │   │ Timeout de        │   │   reais           │
│ InMemory transport │   │   (ISerializer)   │   │   processamento   │   │ End-to-end        │
└────────────────────┘   └───────────────────┘   └────────────────────┘   └────────────────────┘
       ↑                        ↑                        ↑                        ↑
  sprint atual            sprint 1-2              sprint 3-4              sprint 5-6
```

---

## Sumário das Fases

| Fase | Nome | Esforço | Depende de | Riscos |
|------|------|---------|------------|--------|
| **1** | Outbox no pipeline | **Alto** | — | Quebra de contrato do dispatcher; concorrência com dispatcher existente |
| **2** | Serializer formal (ISerializer) | **Baixo** | — | Mudança em produtores/consumidores existentes; testes de contrato |
| **3** | Redelivery/ACK avançado | **Alto** | Fase 2 | Pipeline wiring complexo; timeout vs. health check |
| **4** | OTel compatível .NET 10 | **Médio** | — | Falha pode ser upstream (OpenTelemetry SDK); sem workaround |
| **5** | Dashboard + CLI end-to-end | **Médio** | Fase 1 (outbox storage) | Exige storage real ou fake injetável |

---

## Fase 1: Outbox no Pipeline

### 1.1 Objetivo

Fazer com que `MessageBus.Publish()` escreva no `IOutboxStorage` **antes** de entregar ao transport, e que `OutboxDispatcherService` de fato publique a mensagem no transport (e não apenas marque como dispatched).

### 1.2 Situação Atual

- `OutboxDispatcherService` existe, é registrado como `IHostedService` quando `IsOutboxEnabled = true`
- **Mas** ele só chama `_storage.MarkDispatchedAsync(msg.Id, ct)` — nunca chama `IProducer.PublishAsync`
- `MessageBus.Publish()` escreve diretamente no producer, sem interceptar outbox
- Nenhum filtro/pipeline intercepta o publish para escrever no outbox first

### 1.3 Tasks Detalhadas

#### Task 1.1 — Criar `IOutboxPublishFilter` / `IPublishFilter` para interceptar bus

**Descrição:** Criar um filtro de publish que implemente `IPublishFilter<T>` (ou similar) e, quando outbox está habilitado, serialize a mensagem e escreva no `IOutboxStorage` em vez de enviar ao transport.

**Arquivos afetados:**
- `src/CorePulse.Abstractions/` — Nova interface `IOutboxPublishFilter` (ou estender `IPublishFilter`)
- `src/CorePulse.Core/Pipeline/OutboxPublishFilter.cs` — Implementação

**Critérios de aceite:**
1. [ ] Quando `IsOutboxEnabled = true`, `MessageBus.Publish()` escreve no `IOutboxStorage` via filter
2. [ ] `OutboxMessage.Payload` contém o JSON serializado da mensagem
3. [ ] Headers (MessageId, CorrelationId, etc.) são preservados no `OutboxMessage.HeadersJson`
4. [ ] Quando `IsOutboxEnabled = false`, publish vai direto ao transport (comportamento atual)
5. [ ] Teste unitário: publish com outbox habilita → storage recebe 1 mensagem
6. [ ] Teste unitário: publish com outbox desabilitado → storage não é chamado

#### Task 1.2 — Refatorar `OutboxDispatcherService` para publicar no transport real

**Descrição:** O dispatcher atual apenas marca como dispatched. Refatorar para:
1. Receber `IProducer` (ou `ITransport`) por DI
2. Ao leasear mensagens, chamar `producer.PublishAsync` com endpoint correto
3. Só marcar `MarkDispatchedAsync` se o publish for bem-sucedido
4. Manter lógica de `IncrementAttemptAsync` e `MarkDeadAsync` em caso de falha

**Arquivos afetados:**
- `src/CorePulse.Core/Outbox/OutboxDispatcherService.cs` — Refatoração principal

**Critérios de aceite:**
1. [ ] Dispatcher publica no transport real (InMemory ou RabbitMQ)
2. [ ] `MarkDispatchedAsync` só é chamado após publish bem-sucedido
3. [ ] Falha no publish → `IncrementAttemptAsync` + após `MaxAttempts` → `MarkDeadAsync`
4. [ ] Métricas CorePulseDiagnostics.OutboxDispatchDuration refletem o tempo real de publish
5. [ ] Teste existente `Dispatcher_processes_pending_messages` continua verde
6. [ ] Teste existente `Dispatcher_marks_dead_after_max_attempts` continua verde
7. [ ] Teste novo: dispatcher publica efetivamente no InMemory transport

#### Task 1.3 — Integrar OutboxPublishFilter no builder e registrar dependências

**Descrição:** No `CorePulseConfig`, quando `IsOutboxEnabled`:
- Registrar `IOutboxStorage` (se não registrado pelo usuário, lançar exceção)
- Registrar `OutboxPublishFilter` como decorator/interceptor do `IMessageBus.Publish`
- Garantir que `IProducer` não seja criado se outbox está habilitado (evitar publish duplicado)

**Arquivos afetados:**
- `src/CorePulse.Core/Builder/CorePulseBuilderExtensions.cs` — Registrar filter
- `src/CorePulse.Core/Builder/CorePulseConfig.cs` — Novo método de validação

**Critérios de aceite:**
1. [ ] Builder lança `InvalidOperationException` se outbox habilitado mas sem storage registrado
2. [ ] Builder lança `InvalidOperationException` se outbox habilitado mas sem transport
3. [ ] Teste: `AddCorePulse(c => c.EnableOutbox().UseInMemoryTransport())` sem storage → exception
4. [ ] Teste: `AddCorePulse(c => c.EnableOutbox().UseInMemoryTransport().AddEfCoreOutbox(...))` → OK

#### Task 1.4 — Atualizar testes de outbox existentes

**Descrição:** Os testes atuais de `OutboxDispatcherSpecs` usam `FakeOutboxStorage` que simula sucesso sem transport. Refatorar para usar um transport injetável ou adaptar os fakes.

**Arquivos afetados:**
- `tests/CorePulse.UnitTests/Outbox/OutboxDispatcherSpecs.cs`

**Critérios de aceite:**
1. [ ] Todos os testes existentes continuam verdes
2. [ ] Novo teste: `Dispatcher_publishes_to_transport_and_marks_dispatched` com InMemory transport
3. [ ] Novo teste: `Dispatcher_increments_attempt_on_broker_failure` simulando falha de broker

### 1.4 Dependências

| Task | Depende de |
|------|------------|
| 1.2 | 1.1 (precisa do filter para escrever no outbox) |
| 1.3 | 1.1, 1.2 |
| 1.4 | 1.2 |

As tasks **1.1** e **1.2** podem ser feitas em paralelo, 1.3 é a integração, 1.4 fecha.

### 1.5 Estimativa: **Alto** (2-3 sprints)

### 1.6 Riscos

| Risco | Probabilidade | Impacto | Mitigação |
|-------|---------------|---------|-----------|
| **Quebra de contrato do OutboxDispatcher** — testes atuais esperam `MarkDispatchedAsync` sem transport | Alta | Médio | Refatorar fakes; manter interface `IOutboxStorage` estável |
| **Publicação duplicada** — dispatcher publica e filter também publica | Média | Alto | Desabilitar criação do producer no bus quando outbox habilitado; dispatcher é o único publisher |
| **Concorrência entre filter e dispatcher** — filter escreve, dispatcher lê e publica | Média | Médio | Garantir que filter apenas escreva; nunca publique direto |

---

## Fase 2: Serializer Formal (ISerializer)

### 2.1 Objetivo

Extrair o acoplamento direto com `System.Text.Json` para uma interface `ISerializer` que permita implementações alternativas (MessagePack, protobuf, etc.) com testes de contrato.

### 2.2 Situação Atual

- `InMemoryProducer.Serialize<T>()` (linha 141-146) — chama `JsonSerializer.Serialize` diretamente
- `RabbitMqProducer.Serialize<T>()` (linha 130-133) — chama `JsonSerializer.SerializeToUtf8Bytes` diretamente
- `ConsumerHost.Deserialize()` (linha 150-154) — chama `JsonSerializer.Deserialize` diretamente
- `RabbitMqProducer` define `JsonOptions` privado com `JsonNamingPolicy.CamelCase`
- Nenhum consumer ou producer recebe `ISerializer` por DI

### 2.3 Tasks Detalhadas

#### Task 2.1 — Definir `ISerializer` em Abstractions

**Descrição:** Criar interface em `CorePulse.Abstractions` (netstandard2.0).

```csharp
public interface ISerializer
{
    byte[] Serialize<T>(T message);
    T Deserialize<T>(byte[] data);
    object? Deserialize(byte[] data, Type type);
}
```

**Arquivos afetados:**
- `src/CorePulse.Abstractions/Serialization/ISerializer.cs` — Novo arquivo

**Critérios de aceite:**
1. [ ] Interface definida em `netstandard2.0`
2. [ ] Métodos `Serialize<T>`, `Deserialize<T>`, `Deserialize(byte[], Type)`
3. [ ] XML docs com exemplos de uso

#### Task 2.2 — Implementar `SystemTextJsonSerializer`

**Descrição:** Implementação default que usa `System.Text.Json` com opções configuráveis (naming policy, converters custom, etc.).

**Arquivos afetados:**
- `src/CorePulse.Core/Serialization/SystemTextJsonSerializer.cs` — Novo

**Critérios de aceite:**
1. [ ] Serializa com `JsonNamingPolicy.CamelCase` por default
2. [ ] Aceita `JsonSerializerOptions` custom via construtor
3. [ ] Suporta `Type` para `Deserialize(byte[], Type)` (necessário no ConsumerHost)
4. [ ] Teste: serializa → deserializa → objeto equivalente
5. [ ] Teste: `Deserialize<Message>` com type-safety

#### Task 2.3 — Substituir `JsonSerializer` direto nos producers

**Descrição:** Remover `Serialize` privado de `InMemoryProducer` e `RabbitMqProducer`, passando a receber `ISerializer` por injeção de dependência.

**Arquivos afetados:**
- `src/CorePulse.Transports.InMemory/Transport/InMemoryTransport.cs` — `InMemoryProducer` agora recebe `ISerializer`
- `src/CorePulse.Transports.RabbitMQ/RabbitMqProducer.cs` — Mesma alteração
- `src/CorePulse.Transports.InMemory/InMemoryTransportExtensions.cs` — Passar serializer via DI
- `src/CorePulse.Transports.RabbitMQ/RabbitMqTransportExtensions.cs` — Mesmo

**Critérios de aceite:**
1. [ ] `InMemoryProducer.Serialize` usa `ISerializer`
2. [ ] `RabbitMqProducer.Serialize` usa `ISerializer`
3. [ ] Nenhum producer chama `JsonSerializer` diretamente
4. [ ] Teste: producer com `SystemTextJsonSerializer` → mensagem serializada corretamente
5. [ ] Teste: producer com mock de `ISerializer` → mock é chamado

#### Task 2.4 — Substituir `JsonSerializer` direto no ConsumerHost

**Descrição:** `ConsumerHost.Deserialize()` (linha 150-154) recebe `ISerializer` por DI.

**Arquivos afetados:**
- `src/CorePulse.Core/Consumers/ConsumerHost.cs` — Construtor recebe `ISerializer`, usar no método Deserialize

**Critérios de aceite:**
1. [ ] `ConsumerHost.Deserialize` usa `ISerializer.Deserialize(byte[], Type)`
2. [ ] Nenhum `JsonSerializer` direto em ConsumerHost
3. [ ] Teste: ConsumerHost com `SystemTextJsonSerializer` → deserializa corretamente
4. [ ] Teste: ConsumerHost com mock `ISerializer` → mock é chamado

#### Task 2.5 — Testes de contrato para ISerializer

**Descrição:** Criar testes parametrizados que validam que qualquer implementação de `ISerializer` mantém:
- Fidelidade de tipo (serializa + deserializa → mesmo objeto)
- Preservação de headers contextuais (MessageId, CorrelationId)
- Tratamento de `null` e edge cases

**Arquivos afetados:**
- `tests/CorePulse.UnitTests/Serialization/SerializerContractSpecs.cs` — Testes parametrizados

**Critérios de aceite:**
1. [ ] Teste `Serialize_roundtrip_preserves_type` com `SystemTextJsonSerializer`
2. [ ] Teste `Serialize_roundtrip_preserves_message_fields` (MessageId, CorrelationId, Headers)
3. [ ] Teste `Serialize_returns_non_empty_byte_array`
4. [ ] Teste `Deserialize_throws_on_invalid_data`
5. [ ] Teste `Deserialize_returns_null_on_empty_data` (ou lança, documentar)

#### Task 2.6 — Registrar ISerializer no builder DI

**Descrição:** No `AddCorePulse`, registrar `ISerializer` como Singleton com `SystemTextJsonSerializer` como default. Permitir override via `config.Services.AddSingleton<ISerializer>(custom)`.

**Arquivos afetados:**
- `src/CorePulse.Core/Builder/CorePulseBuilderExtensions.cs` — Linha após `AddSingleton<IMessageBus>`

**Critérios de aceite:**
1. [ ] `ISerializer` registrado como Singleton
2. [ ] Default é `SystemTextJsonSerializer` com opções camelCase
3. [ ] Usuário pode substituir registrando seu próprio `ISerializer` antes de `AddCorePulse`
4. [ ] Teste: builder com override → producer usa serializer custom

### 2.4 Dependências

| Task | Depende de |
|------|------------|
| 2.3 | 2.1, 2.2 |
| 2.4 | 2.1, 2.2 |
| 2.5 | 2.1, 2.2 (parcial) |
| 2.6 | 2.1 |

Tasks 2.1+2.2 podem ser feitas primeiro, depois 2.3-2.6 em paralelo.

### 2.5 Estimativa: **Baixo** (1 sprint)

### 2.6 Riscos

| Risco | Probabilidade | Impacto | Mitigação |
|-------|---------------|---------|-----------|
| **Quebra de compatibilidade de serialização** — novo `DefaultMessageEnricher` ou opções diferentes | Baixa | Alto | Testes de contrato 2.5 garantem roundtrip fiel |
| **netstandard2.0** — interface em abstrações não pode usar `Span<byte>` | Baixa | Baixo | Usar `byte[]` (como já feito) |

---

## Fase 3: Redelivery/ACK Avançado

### 3.1 Objetivo

Evoluir o `ConsumerHost` para suportar:
- Timeout de processamento por mensagem
- Retry com backoff exponencial (+ jitter)
- DLQ (Dead-Letter Queue) após N falhas consecutivas
- Wiring real dos filtros de pipeline existentes no fluxo de consume

### 3.2 Situação Atual

- `ConsumerHost.HandleMessageAsync` tem try/catch simples: ack no sucesso, nack no erro
- Filtros de pipeline **existem**: `RetryFilter`, `RedeliveryFilter`, `DlqFilter`, `CircuitBreakerFilter`, `RateLimiterFilter`
- `PipelineBuilder` e `Pipeline<TContext>` existem e funcionam
- **Mas** ConsumerHost não usa pipeline nenhum — chama o handler diretamente via reflection
- Testes de pipeline existem (RedeliveryDlqSpecs, RetryFilterSpecs, CircuitBreakerSpecs) mas são unitários, não integrados
- InMemoryConsumerChannel faz Nack jogando na DLQ da fila, mas sem backoff real

### 3.3 Tasks Detalhadas

#### Task 3.1 — Criar `ConsumerPipeline` que encadeia filtros existentes

**Descrição:** Criar um pipeline de consume padrão que empilha os filtros existentes na ordem correta:

```
Inbound → InboxFilter → RateLimiterFilter → CircuitBreakerFilter → RetryFilter → RedeliveryFilter → DlqFilter → Handler
```

**Arquivos afetados:**
- `src/CorePulse.Core/Consumers/ConsumerPipelineFactory.cs` — Novo
- `src/CorePulse.Core/Consumers/ConsumerPipeline.cs` — Novo (wrapper)

**Critérios de aceite:**
1. [ ] Pipeline construído via `PipelineBuilder<IConsumeContext<T>>`
2. [ ] Ordem dos filtros documentada e testada
3. [ ] InboxFilter só incluso se `IsInboxEnabled = true`
4. [ ] RateLimiterFilter só incluso se configurado
5. [ ] CircuitBreakerFilter só incluso se configurado
6. [ ] Teste: pipeline sem falhas → handler executado + ack chamado
7. [ ] Teste: pipeline com falha → redelivery agendado + nack chamado

#### Task 3.2 — Implementar timeout de processamento no ConsumerHost

**Descrição:** Ao processar mensagem, usar `CancellationTokenSource.CreateLinkedTokenSource` com timeout configurável (`ConsumerOptions.ProcessingTimeoutSeconds`). Se estourar, tratar como falha.

**Arquivos afetados:**
- `src/CorePulse.Core/Consumers/ConsumerHost.cs` — Adicionar timeout
- `src/CorePulse.Core/Consumers/ConsumerOptions.cs` — Nova classe

**Critérios de aceite:**
1. [ ] `ConsumerOptions.ProcessingTimeoutSeconds` com default 30s
2. [ ] Timeout cancela o `CancellationToken` passado ao handler
3. [ ] Timeout é logado como `LogLevel.Warning` com mensagem e MessageId
4. [ ] Timeout dispara Nack com requeue (ou vai para redelivery)
5. [ ] Teste: handler que dorme 100ms com timeout=10ms → timeout + nack
6. [ ] Teste: handler rápido (1ms) com timeout=10s → execução normal

#### Task 3.3 — Implementar retry com backoff no consume

**Descrição:** Wiring do `RetryFilter` existente no pipeline de consume. Configurar política default com:
- Exponential backoff: 1s, 2s, 4s, 8s (max 4 retries)
- Jitter: +/- 20%
- Threshold: apenas `TransientOperationException` e `TimeoutException`

**Arquivos afetados:**
- `src/CorePulse.Core/Consumers/ConsumerPipelineFactory.cs` — Configurar filtro
- `src/CorePulse.Core/Pipeline/RetryPolicy.cs` — Verificar se jitter já está implementado

**Critérios de aceite:**
1. [ ] RetryFilter incluso no pipeline de consume
2. [ ] Política configurável via `ConsumerOptions.RetryPolicy`
3. [ ] Falha transiente → retry com backoff (sem nack)
4. [ ] Falha não-transiente → passa para próximo filtro (redelivery/DLQ)
5. [ ] Todas as tentativas exauridas → exceção propaga
6. [ ] Teste: retry bem-sucedido na 3a tentativa → sucesso + ack
7. [ ] Teste: retry exaure todas tentativas → exceção propaga

#### Task 3.4 — Implementar DLQ automática no consume

**Descrição:** Wiring do `DlqFilter` existente. Quando redelivery ou retry exaurem, rotear mensagem para DLQ configurada.

**Arquivos afetados:**
- `src/CorePulse.Core/Consumers/ConsumerPipelineFactory.cs` — Incluir DlqFilter
- `src/CorePulse.Core/Pipeline/DlqFilter.cs` — Verificar IDlqRouter implementation

**Critérios de aceite:**
1. [ ] Após N redeliveries sem sucesso, mensagem vai para DLQ
2. [ ] DLQ nomeada `{endpoint-name}_error` (já é convenção no InMemoryTransport)
3. [ ] Headers de erro incluídos na mensagem da DLQ
4. [ ] Métrica `messaging.dlq.count` incrementada
5. [ ] Teste: 3 falhas consecutivas → DLQ recebe mensagem
6. [ ] Teste: sucesso na 2a redelivery → sem DLQ

#### Task 3.5 — Atualizar ConsumerHost para usar pipeline em vez de reflection

**Descrição:** Substituir a invocação direta por reflection por uma chamada ao `ConsumerPipeline`.

**Arquivos afetados:**
- `src/CorePulse.Core/Consumers/ConsumerHost.cs` — `HandleMessageAsync` agora usa `ConsumerPipeline`
- `src/CorePulse.Core/Consumers/ConsumerRegistry.cs` — Permitir pipeline por consumer

**Critérios de aceite:**
1. [ ] `ConsumerHost.HandleMessageAsync` cria pipeline e chama `SendAsync`
2. [ ] Remover invocação direta por reflection do handler (linhas 115-138)
3. [ ] Pipeline é criado uma vez por consumer, cacheado
4. [ ] Teste: integration test publish → consumer processa via pipeline
5. [ ] Teste: ConsumerHost com filtros configurados → todos executam na ordem

### 3.4 Dependências

| Task | Depende de |
|------|------------|
| 3.1 | — (filtros existem, só precisa criar factory) |
| 3.2 | — |
| 3.3 | 3.1 |
| 3.4 | 3.1 |
| 3.5 | 3.1, 3.2, 3.3, 3.4 |

Tasks 3.1 e 3.2 podem ser paralelas. 3.3, 3.4 dependem de 3.1. 3.5 é a integração final.

### 3.5 Estimativa: **Alto** (2-3 sprints)

### 3.6 Riscos

| Risco | Probabilidade | Impacto | Mitigação |
|-------|---------------|---------|-----------|
| **Pipeline overhead** — pipeline com 6 filtros pode impactar latência P95 | Média | Alto | Benchmark comparativo; permitir pular filtros não configurados; cache de pipeline |
| **Timeout mal sincronizado** — timeout cancela mas handler já terminou | Média | Médio | Usar `CancellationTokenSource.CreateLinkedTokenSource` com `Dispose` seguro |
| **Reflection removal** — ConsumerHost usa reflection pesada (linha 115-138) para invocar handler | Baixa | Baixo | Pipeline usa tipos genéricos; reflection permanece só para resolver consumer de DI |
| **Consumo de memória** — pipeline cacheado por consumer pode crescer | Baixa | Baixo | Pipeline é Singleton por tipo de consumer |

---

## Fase 4: OpenTelemetry Compatível com .NET 10

### 4.1 Objetivo

Garantir que `AddCorePulseTelemetry()` funcione corretamente com .NET 10 SDK, ou documentar workaround/upgrade path.

### 4.2 Situação Atual

- `Directory.Packages.props` referencia `OpenTelemetry` 1.12.0
- `CorePulseTelemetryExtensions.cs` usa `AddOpenTelemetry()`, `WithMetrics()`, `WithTracing()`
- SDK atual é .NET 10 (preview/RC)
- Relato de incompatibilidade: OpenTelemetry 1.12.0 pode não ser compatível com .NET 10 SDK

### 4.3 Tasks Detalhadas

#### Task 4.1 — Diagnosticar incompatibilidade OTel + .NET 10

**Descrição:** Criar teste de smoke que:
1. Configura `AddCorePulseTelemetry()` com export OTLP
2. Publica uma mensagem
3. Verifica se métricas/traces são emitidos sem exceção

**Arquivos afetados:**
- `tests/CorePulse.UnitTests/Diagnostics/TelemetrySmokeSpecs.cs` — Teste de smoke

**Critérios de aceite:**
1. [ ] Teste falha com erro claro se OTel não é compatível
2. [ ] Teste passa quando versão compatível é encontrada
3. [ ] Log de diagnóstico mostra versão do OTel SDK e do .NET runtime
4. [ ] Se falha, mensagem clara: "OpenTelemetry {version} is incompatible with .NET {version}. Minimum required: ..."

#### Task 4.2 — Atualizar versões do OTel SDK

**Descrição:** Tentar upgrade para última versão do OpenTelemetry (1.13+, 1.14+ se disponível). Verificar release notes para .NET 10 support.

**Arquivos afetados:**
- `Directory.Packages.props` — Atualizar versões

**Critérios de aceite:**
1. [ ] Smoke test passa com nova versão
2. [ ] Sem breaking changes na API (ou adaptar código)
3. [ ] Todos os testes de diagnóstico continuam verdes
4. [ ] Hello World com Jaeger funciona (publish → consume → trace visível)

#### Task 4.3 — Documentar workaround (se necessário)

**Descrição:** Se OTel SDK não suportar .NET 10 na data da release, documentar:
- Como usar `EventListener` provisório
- Como downgrade para .NET 8 target
- Como contribuir para o upstream

**Arquivos afetados:**
- `docs/opentelemetry-compatibility.md` — Novo

**Critérios de aceite:**
1. [ ] Documento claro com steps de workaround
2. [ ] Link para issue upstream do OTel
3. [ ] Data estimada de correção upstream

#### Task 4.4 — Verificar spans e métricas semconv

**Descrição:** Auditar se `ActivitySource.CorePulse.Messaging`, `Outbox`, `Inbox` estão emitindo spans com nomes e tags semconv OTel mensageria.

**Arquivos afetados:**
- `src/CorePulse.Core/Diagnostics/CorePulseDiagnostics.cs`
- `tests/CorePulse.UnitTests/Diagnostics/TelemetrySpecs.cs`

**Critérios de aceite:**
1. [ ] Span de publish tem tags: `messaging.operation`, `messaging.message_type`, `messaging.destination.name`
2. [ ] Span de consume tem tags: `messaging.operation`, `messaging.message_type`, `messaging.source.name`
3. [ ] Métricas usam naming `messaging.*` (semconv)
4. [ ] Métricas de outbox usam prefixo `cp.outbox.*` (custom)
5. [ ] Teste: span capturado via `ActivityListener` tem tags semconv

### 4.4 Dependências

| Task | Depende de |
|------|------------|
| 4.1 | — |
| 4.2 | 4.1 |
| 4.3 | 4.1 (se falha) |
| 4.4 | — (pode ser em paralelo) |

### 4.5 Estimativa: **Médio** (1 sprint, podendo ser bloqueante)

### 4.6 Riscos

| Risco | Probabilidade | Impacto | Mitigação |
|-------|---------------|---------|-----------|
| **Upstream incompatível** — OpenTelemetry SDK não suporta .NET 10 ainda | Alta | Alto | Documentar workaround; manter .NET 8 target funcional |
| **Breaking change na API OTel** — método `AddOtlpExporter` muda assinatura | Média | Médio | Testes de compatibilidade; CI multi-target |
| **Prometheus exporter beta** — `1.12.0-beta.1` quebra com .NET 10 | Média | Baixo | Remover Prometheus exporter do core; documentar como add-on |

---

## Fase 5: Dashboard (E9) e CLI (E8) End-to-End

### 5.1 Objetivo

Transformar Dashboard e CLI de stubs com dados hardcoded em ferramentas reais que consultam o storage e transport.

### 5.2 Situação Atual

**Dashboard:**
- Páginas scaffolded com valores hardcoded "0"
- Nenhum backend service (`IMetricsCollector`, `IOutboxInspector`) implementado
- `MapCorePulseDashboard` comentado no sample HelloWorld
- `AddCorePulseDashboard()` registra `DashboardOptions` + Razor Components, mas não injeta nenhum serviço real

**CLI:**
- `Program.cs` com 314 linhas de stubs
- `metrics` mostra "0" para tudo
- `outbox inspect` mostra tabela vazia
- `outbox replay` retorna sucesso sem fazer nada
- `new consumer` e `new producer` reportam geração mas não escrevem arquivos
- `doctor` tem 4 checks estáticos
- Nenhum comando acessa storage real ou transport

### 5.3 Tasks Detalhadas

#### Task 5.1 — Criar `IOutboxInspector` service real

**Descrição:** Interface e implementação para consultar outbox storage:
- `GetPendingAsync()` → mensagens pendentes
- `GetDeadAsync()` → mensagens em DLQ/dead
- `GetByMessageIdAsync(string messageId)` → timeline de uma mensagem
- `ReplayAsync(Guid messageId)` → reinscrever mensagem para dispatch

**Arquivos afetados:**
- `src/CorePulse.Abstractions/Diagnostics/IOutboxInspector.cs` — Novo
- `src/CorePulse.Core/Diagnostics/OutboxInspector.cs` — Implementação

**Critérios de aceite:**
1. [ ] `GetPendingAsync()` retorna mensagens com `State == Pending`
2. [ ] `GetDeadAsync()` retorna mensagens com `State == Dead`
3. [ ] `GetByMessageIdAsync` retorna histórico completo (todas tentativas)
4. [ ] `ReplayAsync` chama `IOutboxStorage.MarkPendingAsync` (ou re-enqueue)
5. [ ] Teste: `OutboxInspector` com `FakeOutboxStorage` retorna dados corretos

#### Task 5.2 — Criar `IMetricsCollector` service real

**Descrição:** Interface e implementação para expor métricas agregadas do CorePulse:
- `GetProducedCountAsync()` → contador de mensagens produzidas
- `GetConsumedCountAsync()` → contador de mensagens consumidas
- `GetDlqCountAsync()` → contador de DLQ
- `GetOutboxBacklogAsync()` → mensagens pendentes no outbox
- `GetTimelineAsync(DateTimeOffset from, DateTimeOffset to)` → eventos por período

**Arquivos afetados:**
- `src/CorePulse.Abstractions/Diagnostics/IMetricsCollector.cs` — Novo
- `src/CorePulse.Core/Diagnostics/MetricsCollector.cs` — Implementação (pode usar `InstrumentSource` ou storage)

**Critérios de aceite:**
1. [ ] Métricas retornam valores reais (não hardcoded)
2. [ ] `GetProducedCount` e `GetConsumedCount` podem vir de contadores OTel
3. [ ] `GetOutboxBacklog` consulta `IOutboxStorage`
4. [ ] Teste: `MetricsCollector` com dados simulados retorna valores corretos

#### Task 5.3 — Conectar Dashboard aos serviços reais

**Descrição:** Substituir valores hardcoded nas páginas Razor por chamadas a `IMetricsCollector` e `IOutboxInspector`. Implementar `MapCorePulseDashboard` endpoint.

**Arquivos afetados:**
- `src/CorePulse.Dashboard/Components/Pages/Home.razor` — Dados reais
- `src/CorePulse.Dashboard/Components/Pages/Dlq.razor` — Lista DLQ real
- `src/CorePulse.Dashboard/Components/Pages/OutboxBacklog.razor` — Outbox real
- `src/CorePulse.Dashboard/Components/Pages/Metrics.razor` — Métricas reais
- `src/CorePulse.Dashboard/Components/Pages/Timeline.razor` — Busca real
- `src/CorePulse.Dashboard/DashboardServiceExtensions.cs` — Registrar dependências
- `src/CorePulse.Dashboard/DashboardEndpointExtensions.cs` — `MapCorePulseDashboard()` (novo ou existente)

**Critérios de aceite:**
1. [ ] Home mostra contagens reais de mensagens, outbox, DLQ
2. [ ] Página DLQ lista mensagens mortas com data, endpoint, erro
3. [ ] Página Outbox lista mensagens pendentes com estado e tentativas
4. [ ] Página Métricas mostra gráficos ou tabelas com dados reais
5. [ ] Página Timeline busca por MessageId/CorrelationId e mostra resultado
6. [ ] `MapCorePulseDashboard("/corepulse")` registra endpoint funcional
7. [ ] Dashboard funciona no sample HelloWorld (teste manual ou automatizado)

#### Task 5.4 — Conectar CLI a serviços reais

**Descrição:** Substituir stubs do CLI por chamadas reais a `IOutboxInspector` e `IMetricsCollector` (quando em modo server) ou a `IOutboxStorage` diretamente (quando standalone, via connection string).

**Arquivos afetados:**
- `src/CorePulse.Tools.Cli/Program.cs` — Todos os comandos stubs
- `src/CorePulse.Tools.Cli/Services/CliServiceProvider.cs` — DI setup para CLI
- `src/CorePulse.Tools.Cli/CorePulse.Tools.Cli.csproj` — Dependente de CorePulse.Core + Storage

**Critérios de aceite:**
1. [ ] `dotnet corepulse metrics` mostra valores reais da aplicação
2. [ ] `dotnet corepulse outbox inspect` lista mensagens reais do storage
3. [ ] `dotnet corepulse outbox replay <id>` realmente re-enfileira mensagem
4. [ ] `dotnet corepulse doctor` valida conexão com broker e storage
5. [ ] `dotnet corepulse new consumer OrderCreated` gera arquivo `.cs` real no disco
6. [ ] `dotnet corepulse new producer OrderPlaced` gera evento + producer reais
7. [ ] Modo `--json` retorna JSON válido em todos os comandos
8. [ ] CLI funciona standalone com connection string via `--connection-string`

#### Task 5.5 — Implementar `dotnet corepulse new` scaffold real

**Descrição:** Os comandos `new consumer` e `new producer` atualmente só logam. Implementar geração real de templates:
- Templates Razor (T4-like) ou interpolated strings
- Consumer: handler class + DI registration comment
- Producer: event class + producer class

**Arquivos afetados:**
- `src/CorePulse.Tools.Cli/Templates/` — Pasta com templates
- `src/CorePulse.Tools.Cli/Program.cs` — Comandos NewConsumerCommand, NewProducerCommand

**Critérios de aceite:**
1. [ ] `dotnet corepulse new consumer OrderCreated` → `OrderCreatedConsumer.cs` gerado com classe + DI
2. [ ] `dotnet corepulse new producer OrderPlaced` → `OrderPlaced.cs` (evento) + `OrderPlacedProducer.cs`
3. [ ] Arquivos gerados têm namespaces compatíveis com o projeto
4. [ ] Teste: scaffold em pasta temporária → arquivos existem com conteúdo esperado

### 5.4 Dependências

| Task | Depende de |
|------|------------|
| 5.1 | Fase 1 (outbox storage) |
| 5.2 | — (pode usar contadores OTel) |
| 5.3 | 5.1, 5.2 |
| 5.4 | 5.1, 5.2 |
| 5.5 | — |

### 5.5 Estimativa: **Médio** (2 sprints)

### 5.6 Riscos

| Risco | Probabilidade | Impacto | Mitigação |
|-------|---------------|---------|-----------|
| **Dashboard depende de storage real** — sem storage, dashboard não mostra nada | Alta | Médio | Fallback para valores "N/A" ou "unconfigured" quando storage não disponível |
| **CLI depende de connection string** — sem ela, CLI não consegue acessar dados | Alta | Médio | Comandos específicos mostram erro claro; `doctor` guia configuração |
| **Scaffold generator complexo** — gerar arquivos .cs com indentação correta | Média | Baixo | Usar templates embutidos (string interpolation simples) |
| **MapCorePulseDashboard conflita com Blazor Server** — dependência de runtime interativo | Média | Baixo | Documentar que Dashboard requer Blazor Server; fallback para HTML estático |

---

## Dependências Entre Fases

```
Fase 2 (Serializer) ──────► Fase 3 (Redelivery/ACK)
        │                          │
        │                          ▼
        └─────────────────► Fase 3.2 (requires ISerializer on ConsumerHost)

Fase 1 (Outbox) ──────────► Fase 5 (Dashboard + CLI needs OutboxInspector)
        │
        ▼
Fase 5.1 (requires IOutboxStorage)

Fase 4 (OTel) ───────────── Independente
```

**Recomendação de ordem de execução:**

| Sprint | Foco | Fases |
|--------|------|-------|
| 1 | Fundação | Fase 2 (Serializer) + Fase 4 (OTel diagnóstico) |
| 2 | Outbox core | Fase 1 (Tasks 1.1, 1.2) |
| 3 | Outbox integração | Fase 1 (Tasks 1.3, 1.4) |
| 4 | Pipeline consume | Fase 3 (Tasks 3.1, 3.2) |
| 5 | Pipeline avançado | Fase 3 (Tasks 3.3, 3.4, 3.5) |
| 6 | Dashboard + CLI | Fase 5 (Tasks 5.1-5.5) + Fase 4 (correção final) |

---

## Resumo de Esforço Total

| Fase | Esforço | Sprints | Testes a criar | Arquivos a modificar |
|------|---------|---------|----------------|----------------------|
| 1 — Outbox | Alto | 2-3 | ~10 | 5-7 |
| 2 — Serializer | Baixo | 1 | ~8 | 5-8 |
| 3 — Redelivery/ACK | Alto | 2-3 | ~12 | 5-8 |
| 4 — OTel | Médio | 1 | ~4 | 2-3 |
| 5 — Dashboard + CLI | Médio | 2 | ~8 | 15-20 |
| **Total** | | **8-10 sprints** | **~42 testes** | **~30-45 arquivos** |

---

## Métricas de Sucesso

Após cada fase, verificar:

| Fase | Métrica | Critério |
|------|---------|----------|
| 1 | Testes de outbox | Todos verdes (incluindo novos) |
| 1 | Publish via outbox | Mensagem escrita no storage → dispatcher publica no transport |
| 2 | Testes de contrato ISerializer | 100% passando com `SystemTextJsonSerializer` |
| 2 | Producers sem `JsonSerializer` direto | Nenhum `using System.Text.Json` restante em producers |
| 3 | Pipeline de consume funcional | Publish → consume → pipeline executa todos os filtros configurados |
| 3 | DLQ automática | Mensagem falha N vezes → DLQ recebe mensagem |
| 4 | OTel smoke test | Teste passa sem exceção |
| 4 | Span semconv | Tags obrigatórias presentes |
| 5 | Dashboard exibe dados reais | Não há "0" hardcoded nas páginas |
| 5 | CLI consulta storage | `outbox inspect` retorna dados reais |
| 5 | Scaffold gera arquivos | `new consumer` gera arquivo em disco |
| **Global** | Testes totais | ≥ 170 testes passando | 

---

**Gerado por:** Morgan (AIOX Product Manager)
**Revisões:** v1.0 — Plano inicial baseado em análise de codebase
