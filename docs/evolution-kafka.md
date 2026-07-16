# Plano de Evolução — Transporte Apache Kafka

**Autor:** Morgan (AIOX Product Manager)
**Data:** 2026-07-15
**Status:** Draft v1.0
**Baseado em:** Análise do codebase — transport SPI em `CorePulse.Abstractions/Transports/`, implementações RabbitMQ e InMemory, ConsumerHost, pipeline, e padrão de extensões DI

---

## 1. Escolha Técnica — Cliente Kafka .NET

### Comparativo

| Critério | Confluent.Kafka | KafkaFlow | Silverback |
|----------|----------------|-----------|------------|
| **Tipo** | Cliente nativo (bindings librdkafka) | Middleware framework sobre Confluent.Kafka | High-level framework sobre Confluent.Kafka |
| **Dependências** | Apenas `librdkafka` (nativa) | Confluent.Kafka + middleware runtime | Confluent.Kafka + abstrações próprias |
| **Abstrações próprias** | API mínima (Producer/Consumer/Admin) | Middleware pipeline, workers, topologia declarativa | Endpoints configuráveis, serialização |
| **Controle sobre offsets** | Total (Commit, Seek, Position) | Via middleware | Parcial |
| **Headers** | `Headers` nativo (IEnumerable<KeyValuePair<string, byte[]>>) | Encapsulado | Encapsulado |
| **Peso no NuGet** | ~3 MB (bindings nativos) | ~1 MB + Confluent.Kafka | ~0.5 MB + Confluent.Kafka |
| **Overhead de abstração** | Mínimo | Médio (duas camadas de abstração) | Alto (três camadas: Silverback → Confluent → librdkafka) |
| **Compatibilidade com SPI CorePulse** | Mapeamento direto | Conflito de abstrações | Conflito de abstrações |
| **Governança** | Confluent (Apache 2.0) | Xyron (MIT) | BE-SEC (MIT) |
| **Versão no Directory.Packages.props** | `2.6.1` ✅ | Não consta | Não consta |
| **Suporte a AOT/Trimming** | Parcial (librdkafka nativo) | Não testado | Não testado |

### Recomendação: **Confluent.Kafka**

**Justificativa:**
1. **CorePulse já tem sua própria camada de abstração** — as interfaces `ITransport`, `IProducer`, `IConsumerChannel`, `ITopologyPlanner` são o SPI do framework. Adicionar KafkaFlow ou Silverback criaria **duas camadas de abstração** competindo, aumentando complexidade e superficie de bugs.
2. **Controle direto de offsets** — `IConsumerChannel.AcknowledgeAsync`/`NackAsync` mapeia 1:1 com `Consumer.Commit()` e `Consumer.Seek()`. Com KafkaFlow, esse controle fica opaco.
3. **Headers nativos** — O `Headers` do Confluent.Kafka (lista de `KeyValuePair<string, byte[]>`) mapeia diretamente para `CorePulse.Primitives.Headers` sem serialização extra.
4. **Já referenciado no projeto** — `Confluent.Kafka 2.6.1` já consta em `Directory.Packages.props` (linha 62).
5. **Sem runtime overhead desnecessário** — KafkaFlow e Silverback adicionam reflexão, pools de workers e pipelines que duplicam o que CorePulse já faz em `ConsumerHost` e `Pipeline<T>`.
6. **librdkafka nativo** — Performance máxima, suporte a todas as features do protocolo Kafka (transactions, idempotent producer, compression).

---

## 2. Mapeamento CorePulse → Kafka

