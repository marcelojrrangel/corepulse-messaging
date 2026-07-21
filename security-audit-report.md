# 🔒 Relatório de Auditoria de Segurança — CorePulse

**Data:** 21/07/2026  
**Versão analisada:** 1.0.0-preview.1  
**Escopo:** `D:\projetos\net\CorePulse`  
**Classificação:** 🔴 Crítico | 🟠 Alto | 🟡 Médio | 🟢 Baixo

---

## Sumário Executivo

| Categoria | Total | 🔴 Crítico | 🟠 Alto | 🟡 Médio | 🟢 Baixo |
|---|---|---|---|---|---|
| Exposição de Secrets | 5 | 2 | 1 | 2 | 0 |
| Logging Seguro | 5 | 0 | 2 | 3 | 0 |
| Validação de Inputs | 4 | 0 | 1 | 2 | 1 |
| Dependências Vulneráveis | 3 | 0 | 1 | 1 | 1 |
| Headers de Propagação | 3 | 0 | 0 | 3 | 0 |
| Injeção de Dependências | 2 | 0 | 0 | 1 | 1 |
| **Total** | **22** | **2** | **5** | **12** | **3** |

---

## 🔴 1. Exposição de Secrets / Connection Strings

### 🔴 C-01: Connection String do Azure Service Bus hardcoded no código-fonte

**Arquivo:** `src/CorePulse.Transports.AzureServiceBus/AzureSbOptions.cs:7`  
**Evidência:**
```csharp
public string ConnectionString { get; set; } = "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";
```
**Impacto:** A connection string com `SharedAccessKey` é o valor *default* da propriedade. Se um desenvolvedor esquecer de configurar via `configure` callback, a aplicação usará essa string hardcoded — que contém um placeholder, mas o padrão ensina a expor credenciais em código compilado. O mesmo padrão é repetido em:
- `exemplos/troca-transporte/Program.cs:63`: `?? "Endpoint=sb://localhost;..."`

**Recomendação:** Remova o valor default. Use `string.Empty` e force lançamento de exceção se não configurado. Adicione `[Required]` e validação no startup.

---

### 🔴 C-02: Credenciais RabbitMQ default (guest/guest) hardcoded

**Arquivo:** `src/CorePulse.Transports.RabbitMQ/RabbitMqOptions.cs:14-15`  
**Evidência:**
```csharp
public string Username { get; set; } = "guest";
public string Password { get; set; } = "guest";
```
**Impacto:** Username/password `guest` são as credenciais padrão do RabbitMQ, mas colocá-las como default no código-fonte ensina uma má prática. Em produção, `guest` só conecta via localhost — mas se o default não for sobrescrito, o sistema operará com credenciais frágeis.

**Recomendação:** Remova os defaults. Faça a validação lançar `InvalidOperationException` se `Username`/`Password` não forem configurados. Melhor ainda: consuma via `IConfiguration` com segredo do Key Vault / environment.

---

### 🟠 C-03: Certificate Passphrase em TlsOptions sem proteção

**Arquivo:** `src/CorePulse.Transports.RabbitMQ/RabbitMqOptions.cs:38-39`  
**Evidência:**
```csharp
public sealed class TlsOptions {
    public string? CertPath { get; set; }
    public string? CertPassphrase { get; set; }
}
```
**Impacto:** `CertPassphrase` fica em memória como `string` simples (imutável, sem `SecureString`). Nunca é limpo após uso.  

**Recomendação:** Consumir a passphrase via `IConfiguration` com referência a cofre de segredos. Considere usar `GCHandle` para zerar o buffer após uso no `ConnectionFactory`.

---

### 🟡 C-04: ConnectionString do Outbox/Inbox via Options sem criptografia

**Arquivos:**
- `src/CorePulse.Storage.EFCore/EfCoreOutboxExtensions.cs:17`
- `src/CorePulse.Storage.EFCore/EfCoreInboxExtensions.cs:17`
- `src/CorePulse.Abstractions/Outbox/OutboxOptions.cs:8`
- `src/CorePulse.Abstractions/Inbox/InboxOptions.cs:8`

**Evidência:** `OutboxOptions.ConnectionString` e `InboxOptions.ConnectionString` são strings simples, sem `[Protected]` ou referência a `IConfiguration` com `DataProtection`.

