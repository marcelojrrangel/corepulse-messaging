# Plano de Reorganização dos Exemplos do CorePulse

> **Projeto:** CorePulse Framework (.NET 10)
> **Data:** 2026-07-21
> **Autor:** Hermes Agent / Nous Research
> **Base:** D:\projetos\net\CorePulse\exemplos\

---

## Sumário Executivo

Os exemplos atuais (HelloWorld, HelloWorldKafka, troca-transporte) cobrem ~30% das
capacidades do CorePulse. Este plano propõe uma estrutura revisada com 7 exemplos
progressivos, corrigindo inconsistências e adicionando cobertura para Outbox, Inbox,
Retry/CircuitBreaker, OpenTelemetry, Request/Reply, AOT e scripts de smoke-test.

---

## 1. Diagnóstico dos Exemplos Atuais

| Exemplo | Problemas | Severidade |
|---------|-----------|------------|
| **HelloWorld** | Dockerfile referencia `samples/` (deveria ser `exemplos/`) | 🔴 Bloqueante p/ Docker |
| | docker-compose.yml declara RabbitMQ+Postgres+Jaeger mas app só usa InMemory | 🟡 Confuso |
| | Não usa Outbox, Inbox, nem OpenTelemetry | 🟡 Gap educacional |
| | `POST /test` usa `MessageBus.Publish` síncrono (sem Outbox) | 🟢 Cosmético |
| **HelloWorldKafka** | Sem docker-compose.yml nem Dockerfile | 🔴 Bloqueante p/ Docker |
| | Sem consumidores separados em arquivos próprios (tudo no Program.cs) | 🟢 Cosmético |
| | Sem OpenTelemetry, Dashboard com métricas reais | 🟡 Gap educacional |
| **troca-transporte** | README excelente, mas sem smoke-test | 🟢 Cosmético |
| | Dockerfile não copia src/CorePulse.Dashboard (não há Dashboard) | 🟢 Cosmético |
| | Sem dependência do CorePulse.Storage.EFCore | 🟢 Esperado |

---

## 2. Estrutura de Diretórios Proposta