| CorePulse | Kafka (Confluent.Kafka) | Detalhes |
|-----------|------------------------|----------|
| `EndpointSpec.Name` | `Topic` (nome do tópico) | Nome convertido via `NamingConvention` (kebab-case padrão) |
| `IProducer.PublishAsync<TEvent>` | `IProducer<string, byte[]>.ProduceAsync(topic, Message<string, byte[]>)` | Key = `$"{messageType}:{messageId}"` para partitioning |
| `IProducer.SendAsync<TCommand>` | `IProducer<string, byte[]>.ProduceAsync(topic, Message<string, byte[]>)` | Key = `$"{messageType}:{messageId}"` (consistente com Publish) |
| `IConsumerChannel.OnMessage` | `IConsumer<string, byte[]>.OnMessage += handler` | Event-driven (equivalente ao RabbitMQ) |
| `IConsumerChannel.AcknowledgeAsync` | `IConsumer.Commit(consumeResult)` | Commit síncrono do offset |
| `IConsumerChannel.NackAsync(requeue: true)` | `topic-partition:offset seek back` | `Consumer.Seek(offset - 1)` e não commita |
| `IConsumerChannel.NackAsync(requeue: false)` | Skip + commit | Apenas commita o offset (mensagem perdida) |
| `ITopologyPlanner.DeclareEndpointAsync` | `IAdminClient.CreateTopicsAsync` | Cria tópico com `TopicSpecification` |
| `ITopologyPlanner.DeclareDlqAsync` | `IAdminClient.CreateTopicsAsync` | Cria tópico `{topic}-dead` |
| `ITopologyPlanner.DeleteEndpointAsync` | `IAdminClient.DeleteTopicsAsync` | Remove tópico(s) |
| `DeliveredMessage.DeliveryTag` | `TopicPartitionOffset` | `Value = $"{topic}:{partition}:{offset}"`, `Sequence = offset` |
| `DeliveredMessage.Body` | `ConsumeResult<string, byte[]>.Message.Value` | Payload serializado |
| `DeliveredMessage.Headers` | `ConsumeResult<string, byte[]>.Message.Headers` | Convertidos para `CorePulse.Primitives.Headers` |
| `EndpointKind.Event` | Tópico com `num.partitions > 1` `cleanup.policy=delete` | Pub/sub: múltiplos consumer groups |
| `EndpointKind.Command` | Tópico com `num.partitions = 1` `cleanup.policy=compact` | Command: ordenação total garantida |
| DLQ | Tópico `{endpoint}-dead` | `DeclareDlqAsync` cria tópico separado |
| `DeliveryReceipt` | `DeliveryResult<string, byte[]>.TopicPartitionOffset` | Tag com topic/partition/offset + Confirmed=true |
| `ITransportCapabilities.SupportsPartitions` | `true` | Kafka é baseado em partições |
| `ITransportCapabilities.SupportsPubSub` | `true` | Consumer groups permitem pub/sub |
| `ITransportCapabilities.SupportsPublisherConfirms` | `true` | `EnableIdempotence=true` + acks=all |

### Consumer Group ID

O consumer group id será definido por convenção:
```
{consumerId}:{endpointName}
```
- `consumerId` = padrão `"default"` (configurável via `KafkaOptions`)
- Coerente com o padrão RabbitMQ: `QueueName(endpointName, consumerId)` → `"{endpoint}:{consumerId}"`

### DLQ Pattern

```
Tópico principal: {endpoint} (ex.: "order-created")
Tópico DLQ:       {endpoint}-dead (ex.: "order-created-dead")
```

A DLQ Kafka **não** é automática como no RabbitMQ. O `ConsumerHost` deve:
1. Tentar N reentregas (re-consume do mesmo offset)
2. Após esgotadas, produzir mensagem no tópico `-dead` com headers originais + `x-error-reason`
3. Commitar o offset da mensagem original

---

## 3. Estrutura de Projeto

```
src/CorePulse.Transports.Kafka/
├── CorePulse.Transports.Kafka.csproj
├── KafkaTransport.cs              # ITransport, IAsyncDisposable + KafkaCapabilities
├── KafkaProducer.cs               # IProducer, IAsyncDisposable
├── KafkaConsumerChannel.cs        # IConsumerChannel, IAsyncDisposable
├── KafkaTopologyPlanner.cs        # ITopologyPlanner
├── KafkaConnectionManager.cs      # Singleton: IProducer<string,byte[]> + IConsumer<string,byte[]>
├── KafkaDlqProducer.cs            # Produtor auxiliar para mensagens DLQ
├── KafkaOptions.cs                # Configuração (bootstrap.servers, group.id, etc.)
├── NamingConvention.cs            # Reaproveita NamingConvention ou estende
└── KafkaTransportExtensions.cs    # DI: UseKafkaTransport(this ICorePulseConfig)
```

### Diagrama de Classes (relações)

```
┌────────────────────────────────────────────────────────────────┐
│ KafkaTransport : ITransport, IAsyncDisposable                   │
│ ├── Name → "kafka"                                              │
│ ├── Capabilities → KafkaCapabilities                            │
│ ├── StartAsync → inicializa KafkaConnectionManager              │
│ ├── CreateProducerAsync → KafkaProducer                          │
│ ├── CreateConsumerAsync → KafkaConsumerChannel                   │
│ ├── CreateTopologyPlannerAsync → KafkaTopologyPlanner            │
│ └── StopAsync → fecha conexões                                   │
└────────────────────────────────────────────────────────────────┘
         │
         ├──► KafkaConnectionManager (singleton)
         │    ├── IProducer<string, byte[]> (pool)
         │    ├── IConsumer<string, byte[]> (pool, por group.id)
         │    └── IAdminClient (topologia)
         │
         ├──► KafkaProducer : IProducer, IAsyncDisposable
         │    └── IProducer<string, byte[]> (do manager)
         │
         ├──► KafkaConsumerChannel : IConsumerChannel, IAsyncDisposable
         │    ├── IConsumer<string, byte[]> (do manager)
         │    └── Subscribe ao tópico
         │
         └──► KafkaTopologyPlanner : ITopologyPlanner
              └── IAdminClient (do manager)
```

