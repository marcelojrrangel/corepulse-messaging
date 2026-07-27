# 🔒 Relatório Final de Auditoria de Segurança e Hardening — CorePulse

**Data:** 27/07/2026  
**Versão analisada:** 1.0.0-preview.1  
**Escopo:** `D:\projetos\net\CorePulse`  
**Classificação:** 🔴 Crítico | 🟠 Alto | 🟡 Médio | 🟢 Baixo

---

## Sumário Executivo

| Categoria | Total | 🔴 Crítico | 🟠 Alto | 🟡 Médio | 🟢 Baixo |
|---|---|---|---|---|---|
| Exposição de Secrets | 3 | 1 | 1 | 1 | 0 |
| Logging Seguro | 3 | 0 | 2 | 1 | 0 |
| Validação de Inputs / APIs | 3 | 0 | 1 | 1 | 1 |
| Dependências Vulneráveis | 2 | 1 | 1 | 0 | 0 |
| Headers de Propagação | 3 | 0 | 0 | 3 | 0 |
| Injeção de Código / Type Safety | 1 | 0 | 0 | 1 | 0 |
| Proteção contra Nack Bomb / DoS | 1 | 0 | 0 | 1 | 0 |
| **Total** | **16** | **2** | **5** | **9** | **1** |

---

## ✅ Melhorias desde a auditoria anterior (21/07/2026)

| ID | Problema | Status | Evidência |
|---|---|---|---|
| C-01 | Connection string Azure Service Bus hardcoded | ✅ Corrigido | `AzureSbOptions.cs` agora usa `string.Empty` e documenta configuração externa |
| D-01 | `NU1901-NU1904` no `Directory.Build.props` | ✅ Corrigido | `Directory.Build.props` contém apenas `CS1591` no `NoWarn` |
| I-01 | Dashboard sem autenticação | ✅ Parcialmente corrigido | `DashboardOptions.RequireAuthentication` + `ApiKey` implementados via endpoint filter |

---

## 🔴 1. Exposição de Secrets

### 🔴 C-01: Credenciais RabbitMQ `guest/guest` ainda são defaults

**Arquivo:** `src/CorePulse.Transports.RabbitMQ/RabbitMqOptions.cs:14-15`

**Evidência:**
```csharp
public string Username { get; set; } = "guest";
public string Password { get; set; } = "guest";
```

**Impacto:** Credenciais padrão hardcoded ensinam má prática e permitem que a aplicação conecte com credenciais fracas se não sobrescritas. Em produção, isso pode levar a autenticação com credenciais conhecidas ou falhas silenciosas de configuração.

**Recomendação:**
```csharp
public string Username { get; set; } = string.Empty;
public string Password { get; set; } = string.Empty;
```
E validar no `RabbitMqConnectionManager`:
```csharp
if (string.IsNullOrWhiteSpace(options.Username) || string.IsNullOrWhiteSpace(options.Password))
    throw new InvalidOperationException("RabbitMQ Username and Password must be configured.");
```

---

### 🟠 C-02: Certificate Passphrase em `RabbitMqOptions.Tls` sem proteção

**Arquivo:** `src/CorePulse.Transports.RabbitMQ/RabbitMqOptions.cs:39`

**Evidência:**
```csharp
public string? CertPassphrase { get; set; }
```

**Impacto:** Passphrase permanece como `string` imutável em memória, sem `SecureString` ou zeroização. Pode ser extraída de dumps de memória.

**Recomendação:** Consumir via `IConfiguration`/Key Vault e, se necessário, usar `GCHandle` + `Span<byte>` para zerar após criar o `SslOption`.

---

### 🟡 C-03: Connection strings de Outbox/Inbox em Options sem proteção

**Arquivos:**
- `src/CorePulse.Abstractions/Outbox/OutboxOptions.cs`
- `src/CorePulse.Abstractions/Inbox/InboxOptions.cs`