**Recomendação:** Consumir connection strings via `IConfiguration.GetConnectionString()` e considerar `IDataProtector` para proteger em repouso.

---

### 🟡 C-05: Docker-compose expõe senha PostgreSQL em plain text

**Arquivo:** `exemplos/HelloWorld/docker-compose.yml:43`  
**Evidência:**
```yaml
environment:
  ConnectionStrings__CorePulse: "Host=postgres;Database=corepulse;Username=corepulse;Password=corepulse"
```
**Impacto:** Apenas exemplo local, mas normaliza a prática de colocar senhas em variáveis de ambiente de forma literal. Ideal é usar segredos do Docker Swarm ou `.env` ignorado pelo git (o `.gitignore` já inclui `.env` — correto).

**Recomendação:** Documentar o uso de segredos Docker (`docker secret`) ou `.env` em produção. O `.gitignore` já protege `.env` — ok.

---

## 🟠 2. Logging Seguro

### 🟠 L-01: Mensagens de exceção completas enviadas como Nack reason ao broker

**Arquivo:** `src/CorePulse.Core/Consumers/ConsumerHost.cs:228-241`  
**Evidência:**
```csharp
await channel.NackAsync(delivered.Tag, requeue: true,
    reason: ex.Message, cancellationToken: stoppingToken);
// ...
reason: $"Max attempts ({_maxDeliveryAttempts}) exceeded: {ex.Message}",
```
**Impacto:** `ex.Message` pode conter connection strings, tokens de acesso, SQL, paths internos, ou stack traces parciais. Esse texto é enviado ao broker e pode aparecer em dead-letter queues, monitores, logs centralizados.

**Recomendação:** Use `ExceptionClassifier` para categorizar e sanitizar a mensagem antes de logar/enviar. Crie um método `SanitizeExceptionMessage(Exception ex)` que remove padrões de secrets (`Password=.*;`, `SharedAccessKey=.*`, etc).

---

### 🟠 L-02: Exception.ToString() não sanitizado em logs de alto nível

**Arquivos:**
- `src/CorePulse.Core/Outbox/OutboxDispatcherService.cs:89` — `_logger.LogWarning(ex, ...)`
- `src/CorePulse.Core/Outbox/OutboxDispatcherService.cs:98` — `_logger.LogError(...)`
- `src/CorePulse.Transports.RabbitMQ/RabbitMqConsumerChannel.cs:131` — `_logger.LogError(ex, ...)`
- `src/CorePulse.Transports.RabbitMQ/RabbitMqConnectionManager.cs:107` — `_logger.LogWarning(ex, ...)`

**Impacto:** `LogWarning(ex, ...)` e `LogError(ex, ...)` formatam `ex.ToString()` que inclui stack trace, inner exceptions e parâmetros. Pode vazar secrets se uma exceção for disparada durante a construção de um cliente (connection string inválida, etc).

**Recomendação:** Configure o `ILogger` com regras de redação (`AddFilter` com sanitizer, ou use um enricher que filtre padrões de secrets). Implemente `IExceptionClassifier` que sanitize mensagens antes do log.

---

### 🟡 L-03: Erro de conexão RabbitMQ loga host mas não credenciais — OK mas incompleto

**Arquivo:** `src/CorePulse.Transports.RabbitMQ/RabbitMqConnectionManager.cs:72`  
**Evidência:**
```csharp
_logger.LogInformation("Connecting to RabbitMQ: {Hosts}", ...);
```
**Veredito:** Hosts são logados sem credenciais — prática correta. Mas note que a string de conexão em si não é logada em nenhum lugar. ✅

---

### 🟡 L-04: AzureSbTransport não sanitiza erro no `ProcessErrorAsync`

**Arquivo:** `src/CorePulse.Transports.AzureServiceBus/AzureSbConsumerChannel.cs:97`  
**Evidência:**
```csharp
_logger.LogError(args.Exception, "Azure SB consume error on {Path}", args.EntityPath);
```
**Impacto:** Exceções do Azure SDK podem conter detalhes da conexão.

**Recomendação:** Sanitizar a mensagem antes de logar.

---

### 🟡 L-05: CLI captura exceções silenciosamente (`catch { }`)