---

## 4. Fases de Implementação

### Fase 1 — Pacote e Dependências (Baixo)

**Objetivo:** Criar projeto, csproj, configurar dependências e garantir que compila.

**Tasks:**

| # | Task | Depende | Estimativa |
|---|------|---------|------------|
| 1.1 | Criar `src/CorePulse.Transports.Kafka/CorePulse.Transports.Kafka.csproj` | — | 15 min |
| 1.2 | Adicionar no `CorePulse.slnx` | 1.1 | 5 min |
| 1.3 | Adicionar `Confluent.Kafka` em `Directory.Packages.props` (já existe v2.6.1) | — | 0 min |
| 1.4 | Adicionar `Microsoft.Extensions.DependencyInjection` e `Logging.Abstractions` | — | 0 min |
| 1.5 | Criar `KafkaOptions.cs` com propriedades iniciais | 1.1 | 30 min |
| 1.6 | Criar `NamingConvention.cs` (reaproveitar ou kebab-case específico) | 1.1 | 15 min |
| 1.7 | Adicionar `InternalsVisibleTo` para `CorePulse.UnitTests` | 1.1 | 5 min |
| 1.8 | Adicionar `README.md` com documentação inicial (pack) | 1.1 | 10 min |
| 1.9 | `dotnet build` — confirmar compilação limpa | todas | 5 min |

**Total estimado:** ~1h 25min

**Critérios de aceite:**
- [x] `dotnet build src/CorePulse.Transports.Kafka/` sem erros
- [x] Projeto listado no `.slnx`
- [x] `KafkaOptions` expõe `BootstrapServers`, `GroupId` padrão, `Topics` prefix opcional
- [x] `NamingConvention` com `TopicName(string endpointName)` → `kebab-case`

---

### Fase 2 — Producer (Médio)

**Objetivo:** Implementar `KafkaProducer` com `PublishAsync` e `SendAsync`.

**Tasks:**

| # | Task | Depende | Estimativa |
|---|------|---------|------------|
| 2.1 | Criar `KafkaConnectionManager.cs` — pool de `IProducer<string, byte[]>` | Fase 1 | 45 min |
| 2.2 | Criar `KafkaProducer.cs` — `IProducer` | 2.1 | 1h |
| 2.3 | Implementar `PublishAsync<TEvent>` — serializar, criar `Message<string, byte[]>`, headers, `ProduceAsync` | 2.2 | 1h |
| 2.4 | Implementar `SendAsync<TCommand>` — mesmo padrão, com `ReplyTo` em header | 2.2 | 30 min |
| 2.5 | Implementar `IAsyncDisposable` — `Flush()` + `Dispose()` | 2.2 | 15 min |
| 2.6 | Configurar `EnableIdempotence=true` no producer (garantir exactly-once) | 2.1 | 15 min |
| 2.7 | Logging estruturado com `ILogger<KafkaProducer>` | 2.2 | 15 min |

**Total estimado:** ~4h

**Critérios de aceite:**
- [x] `KafkaProducer.PublishAsync` cria `Message<string, byte[]>` com key=`$"{messageType}:{messageId}"`, body serializado, headers convertidos
- [x] Headers CorePulse → Kafka Headers: `x-correlation-id`, `x-message-type`, `x-message-id`, `x-source-id`, mais headers do contexto
- [x] `DeliveryReceipt` retorna com tag no formato `"{topic}:{partition}:{offset}"` e `Sequence = offset`
- [x] Producer configurado com idempotência (`EnableIdempotence=true`, `acks=all`)
- [x] Dispose assíncrono faz `Flush(TimeSpan.FromSeconds(5))` antes de fechar

---

### Fase 3 — Consumer (Médio)

**Objetivo:** Implementar `KafkaConsumerChannel` com consumo event-driven, ack/nack e gestão de offsets.

**Tasks:**