**Evidência:** Propriedades `ConnectionString` do tipo `string` expostas via Options; sem `[Protected]` ou binding seguro.

**Impacto:** Connection strings podem ser logadas ou expostas em endpoints de configuração.

**Recomendação:** Usar `IConfiguration.GetConnectionString()` e evitar expor `ConnectionString` diretamente em classes públicas de Options; marcar como `internal` ou injetar via `IConfiguration`.

---

## 🟠 2. Logging Seguro

### 🟠 L-01: `ex.Message` enviado como Nack reason ao broker

**Arquivo:** `src/CorePulse.Core/Consumers/ConsumerHost.cs:228-241`

**Evidência:**
```csharp
await channel.NackAsync(delivered.Tag, requeue: true,
    reason: ex.Message, cancellationToken: stoppingToken);
// ...
reason: $"Max attempts ({_maxDeliveryAttempts}) exceeded: {ex.Message}",
```

**Impacto:** Mensagens de exceção podem conter connection strings, SQL, tokens, paths internos ou stack traces parciais. Esse texto é enviado ao broker (RabbitMQ/Kafka) e aparece em DLQs, monitores e logs centralizados.

**Recomendação:** Criar `ExceptionClassifier.Sanitize(Exception)` que remove padrões de secrets e use apenas o tipo da exceção + mensagem genérica:
```csharp
reason: $"Consumer error: {ex.GetType().Name}";
```

---

### 🟠 L-02: `activity.SetStatus(ActivityStatusCode.Error, ex.Message)` propaga exceção para OpenTelemetry

**Arquivo:** `src/CorePulse.Core/Diagnostics/TelemetryFilter.cs:49,104,169`

**Evidência:**
```csharp
activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
```

**Impacto:** `ex.Message` é exportado como tag de span/activity. Se a exceção contiver dados sensíveis, eles vazam para backends de tracing (Jaeger, Zipkin, OTLP).

**Recomendação:** Usar mensagem sanitizada ou apenas o tipo da exceção:
```csharp
activity?.SetStatus(ActivityStatusCode.Error, $"Error: {ex.GetType().Name}");
activity?.AddException(ex); // Avaliar se deve ser removido ou sanitizado
```

---

### 🟡 L-03: CLI engole exceções silenciosamente

**Arquivo:** `src/CorePulse.Tools.Cli/CorePulseHttpClient.cs:25,35,45,55`

**Evidência:**
```csharp
catch { return null; }
```

**Impacto:** Exceções de rede, parsing ou HTTP são suprimidas. Dificulta detecção de falhas e possíveis tentativas de ataque.

**Recomendação:** Logar exceção em `Debug`/`Verbose` e retornar resultado de erro estruturado.

---

## 🟠 3. Validação de Inputs / APIs

### 🟠 I-01: Dashboard `/health` e `/outbox` ainda expõem informações sem autenticação quando `RequireAuthentication=false`

**Arquivo:** `src/CorePulse.Dashboard/DashboardEndpointExtensions.cs:23-55`

**Evidência:**
```csharp
var options = context.HttpContext.RequestServices.GetService(typeof(DashboardOptions)) as DashboardOptions;
if (options is { RequireAuthentication: true } && !string.IsNullOrEmpty(options.ApiKey))
{
    // ... auth
}
return await next(context);
```

**Impacto:** Por default, `RequireAuthentication=false`, então `/health` e `/outbox` são públicos. Health endpoint expõe versão, transport type, outbox/inbox habilitados. Isso facilita reconhecimento de alvo (information disclosure).

**Recomendação:** Inverter o default para `RequireAuthentication = true` e/ou exigir `ApiKey` quando o dashboard for exposto publicamente. Documentar claramente que o dashboard deve ser protegido por firewall ou API key.

---

### 🟡 I-02: Endpoint `/outbox` expõe metadata sensível

**Arquivo:** `src/CorePulse.Dashboard/DashboardEndpointExtensions.cs:57-76`