```
exemplos/
├── README.md                        # Índice geral com matriz de funcionalidades
├── smoke-tests/                     # Scripts de smoke-test compartilhados
│   ├── 00-run-docker.sh             # Helper: sobe infraestrutura comum
│   ├── 01-hello-world.sh
│   ├── 02-hello-world-rabbitmq.sh
│   ├── 03-outbox.sh
│   ├── 04-resiliencia.sh
│   ├── 05-telemetria.sh
│   ├── 06-request-reply.sh
│   ├── 07-aot.sh
│   └── lib.sh                       # Funções compartilhadas (curl, asserts)
│
├── docker/                          # Dockerfiles e docker-compose compartilhados
│   ├── Dockerfile.infra             # Estágio build+deps multi-projeto (genérico)
│   └── docker-compose.infra.yml     # Postgres + RabbitMQ + Kafka + Jaeger + Prometheus
│
├── 01-HelloWorld/                   # 🟢 Simples: InMemory, sem dependências externas
│   ├── Program.cs
│   ├── Messages/OrderCreated.cs
│   ├── Consumers/OrderCreatedConsumer.cs
│   ├── Models/MessageCounter.cs
│   ├── CorePulse.Exemplo.HelloWorld.csproj
│   ├── Properties/launchSettings.json
│   ├── Dockerfile
│   ├── docker-compose.yml           # Só app + (opcional) Jaeger
│   ├── appsettings.json
│   └── README.md
│
├── 02-HelloWorld-RabbitMQ/          # 🟡 Intermediário: RabbitMQ real
│   ├── Program.cs
│   ├── Messages/OrderCreated.cs
│   ├── Consumers/OrderCreatedConsumer.cs
│   ├── Models/MessageCounter.cs
│   ├── CorePulse.Exemplo.HelloWorldRabbitMQ.csproj
│   ├── Dockerfile
│   ├── docker-compose.yml           # App + RabbitMQ + Jaeger
│   ├── appsettings.json
│   └── README.md
│
├── 03-Outbox-Inbox/                 # 🟡 Intermediário: Outbox + Inbox com Postgres
│   ├── Program.cs
│   ├── Messages/
│   ├── Consumers/
│   ├── Data/AppDbContext.cs         # DbContext customizado (herda CorePulseDbContext)
│   ├── CorePulse.Exemplo.OutboxInbox.csproj
│   ├── Dockerfile
│   ├── docker-compose.yml           # App + Postgres + RabbitMQ + Jaeger
│   ├── appsettings.json
│   ├── README.md
│   └── Migrations/                  # EF Core migrations para outbox/inbox
│
├── 04-Resiliencia/                  # 🔴 Avançado: Retry, CircuitBreaker, RateLimiter, DLQ
│   ├── Program.cs
│   ├── Messages/
│   ├── Consumers/ (com falha simulada para demonstrar retry/CB)
│   ├── CorePulse.Exemplo.Resiliencia.csproj
│   ├── Dockerfile
│   ├── docker-compose.yml           # App + RabbitMQ + Postgres + Jaeger
│   ├── appsettings.json
│   └── README.md
│
├── 05-Telemetria/                   # 🔴 Avançado: OpenTelemetry + Dashboard + CLI
│   ├── Program.cs
│   ├── Messages/
│   ├── Consumers/
│   ├── CorePulse.Exemplo.Telemetria.csproj
│   ├── Dockerfile
│   ├── docker-compose.yml           # App + RabbitMQ + Postgres + Jaeger + Prometheus
│   ├── prometheus.yml               # Config do Prometheus
│   ├── appsettings.json
│   └── README.md
│
├── 06-RequestReply/                 # 🔴 Avançado: Request/Reply pattern
│   ├── Program.cs                   # Producer + Consumer com request/reply
│   ├── Messages/
│   ├── Consumers/
│   ├── CorePulse.Exemplo.RequestReply.csproj
│   ├── Dockerfile
│   ├── docker-compose.yml
│   ├── appsettings.json
│   └── README.md
│
├── 07-AOT/                          # 🟣 Extremo: Native AOT publish
│   ├── Program.cs
│   ├── Messages/
│   ├── Consumers/
│   ├── CorePulse.Exemplo.Aot.csproj
│   ├── Dockerfile.alpine            # Dockerfile otimizado para AOT
│   ├── docker-compose.yml
│   ├── appsettings.json
│   └── README.md
│
├── troca-transporte/                # 🟢 MANTER (já bom, só ajustes)
│   ├── Program.cs
│   ├── troca-transporte.csproj
│   ├── Dockerfile
│   ├── docker-compose.yml
│   ├── azure-sb-config.json
│   ├── Properties/launchSettings.json
│   └── README.md
│
├── HelloWorldKafka/                 # 🔴 REMOVER (substituído pelo 02-HelloWorld-RabbitMQ + conceito coberto no troca-transporte)
│
├── HelloWorld/                      # 🔴 REMOVER (substituído pelo 01-HelloWorld reorganizado)
│
└── docker/                          # Compose compartilhado para CI/infra
    ├── docker-compose.ci.yml
    └── Dockerfile.ci
```

---

## 3. Catálogo de Exemplos — O Que Cada Um Demonstra

### 3.1 `01-HelloWorld` — **InMemory Transport** (P0 - Prioridade Máxima)

| Aspecto | Detalhe |
|---------|---------|
| **Transporte** | InMemory (zero dependências externas) |
| **Conceitos** | `AddCorePulse()`, `UseInMemoryTransport()`, `AddConsumer()`, `IMessageBus.Publish()` |
| **Mensagens** | `Message`, `IEvent` — record selado |
| **Consumer** | `IConsumer<T>` com LoggerMessage pattern |
| **Dashboard** | `AddCorePulseDashboard()` + `MapCorePulseDashboard()` — health checks, status |
| **Endpoint** | `POST /orders` + `GET /stats` |
| **Docker** | Dockerfile multi-stage + docker-compose com app apenas |
| **Esforço** | ⏱️ 2h (reorganizar arquivos existentes, corrigir paths, adicionar README) |
| **Depende de** | Nada |