| # | Task | Depende | Estimativa |
|---|------|---------|------------|
| 3.1 | Estender `KafkaConnectionManager` com pool de `IConsumer<string, byte[]>` | 2.1 | 45 min |
| 3.2 | Criar `KafkaConsumerChannel.cs` — `IConsumerChannel` | 3.1 | 1h 30min |
| 3.3 | Implementar `StartAsync` — `Subscribe(topic)`, criar thread de consume, conectar `OnMessage` | 3.2 | 1h |
| 3.4 | Implementar `OnMessage` → `DeliveredMessage` (headers, body, tag com offset/partition) | 3.2 | 30 min |
| 3.5 | Implementar `AcknowledgeAsync` → `Commit(consumeResult)` | 3.2 | 15 min |
| 3.6 | Implementar `NackAsync(requeue: true)` → `Seek(offset - 1)` sem commit | 3.2 | 30 min |
| 3.7 | Implementar `NackAsync(requeue: false)` → commit offset (skip) | 3.2 | 10 min |
| 3.8 | Implementar `StopAsync` → `Close()` + `Unsubscribe()` | 3.2 | 15 min |
| 3.9 | Implementar `DeliverOnceAsync` → `Task.CompletedTask` (event-driven, não polling) | 3.2 | 5 min |
| 3.10 | Configurar `AutoOffsetReset=Latest` (ou Early por opção), `EnableAutoCommit=false` | 3.1 | 15 min |
| 3.11 | Tratamento de `ConsumeException` e re-subscribe em rebalance | 3.2 | 30 min |
| 3.12 | Logging estruturado (subscribe, consume, ack, nack, rebalance) | 3.2 | 20 min |

**Total estimado:** ~6h 15min

**Critérios de aceite:**
- [x] `KafkaConsumerChannel.StartAsync` subscribe no tópico e inicia consume loop em background
- [x] `OnMessage` disparado com `DeliveredMessage` contendo body, headers, `DeliveryTag(Value=$"{topic}:{partition}:{offset}", Sequence=offset)`
- [x] `AcknowledgeAsync` commita offset corretamente (síncrono)
- [x] `NackAsync(requeue: true)` faz seek de volta ao offset anterior (garante reprocessamento)
- [x] `NackAsync(requeue: false)` commita skip (mensagem perdida intencionalmente)
- [x] `StopAsync` faz `Consumer.Close()` graciosamente
- [x] Config `EnableAutoCommit=false` — controle exclusivo via `Commit()` explícito
- [x] Tratamento de rebalance: `OnPartitionsAssigned`/`OnPartitionsRevoked` com log

### Consumer Loop — Design

```csharp
// KafkaConsumerChannel.StartAsync
_channel = Task.Run(() => ConsumeLoop(ct), ct);

private async Task ConsumeLoop(CancellationToken ct)
{
    _consumer.Subscribe(topic);
    while (!ct.IsCancellationRequested)
    {
        try
        {
            var result = _consumer.Consume(ct);
            var delivered = MapToDeliveredMessage(result);
            await OnMessage.InvokeAsync(delivered);
            // Nota: não commita aqui — ConsumerHost chama AcknowledgeAsync
        }
        catch (OperationCanceledException) { break; }
        catch (ConsumeException ex)
        {
            _logger.LogError(ex, "Consume error");
        }
    }
}
```

---

### Fase 4 — Topology (Baixo)

**Objetivo:** Implementar `KafkaTopologyPlanner` com AdminClient.

**Tasks:**

| # | Task | Depende | Estimativa |
|---|------|---------|------------|
| 4.1 | Estender `KafkaConnectionManager` com `IAdminClient` | 2.1 | 15 min |
| 4.2 | Criar `KafkaTopologyPlanner.cs` — `ITopologyPlanner` | 4.1 | 30 min |
| 4.3 | Implementar `DeclareEndpointAsync` — `CreateTopicsAsync` com `TopicSpecification` | 4.2 | 30 min |
| 4.4 | Mapear `EndpointKind` → configuração de tópico (partições, cleanup policy) | 4.2 | 30 min |
| 4.5 | Implementar `DeclareDlqAsync` — criar tópico `{endpoint}-dead` | 4.2 | 15 min |
| 4.6 | Implementar `DeleteEndpointAsync` — `DeleteTopicsAsync` | 4.2 | 15 min |
| 4.7 | Tratamento de `TopicExistsException` (idempotência) | 4.3 | 10 min |

**Total estimado:** ~2h 25min