**Arquivo:** `src/CorePulse.Tools.Cli/CorePulseHttpClient.cs:24,36,44,55`  
**Evidência:**
```csharp
catch { return null; }
```
**Impacto:** Engole exceções sem log. Pode mascarar ataques ou falhas no endpoint.

**Recomendação:** Ao menos logar em modo debug ou verbose.

---

## 🟠 3. Validação de Inputs nas APIs REST

### 🟠 I-01: Dashboard sem autenticação — `RequireAuthentication` não implementado

**Arquivo:** `src/CorePulse.Dashboard/DashboardOptions.cs:7`  
**Evidência:**
```csharp
public bool RequireAuthentication { get; set; }
```
**Impacto:** A propriedade `RequireAuthentication` existe nas opções mas **nunca é verificada** em nenhum endpoint do dashboard. O método `DashboardEndpointExtensions.MapCorePulseDashboard()` não tem:
- `[Authorize]`
- `UseAuthentication()`
- Validação de `options.RequireAuthentication`
- CSRF protection

Qualquer pessoa com acesso à rede pode: ler outbox, fazer replay de mensagens, ver health info.

**Recomendação:** Implementar verificação de `RequireAuthentication` com:
```csharp
if (options.RequireAuthentication)
    group.RequireAuthorization();
```
E adicionar `app.UseAuthentication();` na pipeline.

---

### 🟡 I-02: Endpoint `/corepulse/outbox` expõe metadata sensível sem autenticação

**Arquivo:** `src/CorePulse.Dashboard/DashboardEndpointExtensions.cs:45-64`  
**Evidência:** Expõe `Id`, `MessageId`, `Endpoint`, `Type`, `State`, `DispatchAttempts`, `CreatedAt` de todas as mensagens pendentes do outbox. Informação que ajuda um atacante a entender o fluxo de mensagens.

**Recomendação:** Adicionar autenticação ou ao menos rate limiting.

---

### 🟡 I-03: Endpoint `/outbox/replay/{id:guid}` permite manipular estado do outbox sem auth

**Arquivo:** `src/CorePulse.Dashboard/DashboardEndpointExtensions.cs:66-77`  
**Evidência:** Endpoint POST que chama `MarkDeadAsync()` — essencialmente um "replay" que pode ser usado para DoS (marcar mensagens como dead repetidamente).

**Recomendação:** Adicionar autenticação e validação de ownership da operação.

---

### 🟢 I-04: CLI aceita path arbitrário em `--project` — baixo risco

**Arquivos:**
- `src/CorePulse.Tools.Cli/Program.cs:310-311`
- `src/CorePulse.Tools.Cli/Program.cs:385-386`

**Evidência:**
```csharp
var projectDir = settings.Project ?? Directory.GetCurrentDirectory();
```
**Impacto:** A CLI é uma ferramenta de desenvolvedor (não exposta como serviço). O risco de path traversal é mínimo porque o usuário já controla o terminal.

**Recomendação:** Validar que o diretório existe antes de operar. Já faz `Directory.GetFiles(projectDir, "*.csproj")` que falharia naturalmente.

---

## 🟠 4. Dependências Vulneráveis

### 🟠 D-01: Avisos de vulnerabilidade NuGet (NU1901-NU1904) suprimidos globalmente

**Arquivo:** `Directory.Build.props:39`  
**Evidência:**
```xml
<NoWarn>$(NoWarn);CS1591;NU1901;NU1902;NU1903;NU1904</NoWarn>
```
**Impacto:** Todas as vulnerabilidades conhecidas em pacotes NuGet são silenciadas. `dotnet build` não reportará CVEs. Um pacote com CVE crítica não será bloqueado no CI. Isso anula o `AnalysisLevel=latest-recommended`.

**Recomendação:**
```xml
<!-- REMOVA NU1901-NU1904 do NoWarn. Mantenha CS1591 apenas. -->
<NoWarn>$(NoWarn);CS1591</NoWarn>
```
Adicionar step de auditoria no CI:
```yaml
- run: dotnet list package --vulnerable --include-transitive
```

---

### 🟡 D-02: Pacotes .NET 10.0.0 e OpenTelemetry em versão beta