**Correções necessárias no HelloWorld atual:**
1. `Dockerfile` linha 6: `samples/HelloWorld/` → `exemplos/01-HelloWorld/`
2. `docker-compose.yml`: remover RabbitMQ, Postgres e Jaeger (app InMemory não precisa)
3. Adicionar `appsettings.json` com `Logging` config
4. Separar modelos em pasta `Models/`
5. Renomear namespace para `CorePulse.Exemplos.HelloWorld`

---

### 3.2 `02-HelloWorld-RabbitMQ` — **RabbitMQ Transport** (P0)

| Aspecto | Detalhe |
|---------|---------|
| **Transporte** | RabbitMQ (docker: rabbitmq:3.13-management-alpine) |
| **Conceitos** | `UseRabbitMqTransport()`, `RabbitMqOptions` (Host, PublisherConfirms, PrefetchCount) |
| **Topologia** | Criação automática via `ITopologyPlanner` |
| **Publisher Confirms** | `RabbitMqOptions.PublisherConfirms = true` |
| **Consumer Channel** | Bounded channel com graceful drain |
| **Dashboard** | Métricas reais de transporte |
| **Docker** | App + RabbitMQ + Jaeger |
| **Esforço** | ⏱️ 3h (novo projeto, copiar estrutura do HelloWorld, trocar transporte, configurar) |
| **Depende de** | 01-HelloWorld |

---

### 3.3 `03-Outbox-Inbox` — **Outbox + Inbox Patterns** (P1)

| Aspecto | Detalhe |
|---------|---------|
| **Transporte** | RabbitMQ |
| **Outbox** | `AddEfCoreOutbox()` com Postgres — dispatch transactional outbox |
| **Inbox** | `AddEfCoreInbox()` — dedup exactly-once via InboxFilter |
| **Banco** | Postgres 16, `CorePulseDbContext`, `Npgsql` |
| **Migrations** | Script SQL ou migrations EF Core para `cp_outbox_messages` e `cp_inbox_messages` |
| **Dispatcher** | `OutboxDispatcherService` (BackgroundService) |
| **Retention** | `OutboxRetentionService` — purge automático de mensagens dispatched |
| **Dashboard** | Visualização do outbox backlog, replay de mensagens dead |
| **CLI** | `dotnet run -- outbox inspect`, `outbox replay` |
| **Esforço** | ⏱️ 5h (configurar EF Core + Postgres + migrations + testes end-to-end) |
| **Depende de** | 02-HelloWorld-RabbitMQ |

---

### 3.4 `04-Resiliencia` — **Retry, CircuitBreaker, RateLimiter, DLQ** (P1)

| Aspecto | Detalhe |
|---------|---------|
| **Transporte** | RabbitMQ |
| **RetryFilter** | `RetryPolicy.Exponential` com jitter — configurar `RetryPolicyBuilder` |
| **CircuitBreaker** | `CircuitBreakerOptions { Threshold: 5, Cooldown: 30s }` |
| **RateLimiter** | `RateLimiterOptions { MaxConcurrent: 10, QueueLimit: 50 }` |
| **DLQ** | `DlqFilter` + `IDlqRouter` — mensagens falhas vão para DLQ |
| **DLX** | Dead Letter Exchange nativa do RabbitMQ configurada pelo transport |
| **Replay** | Dashboard + CLI para inspecionar DLQ e republicar |
| **Consumer** | Consumer com falha simulada (50% de erro) para demonstrar retry/CB |
| **Esforço** | ⏱️ 6h (configurar filtros, consumer com falha, testes de resiliência) |
| **Depende de** | 03-Outbox-Inbox |

---

### 3.5 `05-Telemetria` — **OpenTelemetry + Dashboard Avançado + CLI** (P1)

| Aspecto | Detalhe |
|---------|---------|
| **Transporte** | RabbitMQ + Postgres (Outbox) |
| **Tracing** | `AddCorePulseTelemetry()` com OTLP exporter → Jaeger |
| **Métricas** | Prometheus exporter em `/corepulse/metrics` |
| **ActivitySources** | `CorePulse.Messaging`, `CorePulse.Outbox`, `CorePulse.Inbox` |
| **Meters** | Contadores de publish, consume, retry, DLQ, outbox backlog |
| **Dashboard** | Página HTML com status, health checks, métricas live |
| **CLI** | `doctor` valida conexão broker + OTLP, `metrics` exibe live |
| **Infra** | Jaeger all-in-one + Prometheus + Grafana (opcional) |
| **Esforço** | ⏱️ 4h (configurar OTel, exporters, dashboard avançado, prometheus.yml) |
| **Depende de** | 04-Resiliencia |