**Critérios de aceite:**
- [x] `DeclareEndpointAsync(Event)` → tópico com `num.partitions=3`, `cleanup.policy=delete`, `retention.ms=604800000` (7d)
- [x] `DeclareEndpointAsync(Command)` → tópico com `num.partitions=1`, `cleanup.policy=compact`, `min.compaction.lag.ms=0`
- [x] `DeclareDlqAsync` → tópico `{endpoint}-dead` com `num.partitions=1`, `cleanup.policy=delete`
- [x] Idempotente: se tópico já existe, não lança erro
- [x] Configurações de tópico customizáveis via `KafkaOptions.TopicSettings`

---

### Fase 5 — Transport + Extensions (Médio)

**Objetivo:** Implementar `KafkaTransport`, DI extensions, `KafkaCapabilities`, e integrar ao `ConsumerHost`.

**Tasks:**

| # | Task | Depende | Estimativa |
|---|------|---------|------------|
| 5.1 | Criar `KafkaTransport.cs` — `ITransport`, `IAsyncDisposable` | Fases 2,3,4 | 1h |
| 5.2 | Implementar `StartAsync` — inicializar `KafkaConnectionManager` | 5.1 | 15 min |
| 5.3 | Implementar `StopAsync` — `IAdminClient.Drop()` + `IProducer.Flush()` | 5.1 | 15 min |
| 5.4 | Implementar factory methods (`CreateProducerAsync`, `CreateConsumerAsync`, `CreateTopologyPlannerAsync`) | 5.1 | 15 min |
| 5.5 | Criar `KafkaCapabilities` — `TransportCapabilities` override | 5.1 | 10 min |
| 5.6 | Criar `KafkaTransportExtensions.cs` — `UseKafkaTransport(this ICorePulseConfig)` | 5.1 | 30 min |
| 5.7 | Adicionar `Kafka` ao enum `TransportType` em `ICorePulseConfig.cs` | — | 5 min |
| 5.8 | Registrar `KafkaDlqProducer` (produtor auxiliar para DLQ) | 5.1 | 20 min |
| 5.9 | Integração com `ConsumerHost` — testar loop completo | 5.6 | 30 min |
| 5.10 | Logging estruturado no transporte | 5.1 | 15 min |

**Total estimado:** ~3h 35min

**Critérios de aceite:**
- [x] `UseKafkaTransport(opts => opts.BootstrapServers = "...")` registra todos os serviços
- [x] `TransportType.Kafka` adicionado e configurado
- [x] `KafkaCapabilities`: `SupportsPartitions=true`, `SupportsPubSub=true`, `SupportsPublisherConfirms=true`, `MaxMessageSizeBytes=1MB` (default Kafka)
- [x] `KafkaTransport.Name` = `"kafka"`
- [x] `dotnet build` completo sem erros
- [x] Integração funcional: `ConsumerHost` consegue consumir mensagens via Kafka

---

### Fase 6 — Testes com Testcontainers.Kafka (Alto)

**Objetivo:** Testes de integração com Kafka rodando em container Docker via Testcontainers.

**Tasks:**

| # | Task | Depende | Estimativa |
|---|------|---------|------------|
| 6.1 | Adicionar `Testcontainers.Kafka 4.6.0` em `Directory.Packages.props` | — | 5 min |
| 6.2 | Criar `tests/CorePulse.UnitTests/Transports/Kafka/` fixture | — | 30 min |
| 6.3 | Criar `KafkaContainerFixture` — `IAsyncLifetime` com `KafkaBuilder` + `Network` | 6.2 | 30 min |
| 6.4 | Teste: criar tópico via `KafkaTopologyPlanner` e verificar com `IAdminClient` | Fase 4 | 20 min |
| 6.5 | Teste: producer publica mensagem, consumer lê e ack | Fases 2,3 | 30 min |
| 6.6 | Teste: producer publica, consumer nack com requeue=true, mensagem é reprocessada | Fases 2,3 | 30 min |
| 6.7 | Teste: consumer nack com requeue=false, mensagem é skipada | Fases 2,3 | 20 min |
| 6.8 | Teste: header propagation — headers CorePulse preservados | Fases 2,3 | 20 min |
| 6.9 | Teste: DLQ — mensagem não processada após N tentativas vai para tópico `-dead` | Fases 2,3,5 | 30 min |
| 6.10 | Teste: topologia — `DeclareEndpointAsync` cria tópico com configurações corretas | Fase 4 | 15 min |
| 6.11 | Teste: idempotência — publicar mesma mensagem com `MessageId` duplicado | Fase 2 | 20 min |
| 6.12 | Teste: stop/start consumer channel | Fase 3 | 15 min |
| 6.13 | Teste: dispose do producer com `Flush` | Fase 2 | 10 min |
| 6.14 | Teste: múltiplas partições — mensagens distribuídas entre partições | Fases 2,3 | 20 min |
| 6.15 | Adicionar CI workflow — pular testes Kafka se Docker não disponível | — | 15 min |