**Evidência:**
- `Microsoft.Extensions.*` versão `10.0.0` — .NET 10 ainda não lançado oficialmente (preview)
- `OpenTelemetry.Exporter.Prometheus.AspNetCore` versão `1.16.0-beta.1`

**Impacto:** Versões preview/beta podem conter bugs de segurança não corrigidos. Risco médio pois são pacotes Microsoft/bem estabelecidos, mas beta indica API instável.

**Recomendação:** Avaliar se versões estáveis (9.0.x) cobrem as necessidades. Para Prometheus, usar versão estável.

---

### 🟢 D-03: Dependências com versões estáveis e atuais

**Veredito:** A maioria dos pacotes está em versões recentes (mid-2026):
- Confluent.Kafka 2.6.1 ✅
- RabbitMQ.Client 7.0.0 ✅
- StackExchange.Redis 2.8.24 ✅
- xUnit 2.9.3 ✅
- Marten 8.0.0 ✅
- FluentAssertions 7.2.0 ✅

Nenhuma CVE pública de alto impacto nestas versões até a data da auditoria.

---

## 🟡 5. Headers de Propagação

### 🟡 H-01: Baggage de mensagens propagado para Activity.Current sem sanitização

**Arquivo:** `src/CorePulse.Core/Diagnostics/TelemetryFilter.cs:131-138`  
**Evidência:**
```csharp
var baggageStr = context.Headers.GetOrNull(HeaderNames.Baggage);
if (baggageStr is not null && Activity.Current is not null)
{
    foreach (var part in baggageStr.Split(','))
    {
        var eq = part.IndexOf('=');
        if (eq > 0)
            Activity.Current.AddBaggage(part[..eq].Trim(), part[(eq + 1)..].Trim());
    }
}
```
**Impacto:** Qualquer header `baggage` recebido em uma mensagem é adicionado como baggage do Activity atual. Se uma mensagem maliciosa incluir baggage com chaves como `credit-card=4111111111111111` ou `internal-token=abc123`, esses dados serão propagados para:
- OpenTelemetry spans exportados
- Logs estruturados
- Sistema de tracing distribuído

**Recomendação:**
1. Criar uma **whitelist** de chaves baggage permitidas
2. Validar tamanho máximo total do baggage header (ex: 8192 bytes)
3. Sanitizar valores removendo padrões de secrets

---

### 🟡 H-02: Traceparent/Tracestate propagados sem validação W3C

**Arquivo:** `src/CorePulse.Core/Diagnostics/TelemetryFilter.cs:127-129,149-153`  
**Evidência:**
```csharp
var traceparent = context.Headers.GetOrNull(HeaderNames.Traceparent);
// ...
activity.SetParentId(traceparent);
```
**Impacto:** `SetParentId()` recebe string do header sem validar formato W3C (`00-{trace-id}-{span-id}-{flags}`). Um header inválido pode causar exceções ou comportamento indefinido. Pode ser vetor de ataque se o header for muito longo.

**Recomendação:** Validar formato W3C antes de usar. Usar `ActivityContext.TryParse()` se disponível.

---

### 🟡 H-03: Headers de mensagem não têm limite de tamanho

**Arquivo:** `src/CorePulse.Abstractions/Primitives/Headers.cs`  
**Evidência:** `Headers` é um `Dictionary<string, string>` sem limite de tamanho. `HeadersBuilder.Add()` não valida tamanho de chave/valor. Headers são propagados para brokers (RabbitMQ/Kafka) que também têm limites (RabbitMQ: ~16KB total headers; Kafka: ~1MB message).

**Recomendação:** Adicionar validação em `HeadersBuilder.Add()`:
```csharp
const int MaxKeyLength = 128;
const int MaxValueLength = 4096;
if (key.Length > MaxKeyLength) throw ...
if (value.Length > MaxValueLength) throw ...
```

---

## 🟡 6. Injeção de Dependências

### 🟡 DI-01: `ICorePulseConfig.Services` expõe IServiceCollection diretamente

**Arquivo:** `src/CorePulse.Abstractions/ICorePulseConfig.cs:7`  
**Evidência:**
```csharp
public interface ICorePulseConfig {
    IServiceCollection Services { get; }
    // ...
}
```
**Impacto:** O método `AddCorePulse(configure)` passa o `IServiceCollection` bruto para o delegate do usuário. Qualquer código dentro do callback pode modificar a DI container arbitrariamente. Isto é normal em frameworks .NET (MassTransit faz o mesmo), mas deve ser documentado que o callback roda em trust total.