---

### 3.6 `06-RequestReply` — **Request/Reply Pattern** (P2)

| Aspecto | Detalhe |
|---------|---------|
| **Transporte** | RabbitMQ |
| **Conceitos** | `IMessageBus.CreateRequestClient<TReq, TReply>()`, `IRequest<TReply>`, `IReply` |
| **Fluxo** | Cliente HTTP → envia request → consumer processa → reply é publicado na fila de resposta |
| **Timeout** | `RequestClientOptions.Timeout` |
| **Falha** | Simular timeout e falha de request |
| **Esforço** | ⏱️ 3h (implementar request/reply, mensagens IRequest/IReply, consumer com reply) |
| **Depende de** | 02-HelloWorld-RabbitMQ |

---

### 3.7 `07-AOT` — **Native AOT Publish** (P2)

| Aspecto | Detalhe |
|---------|---------|
| **Transporte** | RabbitMQ (ou InMemory para simplicidade) |
| **Conceitos** | `<PublishAot>true</PublishAot>`, `JsonSerializerContext`, trimmagem |
| **Docker** | `mcr.microsoft.com/dotnet/nightly/sdk:10.0-alpine-aot` + `chiseled` runtime |
| **Restrições** | Sem reflexão, sem geração dinâmica de código |
| **Esforço** | ⏱️ 4h (configurar AOT, resolver problemas de trimmagem, Dockerfile otimizado) |
| **Depende de** | 01-HelloWorld |

---

### 3.8 `troca-transporte` — **Manter e Ajustar** (P0 - Já existe)

| Aspecto | Detalhe |
|---------|---------|
| **Transporte** | RabbitMQ / Kafka / Azure Service Bus (selecionável via env) |
| **Ajustes** | Adicionar `smoke-test` script, verificar paths do Dockerfile |
| **Esforço** | ⏱️ 1h (ajustes menores + smoke-test) |
| **Depende de** | Nada |

---

## 4. O Que Remover

| Exemplo | Motivo |
|---------|--------|
| `HelloWorld/` | Substituído por `01-HelloWorld/` (organizado, corrigido, com README) |
| `HelloWorldKafka/` | Conceito coberto pelo `troca-transporte` (que demonstra Kafka + troca entre transportes) |

---

## 5. Correções Detalhadas nos Existentes

### 5.1 HelloWorld → 01-HelloWorld

**Problema:** `docker-compose.yml` tem RabbitMQ + Postgres + Jaeger mas app usa InMemory.
**Solução:** docker-compose.yml simplificado — só o app + healthcheck básico.

```yaml
# docker-compose.yml (01-HelloWorld)
services:
  app:
    build:
      context: ../..
      dockerfile: exemplos/01-HelloWorld/Dockerfile
    ports:
      - "8080:8080"
    environment:
      ASPNETCORE_URLS: http://0.0.0.0:8080
```

**Problema:** `Dockerfile` linha 6 referencia `samples/HelloWorld/` (caminho antigo).
**Solução:** Atualizar para `exemplos/01-HelloWorld/`.

### 5.2 troca-transporte

**Problema:** Dockerfile não copia Dashboard, mas não precisa (não tem Dashboard).
**Solução:** Nenhuma — está correto. Apenas adicionar script smoke-test.

**Problema:** `depends_on` do `app` está em `azure-sb` com `condition: service_started` — pode falhar se SQL Server não estiver pronto.
**Solução:** Adicionar `condition: service_healthy` no `mssql` e colocar `restart: on-failure` no `azure-sb`.

### 5.3 Dockerfile Path Generalizado