**Total estimado:** ~8h 30min

**Critérios de aceite:**
- [x] `Testcontainers.Kafka` funciona em CI/CD local e GitHub Actions
- [x] 12+ testes de integração rodando contra Kafka real
- [x] Testes de producer, consumer, ack, nack, requeue, DLQ, headers, topologia
- [x] Testes marcados com `[Trait("Category", "Integration")]` e `[Trait("Requires", "Docker")]`
- [x] CI/CD: testes Kafka pulados quando `DOCKER_HOST` não disponível

---

### Fase 7 — Sample HelloWorld com Kafka (Baixo)

**Objetivo:** Criar sample funcional demonstrando publish + consume com Kafka.

**Tasks:**

| # | Task | Depende | Estimativa |
|---|------|---------|------------|
| 7.1 | Adicionar `samples/HelloWorld.Kafka/HelloWorld.Kafka.csproj` | Fase 5 | 10 min |
| 7.2 | Referenciar `CorePulse.Core` + `CorePulse.Transports.Kafka` | 7.1 | 5 min |
| 7.3 | Adicionar no `CorePulse.slnx` | 7.1 | 5 min |
| 7.4 | Criar `Program.cs` com `UseKafkaTransport` | 7.1 | 20 min |
| 7.5 | Criar `OrderCreated` message + `OrderCreatedConsumer` | 7.1 | 15 min |
| 7.6 | Configurar `appsettings.json` com bootstrap.servers | 7.1 | 10 min |
| 7.7 | Adicionar `docker-compose.yml` com Kafka + Zookeeper/KRaft local | 7.1 | 20 min |
| 7.8 | README com instruções de execução | 7.1 | 15 min |

**Total estimado:** ~1h 40min

**Critérios de aceite:**
- [x] `dotnet run` no sample com `docker compose up` prévio funciona end-to-end
- [x] Mensagem publicada → consumida → ack → log de confirmação
- [x] `docker-compose.yml` com Kafka (usando KRaft, sem Zookeeper)
- [x] README documenta pré-requisitos e passo-a-passo

---

## 5. Resumo de Esforço

| Fase | Nome | Esforço | Depêndencias | Riscos |
|------|------|---------|--------------|--------|
| 1 | Pacote e dependências | **Baixo** (~1h 25min) | — | Nenhum |
| 2 | Producer | **Médio** (~4h) | Fase 1 | Serialização com ISerializer; idempotência Kafka |
| 3 | Consumer | **Médio** (~6h 15min) | Fase 2 | Loop de consume thread-safe; rebalance handling |
| 4 | Topology | **Baixo** (~2h 25min) | Fase 2 | Configuração de tópicos por EndpointKind |
| 5 | Transport + Extensions | **Médio** (~3h 35min) | Fases 2,3,4 | Registro DI; integração ConsumerHost |
| 6 | Testes Testcontainers | **Alto** (~8h 30min) | Fases 2,3,4,5 | Docker disponível; lentidão do container |
| 7 | Sample HelloWorld | **Baixo** (~1h 40min) | Fase 5 | Documentação |
| | **Total** | | | **~28h (3-4 sprints)** |

### Dependências entre fases

```
Fase 1 ──► Fase 2 ──► Fase 3 ──► Fase 5 ──► Fase 7
              │                     ▲
              ▼                     │
            Fase 4 ────────────────┘
              │
              ▼
            Fase 6
```

---

## 6. Riscos e Mitigações

| Risco | Impacto | Probabilidade | Mitigação |
|-------|---------|---------------|-----------|
| **Kafka requer Docker para testes** | Testes de integração não rodam sem Docker | Alta | CI/CD condicional: `[Trait("Requires", "Docker")]`; fallback para mock do `IAdminClient` |
| **Serialização/deserialização com ISerializer existente** | `ISerializer.Serialize<T>` retorna `byte[]` — compatível com Kafka `Message.Value` | Baixa | Kafka aceita `byte[]` nativamente; sem necessidade de `ISerializer<T>` do Confluent |
| **Consumer group id e offset management** | Offset commit errado causa perda ou duplicação de mensagens | Média | `EnableAutoCommit=false` + commit síncrono explícito + testes de ack/nack |
| **Rebalance handling** | Partições reassignadas durante consumo podem causar duplicatas | Média | `OnPartitionsRevoked` → commit pendente; `OnPartitionsAssigned` → log |
| **librdkafka nativo (binário não gerenciado)** | Falha em plataformas não suportadas pelo Confluent.Kafka | Baixa | Confluent.Kafka suporta Windows/Linux/macOS x64/arm64 |
| **Thread de consume bloqueante** | `Consumer.Consume(ct)` é bloqueante — pode travar shutdown | Média | `Consume(ct)` com cancellation token; `Task.Run` para loop |
| **Tamanho de mensagem (1MB default Kafka)** | Mensagens > 1MB são rejeitadas | Média | Documentar limite; `MaxMessageSizeBytes` em capabilities; config `message.max.bytes` |