**Evidência:** Expõe `Id`, `MessageId`, `Endpoint`, `Type`, `State`, `DispatchAttempts`, `CreatedAt` de todas as mensagens pendentes do outbox.

**Impacto:** Informações de fluxo interno de mensagens disponíveis para qualquer um que acessar o dashboard.

**Recomendação:** Proteger `/outbox` e `/outbox/replay/{id:guid}` com autenticação e rate limiting. Considerar paginação e limitar campos expostos.

---

### 🟢 I-03: API key comparação `key != options.ApiKey` sem timing-safe

**Arquivo:** `src/CorePulse.Dashboard/DashboardEndpointExtensions.cs:30`

**Evidência:**
```csharp
if (!context.HttpContext.Request.Headers.TryGetValue("X-CorePulse-Key", out var key) ||
    key != options.ApiKey)
```

**Impacto:** Comparação de string padrão pode ser vulnerável a timing attack, embora o risco seja baixo em cenários práticos com chaves fortes.

**Recomendação:** Usar comparação de bytes constante:
```csharp
CryptographicOperations.FixedTimeEquals(
    Encoding.UTF8.GetBytes(key),
    Encoding.UTF8.GetBytes(options.ApiKey));
```

---

## 🟠 4. Dependências Vulneráveis

### 🔴 D-01: Marten 8.0.0 — CVE-2026-45288 (SQL Injection)

**Arquivo:** `Directory.Packages.props:58`

**Evidência:**
```xml
<PackageVersion Include="Marten" Version="8.0.0" />
```

**Impacto:** CVE-2026-45288, classificação CVSS 9.8 CRÍTICA. A API de full-text search do Marten interpola o parâmetro `regConfig` diretamente em SQL sem parametrização. Se a aplicação expuser esse parâmetro a input não confiável, permite SQL injection no PostgreSQL, incluindo DDL, exfiltração e negação de serviço.