Todos os Dockerfiles seguem o mesmo padrão multi-estágio:

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props ./
COPY src/CorePulse.Abstractions/ src/CorePulse.Abstractions/
COPY src/CorePulse.Core/ src/CorePulse.Core/
COPY src/CorePulse.Transports.RabbitMQ/ src/CorePulse.Transports.RabbitMQ/
COPY src/CorePulse.Storage.EFCore/ src/CorePulse.Storage.EFCore/      # quando aplicável
COPY src/CorePulse.Dashboard/ src/CorePulse.Dashboard/                # quando aplicável
COPY exemplos/<NOME>/ exemplos/<NOME>/
RUN dotnet restore exemplos/<NOME>/<NOME>.csproj
RUN dotnet publish exemplos/<NOME>/<NOME>.csproj -c Release -f net10.0 -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
ENTRYPOINT ["dotnet", "<NOME>.dll"]
```

---

## 6. docker-compose e Dockerfile por Exemplo

### 6.1 Matriz de Serviços

| Exemplo | App | RabbitMQ | Postgres | Kafka | Jaeger | Prometheus | SQL Server |
|---------|-----|----------|----------|-------|--------|------------|------------|
| 01-HelloWorld | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ | ❌ |
| 02-HelloWorld-RabbitMQ | ✅ | ✅ | ❌ | ❌ | ✅ (opcional) | ❌ | ❌ |
| 03-Outbox-Inbox | ✅ | ✅ | ✅ | ❌ | ✅ | ❌ | ❌ |
| 04-Resiliencia | ✅ | ✅ | ✅ | ❌ | ✅ | ❌ | ❌ |
| 05-Telemetria | ✅ | ✅ | ✅ | ❌ | ✅ | ✅ | ❌ |
| 06-RequestReply | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |
| 07-AOT | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ | ❌ |
| troca-transporte | ✅ | ✅ | ❌ | ✅ | ❌ | ❌ | ✅ (p/ ASB) |

### 6.2 Dockerfile Compartilhado (infra)

Para reduzir duplicação, criar `exemplos/docker/Dockerfile.infra` com estágio de build
genérico que aceita `--build-arg EXAMPLE=01-HelloWorld` para determinar qual exemplo
compilar. Cada exemplo teria um Dockerfile específico APENAS se tiver dependências
únicas (como AOT).

**Proposta:** Manter Dockerfiles individuais em cada exemplo (mais claro para o
usuário final), mas criar um `docker-compose.ci.yml` compartilhado em `exemplos/docker/`
para a pipeline CI que constrói todos os exemplos.

---

## 7. Scripts de Smoke-Test

### 7.1 Estrutura

```
exemplos/smoke-tests/
├── lib.sh                  # Funções compartilhadas
├── 00-setup-infra.sh       # Sobe infraestrutura comum (docker network, etc.)
├── 01-hello-world.sh       # Testa 01-HelloWorld
├── 02-hello-world-rabbitmq.sh
├── 03-outbox.sh
├── 04-resiliencia.sh
├── 05-telemetria.sh
├── 06-request-reply.sh
├── 07-aot.sh
└── run-all.sh              # Executa todos em sequência
```

### 7.2 Funcionamento do `lib.sh`

```bash
#!/usr/bin/env bash
set -euo pipefail

RED='\033[0;31m'; GREEN='\033[0;32m'; NC='\033[0m'

assert_status() {
    local url=$1 expected=$2
    local actual
    actual=$(curl -s -o /dev/null -w "%{http_code}" "$url" 2>/dev/null || echo "000")
    if [ "$actual" != "$expected" ]; then
        echo -e "${RED}FAIL${NC}: $url → $actual (expected $expected)"
        return 1
    fi
    echo -e "${GREEN}PASS${NC}: $url → $actual"
}

assert_body() {
    local url=$1 expected=$2
    local body
    body=$(curl -s "$url" 2>/dev/null || echo "")
    if ! echo "$body" | grep -q "$expected"; then
        echo -e "${RED}FAIL${NC}: $url body missing '$expected'"
        return 1
    fi
    echo -e "${GREEN}PASS${NC}: $url body contains '$expected'"
}

post_json() {
    local url=$1 data=$2 expected=${3:-202}
    local actual
    actual=$(curl -s -o /dev/null -w "%{http_code}" -X POST "$url" \
        -H "Content-Type: application/json" -d "$data" 2>/dev/null || echo "000")
    if [ "$actual" != "$expected" ]; then
        echo -e "${RED}FAIL${NC}: POST $url → $actual (expected $expected)"
        return 1
    fi
    echo -e "${GREEN}PASS${NC}: POST $url → $actual"
}