---

## 7. Detalhamento de Arquivos

### 7.1 `KafkaOptions.cs`

```csharp
namespace CorePulse.Transports.Kafka;

public sealed class KafkaOptions
{
    public string BootstrapServers { get; set; } = "localhost:9092";
    public string GroupId { get; set; } = "corepulse";
    public string ClientIdPrefix { get; set; } = "corepulse";
    public int PrefetchCount { get; set; } = 100;
    public int MaxConcurrentConsumers { get; set; } = Environment.ProcessorCount * 2;
    public bool EnableIdempotence { get; set; } = true;
    public string AutoOffsetReset { get; set; } = "latest";
    public int FlushTimeoutSeconds { get; set; } = 5;
    public int TopicReplicationFactor { get; set; } = 1;
    public Dictionary<EndpointKind, TopicSettings> TopicDefaults { get; set; } = new()
    {
        [EndpointKind.Event] = new TopicSettings { Partitions = 3, CleanupPolicy = "delete", RetentionMs = 604_800_000 },
        [EndpointKind.Command] = new TopicSettings { Partitions = 1, CleanupPolicy = "compact", MinCompactionLagMs = 0 },
        [EndpointKind.Request] = new TopicSettings { Partitions = 1, CleanupPolicy = "delete" },
        [EndpointKind.Reply] = new TopicSettings { Partitions = 1, CleanupPolicy = "delete", RetentionMs = 86_400_000 },
    };

    public sealed class TopicSettings
    {
        public int Partitions { get; set; } = 1;
        public string CleanupPolicy { get; set; } = "delete";
        public long RetentionMs { get; set; } = -1;
        public long MinCompactionLagMs { get; set; } = -1;
    }
}
```

### 7.2 `KafkaCapabilities.cs`

```csharp
internal sealed class KafkaCapabilities : TransportCapabilities
{
    public override bool SupportsPublisherConfirms => true;
    public override bool SupportsPubSub => true;
    public override bool SupportsPartitions => true;
    public override long MaxMessageSizeBytes => 1 * 1024 * 1024; // 1 MB (default Kafka)
}
```

### 7.3 `KafkaTransportExtensions.cs`

```csharp
public static class KafkaTransportExtensions
{
    public static ICorePulseConfig UseKafkaTransport(
        this ICorePulseConfig config,
        Action<KafkaOptions>? configure = null)
    {
        var options = new KafkaOptions();
        configure?.Invoke(options);
        config.Services.AddSingleton(options);
        config.Services.AddSingleton<NamingConvention>(_ => NamingConvention.KebabCase);
        config.Services.AddSingleton<KafkaConnectionManager>();
        config.Services.AddSingleton<ITransport, KafkaTransport>();
        config.TransportType = TransportType.Kafka;
        return config;
    }
}
```

### 7.4 `KafkaConnectionManager.cs`

```csharp
public sealed class KafkaConnectionManager : IAsyncDisposable
{
    private readonly KafkaOptions _options;
    private readonly ILogger<KafkaConnectionManager> _logger;

    private IProducer<string, byte[]>? _producer;
    private IAdminClient? _adminClient;

    // Pool de consumers por group.id
    private readonly ConcurrentDictionary<string, IConsumer<string, byte[]>> _consumers = new();

    public IProducer<string, byte[]> GetProducer();
    public IConsumer<string, byte[]> GetConsumer(string groupId, string clientId);
    public IAdminClient GetAdminClient();

    public async ValueTask DisposeAsync();
}
```

### 7.5 `KafkaProducer.cs` — PublishAsync Essencial