**Recomendação:** Documentar no XML doc que o delegate tem acesso total à DI container e deve ser usado apenas por código confiável.

---

### 🟢 DI-02: Scoped consumers com `IServiceScopeFactory` correto

**Arquivo:** `src/CorePulse.Core/Consumers/ConsumerHost.cs:142`  
**Evidência:**
```csharp
using var scope = _scopeFactory.CreateScope();
var consumer = scope.ServiceProvider.GetRequiredService(cache.ConsumerInterfaceType);
```
**Veredito:** Uso correto de escopo por mensagem. `IServiceScopeFactory` injetado corretamente via construtor. ✅

---

## 🔴 7. Outras Vulnerabilidades

### 🟠 O-01: `Type.GetType(messageTypeName)` sem validação pode levar a type confusion

**Arquivo:** `src/CorePulse.Core/Outbox/OutboxDispatcher.cs:22-23`  
**Evidência:**
```csharp
var messageType = Type.GetType(messageTypeName);
if (messageType is null)
    throw new InvalidOperationException(...);
```
**Impacto:** `Type.GetType()` procura no assembly atual e em `mscorlib`. Se o `messageTypeName` não contiver o assembly qualificado, pode resolver para tipo inesperado se um assembly com o mesmo nome existir. Risco baixo porque o dado vem do banco de dados local (não da rede), mas se o banco for comprometido, pode levar a execução de código arbitrário via ativação de tipos.

**Recomendação:** Validar que o assembly resolvido é um assembly CorePulse ou da aplicação. Usar:
```csharp
var messageType = Type.GetType(messageTypeName, throwOnError: false);
if (messageType?.Assembly?.GetName()?.Name != "CorePulse.Abstractions" && ...)
    throw...
```

### 🟡 O-02: Health endpoint expõe configuração interna do sistema

**Arquivo:** `src/CorePulse.Dashboard/DashboardEndpointExtensions.cs:31-43`  
**Evidência:**
```csharp
return new {
    status = "healthy",
    service = "CorePulse",
    version = "1.0.0-preview.1",
    transport = config?.TransportType.ToString() ?? "unknown",
    outbox = config?.IsOutboxEnabled ?? false,
    inbox = config?.IsInboxEnabled ?? false
};
```
**Impacto:** Informações de versão, transport type e configuração de outbox/inbox expostas sem autenticação.

**Recomendação:** Mover para endpoint protegido ou remover detalhes de configuração interna.

---

## 📋 Plano de Ação (Prioritário)

| Prioridade | ID | Ação | Esforço |
|---|---|---|---|
| 🔴 Crítico | C-01 | Remover connection string hardcoded do AzureSbOptions | 30 min |
| 🔴 Crítico | C-02 | Remover credenciais default RabbitMQ | 15 min |
| 🔴 Crítico | D-01 | **Remover NU1901-NU1904 do NoWarn e ativar auditoria de CVEs** | 30 min |
| 🟠 Alto | I-01 | Implementar `RequireAuthentication` no Dashboard | 2h |
| 🟠 Alto | L-01 | Sanitizar exceções antes de enviar como Nack reason | 1h |
| 🟠 Alto | L-02 | Configurar redação de secrets em logs | 2h |
| 🟠 Alto | H-01 | Implementar whitelist de baggage keys | 1h |
| 🟡 Médio | H-02 | Validar formato W3C traceparent | 30 min |
| 🟡 Médio | H-03 | Adicionar limites de tamanho em headers | 30 min |
| 🟡 Médio | C-03 | Consumir passphrase via IConfiguration segura | 1h |
| 🟡 Médio | O-01 | Validar tipo resolvido em OutboxDispatcher | 30 min |
| 🟡 Médio | I-02 | Proteger endpoint `/outbox` com auth | 1h |
| 🟡 Médio | O-02 | Remover detalhes de config do health check | 15 min |

---

**Auditoria concluída em 21/07/2026 por Hermes Agent**  
*22 achados: 2 críticos, 5 altos, 12 médios, 3 baixos*