wait_for_http() {
    local url=$1 timeout=${2:-60}
    for i in $(seq 1 "$timeout"); do
        if curl -sf "$url" >/dev/null 2>&1; then
            return 0
        fi
        sleep 1
    done
    echo -e "${RED}TIMEOUT${NC}: $url not ready after ${timeout}s"
    return 1
}
```

### 7.3 Exemplo de Script: `01-hello-world.sh`

```bash
#!/usr/bin/env bash
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
source "$SCRIPT_DIR/lib.sh"

echo "=== Smoke Test: 01-HelloWorld (InMemory) ==="

cd "$SCRIPT_DIR/../01-HelloWorld"

# Build
echo "Building..."
dotnet build -c Release --nologo -q

# Start app in background
dotnet run -c Release --no-build --urls http://localhost:5001 &
APP_PID=$!
trap "kill $APP_PID 2>/dev/null" EXIT

wait_for_http "http://localhost:5001/corepulse/health" 30

# Test health endpoint
assert_status "http://localhost:5001/corepulse/health" 200
assert_body "http://localhost:5001/corepulse/health" "healthy"

# Test POST /orders
post_json "http://localhost:5001/orders" \
    '{"orderId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","customerName":"John","total":99.99}' \
    202

# Test GET /stats
assert_body "http://localhost:5001/stats" "published"

# Test POST /test (batch)
post_json "http://localhost:5001/test" "{}" 200

echo -e "\n${GREEN}All tests passed!${NC}"
```

### 7.4 Testes Específicos por Exemplo

| Exemplo | Validações |
|---------|-----------|
| 01-HelloWorld | Health OK, POST /orders → 202, GET /stats, POST /test |
| 02-HelloWorld-RabbitMQ | Health OK, POST /orders → 202, consumer log contém "Order received" |
| 03-Outbox-Inbox | Outbox enqueue → dispatch, GET /corepulse/outbox count > 0, replay funciona |
| 04-Resiliencia | Falha simulada → retry visível nos logs, circuit breaker abre após N falhas, mensagem vai pra DLQ |
| 05-Telemetria | Jaeger UI (16686) tem traces, GET /corepulse/metrics (Prometheus) responde |
| 06-RequestReply | Request → Reply com dados corretos, timeout gera erro esperado |
| 07-AOT | Binário nativo compila e executa, health check responde |
| troca-transporte | Funciona com RabbitMQ, Kafka, ASB (3 execuções separadas) |

---

## 8. Ordem de Implementação

```
Fase 0 — Correções Urgentes (2h)
├── Corrigir paths HelloWorld (Dockerfile, docker-compose.yml)
├── Adicionar smoke-tests básicos para HelloWorld e troca-transporte
└── Criar exemplos/docker/ e scripts compartilhados

Fase 1 — Fundamentos (P0) (6h)
├── 01-HelloWorld — reorganizar, appsettings, README
├── 02-HelloWorld-RabbitMQ — novo exemplo cópia do HelloWorld + RabbitMQ
└── Ajustes troca-transporte (healthcheck SQL Server)

Fase 2 — Padrões de Mensageria (P1) (11h)
├── 03-Outbox-Inbox — EF Core + Postgres + OutboxDispatcher + InboxFilter
└── 04-Resiliencia — RetryFilter + CircuitBreaker + RateLimiter + DLQ

Fase 3 — Observabilidade (P1) (4h)
└── 05-Telemetria — OpenTelemetry + Jaeger + Prometheus + CLI integrado

Fase 4 — Padrões Avançados (P2) (7h)
├── 06-RequestReply — IRequest/IReply + RequestClient
└── 07-AOT — Native AOT publish + Dockerfile chiseled