```csharp
public async Task<DeliveryReceipt> PublishAsync<TEvent>(IPublishContext<TEvent> context, CancellationToken ct)
    where TEvent : Message, IEvent
{
    var producer = _connectionManager.GetProducer();
    var topic = _naming.TopicName(context.Destination.Name);
    var body = _serializer.Serialize(context.Message);

    var kafkaMessage = new Message<string, byte[]>
    {
        Key = $"{typeof(TEvent).FullName}:{context.MessageId}",
        Value = body,
        Headers = new Headers
        {
            { "x-correlation-id", Encoding.UTF8.GetBytes(context.CorrelationId.ToString()) },
            { "x-message-type", Encoding.UTF8.GetBytes(typeof(TEvent).FullName) },
            { "x-message-id", Encoding.UTF8.GetBytes(context.MessageId.ToString()) },
        }
    };

    // Headers custom do contexto
    foreach (var key in context.Headers.Keys)
    {
        var val = context.Headers.GetOrNull(key);
        if (val is not null)
            kafkaMessage.Headers.Add(key, Encoding.UTF8.GetBytes(val));
    }

    var result = await producer.ProduceAsync(topic, kafkaMessage, ct);
    var tag = new DeliveryTag($"{result.Topic}:{result.Partition}:{result.Offset}", result.Offset.Value);
    return new DeliveryReceipt(tag, confirmed: true);
}
```

### 7.6 `KafkaConsumerChannel.cs` — Ack/Nack

```csharp
public Task AcknowledgeAsync(DeliveryTag tag, CancellationToken ct)
{
    if (_currentResult is not null && tag == _lastDeliveryTag)
    {
        _consumer.Commit(_currentResult);
        _logger.LogDebug("Committed offset {Offset} for {Topic}", tag, Endpoint.Name);
    }
    return Task.CompletedTask;
}

public Task NackAsync(DeliveryTag tag, bool requeue, string? reason, CancellationToken ct)
{
    if (tag.Sequence.HasValue && tag == _lastDeliveryTag)
    {
        if (requeue)
        {
            var offset = new Offset(tag.Sequence.Value);
            var tpo = new TopicPartitionOffset(Endpoint.Name, _lastPartition, offset);
            _consumer.Seek(tpo);
            _logger.LogWarning("Seek back to {Offset} for requeue: {Reason}", tag, reason);
        }
        else
        {
            _consumer.Commit(_currentResult);
            _logger.LogWarning("Skipped offset {Offset} (no requeue): {Reason}", tag, reason);
        }
    }
    return Task.CompletedTask;
}
```

### 7.7 `KafkaTopologyPlanner.cs` — DeclareEndpointAsync Essencial

```csharp
public async Task DeclareEndpointAsync(EndpointSpec spec, CancellationToken ct)
{
    var admin = _connectionManager.GetAdminClient();
    var topicName = _naming.TopicName(spec.Name);
    var settings = _options.TopicDefaults.GetValueOrDefault(spec.Kind, _options.TopicDefaults[EndpointKind.Event]);

    try
    {
        await admin.CreateTopicsAsync(new[]
        {
            new TopicSpecification
            {
                Name = topicName,
                NumPartitions = settings.Partitions,
                ReplicationFactor = _options.TopicReplicationFactor,
                Configs = BuildConfig(settings),
            }
        }, new CreateTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(30) });
    }
    catch (CreateTopicsException ex) when (ex.Error.Code == ErrorCode.TopicAlreadyExists)
    {
        // Idempotente — tópico já existe
    }
}
```

---

## 8. Extensões Futuras (Fora do Escopo)

- **Transactional producer** para outbox exactly-once com Kafka Transactions
- **Compacted topics** para event sourcing / state snapshots
- **Kafka Streams** integrado para processamento stateful
- **Schema Registry** com Avro/Protobuf
- **Particionamento customizado** por chave de domínio (ex.: `OrderId`)
- **Multi-cluster** — failover entre clusters Kafka
- **Kafka Connect** sink/source connectors

---

## 9. Checklist de Qualidade

### Por Fase

- [ ] Fase 1: `dotnet build` limpo, projeto no `.slnx`
- [ ] Fase 2: Producer publica com idempotência, headers propagados, `DisposeAsync` com `Flush`
- [ ] Fase 3: Consumer loop event-driven, ack commita offset, nack(requeue) faz seek, nack(no-requeue) skip
- [ ] Fase 4: Tópicos criados com configuração por `EndpointKind`, idempotente
- [ ] Fase 5: `UseKafkaTransport` funcional, `TransportType.Kafka` adicionado
- [ ] Fase 6: 12+ testes de integração rodando contra Testcontainers.Kafka
- [ ] Fase 7: Sample HelloWorld.Kafka funcional com docker-compose

### Global

- [ ] Nenhuma dependência para `CorePulse.Core` ou outros transports
- [ ] `InternalsVisibleTo` para testes
- [ ] XML docs em todas as classes públicas
- [ ] Segue padrão de nomenclatura dos transports existentes
- [ ] README.md no pacote NuGet