**Recomendação:**
```xml
<PackageVersion Include="Marten" Version="8.37.0" />
```
Versão `8.37.0` corrige a vulnerabilidade (JasperFx/marten#4343).

---

### 🟠 D-02: Projeto `CorePulse.Storage.Marten` suprime `NU1904`

**Arquivo:** `src/CorePulse.Storage.Marten/CorePulse.Storage.Marten.csproj:13`

**Evidência:**
```xml
<NoWarn>$(NoWarn);CA1510;CA1822;CA1859;CA1848;CA1873;CS8601;NU1904</NoWarn>
```

**Impacto:** `NU1904` é o aviso de vulnerabilidade NuGet de severidade crítica. Suprimi-lo no projeto de storage impede que o build/CI falhe com a CVE do Marten, escondendo o risco.

**Recomendação:** Remover `NU1904` do `NoWarn` do projeto.

---

### 🟡 D-03: Pacotes .NET 10.0.0 e OpenTelemetry em versão preview/beta

**Arquivo:** `Directory.Packages.props`

**Evidência:**
- `Microsoft.Extensions.*` versão `10.0.0`
- `Microsoft.EntityFrameworkCore.*` versão `10.0.0`
- `System.Text.Json` versão `10.0.0`
- `OpenTelemetry.Exporter.Prometheus.AspNetCore` versão `1.16.0-beta.1`

**Impacto:** Versões preview/beta podem conter bugs de segurança não corrigidos. Risco médio pois são pacotes Microsoft bem estabelecidos, mas beta indica API instável.

**Recomendação:** Avaliar migração para versões estáveis (9.0.x) assim que possível. Para Prometheus, usar versão estável do OpenTelemetry.

---

## 🟡 5. Headers de Propagação

### 🟡 H-01: Baggage de mensagens propagado para `Activity.Current` sem sanitização

**Arquivo:** `src/CorePulse.Core/Diagnostics/TelemetryFilter.cs:131-138`

**Evidência:**
```csharp
foreach (var part in baggageStr.Split(','))
{
    var eq = part.IndexOf('=');
    if (eq > 0)
        Activity.Current.AddBaggage(part[..eq].Trim(), part[(eq + 1)..].Trim());
}
```

**Impacto:** Qualquer header `baggage` malicioso pode propagar PII, tokens ou dados sensíveis para OpenTelemetry spans e logs estruturados.

**Recomendação:**
1. Criar whitelist de chaves baggage permitidas
2. Validar tamanho máximo total do header (ex: 8192 bytes)
3. Sanitizar valores removendo padrões de secrets

---

### 🟡 H-02: `traceparent` propagado sem validação W3C

**Arquivo:** `src/CorePulse.Core/Diagnostics/TelemetryFilter.cs:127,149-153`

**Evidência:**
```csharp
var traceparent = context.Headers.GetOrNull(HeaderNames.Traceparent);
// ...
if (traceparent is not null && Activity.Current is not null)
    activity.SetParentId(traceparent);
```

**Impacto:** String do header é usada sem validar formato W3C. Header inválido ou muito longo pode causar exceções ou comportamento indefinido.

**Recomendação:** Validar com `ActivityContext.TryParse()` ou regex W3C:
```csharp
if (ActivityContext.TryParse(traceparent, tracestate, out var context))
    activity.SetParentId(context.TraceId, context.SpanId, context.TraceFlags);
```

---

### 🟡 H-03: Headers de mensagem não têm limite de tamanho

**Arquivo:** `src/CorePulse.Abstractions/Primitives/Headers.cs`

**Evidência:** `Headers` é um `Dictionary<string, string>` sem limite de tamanho. `HeadersBuilder.Add()` não valida tamanho de chave/valor.

**Impacto:** Headers muito grandes podem causar exceções de memória ou rejeição no broker (RabbitMQ ~16KB total headers; Kafka ~1MB mensagem).

**Recomendação:** Adicionar validação em `HeadersBuilder.Add()`:
```csharp
const int MaxKeyLength = 128;
const int MaxValueLength = 4096;
if (key.Length > MaxKeyLength) throw new ArgumentException($"Header key exceeds {MaxKeyLength} chars");
if (value.Length > MaxValueLength) throw new ArgumentException($"Header value exceeds {MaxValueLength} chars");
```

---

## 🟡 6. Injeção de Código / Type Safety

### 🟡 DI-01: `Type.GetType(messageTypeName)` sem validação de assembly

**Arquivo:** `src/CorePulse.Core/Outbox/OutboxDispatcher.cs:16-18`

**Evidência:**
```csharp
var messageType = Type.GetType(messageTypeName);
if (messageType is null)
    throw new InvalidOperationException($"Cannot resolve message type '{messageTypeName}'");
```

**Impacto:** Se o banco de dados de outbox for comprometido, um atacante pode inserir um `messageTypeName` que resolve para um tipo arbitrário no AppDomain, possibilitando ativação de código malicioso.

**Recomendação:** Validar o assembly do tipo resolvido:
```csharp
var messageType = Type.GetType(messageTypeName, throwOnError: false);
if (messageType is null || !IsAllowedAssembly(messageType.Assembly))
    throw new InvalidOperationException($"Cannot resolve message type '{messageTypeName}'");
```

---

## 🟡 7. Proteção contra Nack Bomb / DoS

### 🟡 N-01: InMemoryTransport permite Nack requeue infinito sem backoff

**Arquivo:** `src/CorePulse.Transports.InMemory/Transport/InMemoryTransport.cs:187-192`

**Evidência:**
```csharp
if (requeue)
{
    var redelivered = new DeliveredMessage(msg.Body, msg.Headers, msg.Tag, msg.Endpoint,
        redeliveryCount: msg.RedeliveryCount + 1, receivedAt: _clock.Now);
    _queue.Enqueue(redelivered);
}
```

**Impacto:** Uma mensagem que sempre falha no consumidor é reenfileirada imediatamente, incrementando `RedeliveryCount` indefinidamente. O ConsumerHost usa `RedeliveryCount` para controle de tentativas, mas o InMemory requeue não respeita `maxDeliveryAttempts` — apenas o ConsumerHost o faz. Em testes, isso é aceitável; em produção com InMemory (raro), pode causar loop de CPU.

**Recomendação:** InMemoryTransport deve respeitar um limite de redeliveries ou mover para DLQ após N tentativas. Adicionar teste de redelivery limit.

---

## 📋 Plano de Ação Priorizado

| Prioridade | ID | Ação | Esforço | Owner |
|---|---|---|---|---|
| 🔴 Crítico | D-01 | Atualizar Marten para `8.37.0` ou superior | 15 min | Dev |
| 🔴 Crítico | D-02 | Remover `NU1904` do `NoWarn` do `CorePulse.Storage.Marten.csproj` | 5 min | Dev |
| 🟠 Alto | C-01 | Remover defaults `guest/guest` do `RabbitMqOptions` e validar no startup | 30 min | Dev |
| 🟠 Alto | I-01 | Tornar `RequireAuthentication=true` default no Dashboard ou documentar firewall obrigatório | 30 min | Dev |
| 🟠 Alto | L-01 | Sanitizar `ex.Message` antes de enviar como Nack reason | 1h | Dev |
| 🟠 Alto | L-02 | Sanitizar mensagens de exceção em tags de OpenTelemetry | 1h | Dev |
| 🟡 Médio | C-02 | Proteger `CertPassphrase` em `RabbitMqOptions.Tls` | 1h | Dev |
| 🟡 Médio | C-03 | Revisar exposição de `ConnectionString` em Outbox/Inbox Options | 1h | Dev |
| 🟡 Médio | I-02 | Proteger `/outbox` e `/outbox/replay` com auth e rate limiting | 1h | Dev |
| 🟡 Médio | H-01 | Implementar whitelist e sanitização de baggage | 1h | Dev |
| 🟡 Médio | H-02 | Validar formato W3C de `traceparent` | 30 min | Dev |
| 🟡 Médio | H-03 | Adicionar limites de tamanho em headers | 30 min | Dev |
| 🟡 Médio | DI-01 | Validar assembly do tipo resolvido em `OutboxDispatcher` | 30 min | Dev |
| 🟡 Médio | N-01 | Limitar redeliveries no `InMemoryTransport` | 30 min | Dev |
| 🟢 Baixo | I-03 | Usar `CryptographicOperations.FixedTimeEquals` para comparação de API key | 15 min | Dev |
| 🟢 Baixo | L-03 | Logar exceções na CLI em modo Debug | 15 min | Dev |

---

## 🛠️ Verificações Realizadas

- ✅ `dotnet build CorePulse.slnx -c Release` executado com sucesso
- ✅ `dotnet list CorePulse.slnx package --vulnerable --include-transitive` executado
- ✅ `Directory.Build.props` auditado: `NoWarn` não contém `NU1901-NU1904`
- ✅ Código fonte dos principais arquivos de segurança inspecionado
- ✅ GitHub Advisory GHSA-vmw2-qwm8-x84c consultado

---

## 📌 Nota sobre Exposição Pública

O projeto **não está seguro para exposição pública** até que os itens críticos e altos sejam corrigidos, especialmente:

1. **CVE-2026-45288 em Marten 8.0.0** — deve ser corrigida imediatamente.
2. **Dashboard desprotegido por default** — expõe health, outbox e permite replay.
3. **RabbitMQ com credenciais padrão** — risco de autenticação fraca.
4. **Nack reasons e logs contêm `ex.Message`** — risco de vazamento de secrets.

---

**Auditoria concluída em 27/07/2026 por Hermes Agent**
*16 achados: 2 críticos, 5 altos, 9 médios, 1 baixo*