Fase 5 — Smoke-Tests Completos (P2) (4h)
├── Scripts de smoke-test para todos os exemplos
├── run-all.sh para CI
└── Documentação da pipeline
```

---

## 9. Estimativa de Esforço Total

| Fase | Horas | Descrição |
|------|-------|-----------|
| Fase 0 | 2h | Correções urgentes + infra compartilhada |
| Fase 1 | 6h | Fundamentos (01, 02, ajustes troca-transporte) |
| Fase 2 | 11h | Padrões (03, 04) |
| Fase 3 | 4h | Telemetria (05) |
| Fase 4 | 7h | Avançados (06, 07) |
| Fase 5 | 4h | Smoke-tests completos + CI |
| **Total** | **34h** | ~4-5 dias de desenvolvimento |

### Riscos e Mitigações

| Risco | Probabilidade | Impacto | Mitigação |
|-------|--------------|---------|-----------|
| .NET 10 SDK instável (preview) | Média | Alto | Testar com `global.json` fixando versão |
| Docker no Windows (paths MSYS) | Alta | Médio | Usar paths relativos Unix-style nos Dockerfiles |
| ASB Emulator lento para iniciar | Alta | Baixo | Documentar timeout; tests ASB separados |
| Kafka não disponível localmente | Média | Médio | troca-transporte usa docker; 02 usa RabbitMQ (mais simples) |
| Outbox migrations quebram | Baixa | Alto | Script SQL incluído + validação em smoke-test |

---

## 10. Anexo: Modelo de README para Cada Exemplo

Cada exemplo deve ter README.md com:

```markdown
# [Nome do Exemplo]

## O que este exemplo demonstra
- [Feature 1]
- [Feature 2]

## Pré-requisitos
- .NET 10 SDK
- Docker (para infraestrutura)
- [Outros]

## Como executar

### Apenas o app (sem dependências)
```bash
dotnet run --project exemplos/<NOME>
```

### Com Docker (recomendado)
```bash
docker compose -f exemplos/<NOME>/docker-compose.yml up -d
```

## Como testar
```bash
# Comandos curl para validar o fluxo
```

## Funcionalidades demonstradas
| Funcionalidade | Arquivo | Descrição |
|----------------|---------|-----------|
| Transporte | Program.cs | Configuração do transporte |
| Consumer | Consumers/X.cs | Processamento de mensagens |
| ... | ... | ... |

## Estrutura de arquivos
```
<NOME>/
├── Program.cs
├── ... (lista de arquivos)
└── README.md
```
```

---

## 11. Anexo: Script SQL para Migrations Outbox/Inbox

```sql
-- Outbox messages table
CREATE TABLE IF NOT EXISTS cp_outbox_messages (
    id UUID PRIMARY KEY,
    message_id TEXT NOT NULL,
    correlation_id TEXT,
    endpoint TEXT NOT NULL,
    type TEXT NOT NULL,
    payload BYTEA NOT NULL,
    headers_json TEXT,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    dispatched_at TIMESTAMPTZ,
    dispatch_attempts INT NOT NULL DEFAULT 0,
    last_error TEXT,
    state INT NOT NULL DEFAULT 0,
    scheduled_for TIMESTAMPTZ
);

CREATE INDEX idx_cp_outbox_state ON cp_outbox_messages(state, scheduled_for)
    WHERE state = 0;

-- Inbox messages table
CREATE TABLE IF NOT EXISTS cp_inbox_messages (
    message_id TEXT NOT NULL,
    endpoint TEXT NOT NULL,
    consumer_id TEXT,
    received_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    processed_at TIMESTAMPTZ,
    state INT NOT NULL DEFAULT 0,
    PRIMARY KEY (message_id, endpoint)
);
```

---

## 12. Critérios de Aceitação

- [ ] Cada exemplo compila com `dotnet build -c Release`
- [ ] Cada exemplo executa com `dotnet run`
- [ ] Cada docker-compose sobe sem erros
- [ ] Smoke-tests passam em ambiente limpo (sem cache)
- [ ] README de cada exemplo tem instruções precisas
- [ ] `troca-transporte` funciona com RabbitMQ, Kafka e ASB
- [ ] Outbox persiste e dispatcha mensagens para o broker
- [ ] Inbox deduplica mensagens exatamente-uma-vez
- [ ] Retry/CircuitBreaker são visíveis nos logs
- [ ] OpenTelemetry exporta traces para Jaeger
- [ ] Dashboard mostra dados reais (não placeholders)
- [ ] CLI `doctor` + `outbox inspect` funcionam contra app rodando
