# CorePulse — FAQ de operação: Outbox e Inbox

Origem: as quatro perguntas técnicas que o post sobre dual-write/Outbox
recebeu no LinkedIn em dezembro de 2026. As respostas abaixo separam três
coisas que não devem ser confundidas:

- **No PRD do MVP** — decisão já registrada em `docs/prd.md`;
- **Recomendação operacional** — como operar bem, independente do framework;
- **Roadmap** — evolução planejada, ainda não entregue.

## 1. A tabela do Outbox fica exposta para o suporte ou é só interna?

**Recomendação operacional:** consultável, com acesso controlado.

O valor do Outbox não é só a entrega: é transformar “o registro sumiu” em uma
linha consultável. Status, número de tentativas, último erro e horários contam
a história sem precisar expor o payload inteiro.

Na prática:

- suporte enxerga metadados: `MessageId`, tipo, status, tentativas, erro,
  `CreatedAt`, `DispatchedAt`;
- payload completo fica restrito, porque pode conter dado pessoal ou de negócio;
- nenhuma edição manual de status sem trilha de auditoria — reprocessar é uma
  operação registrada, não um `UPDATE` escondido.

**No PRD do MVP:** CLI (`dotnet-corepulse`) e Dashboard Blazor embarcado são a
superfície de observabilidade e operação, com OpenTelemetry nativo. Ou seja, a
consulta nasce como ferramenta, não como acesso direto e irrestrito à tabela.

## 2. Por quanto tempo guardar o Inbox antes de limpar?

**Recomendação operacional:** retenção maior que a janela de reentrega do
broker, sempre.

Se o Inbox apaga cedo demais, uma mensagem atrasada volta e é processada de
novo — a duplicidade entra pela porta dos fundos. A conta é:

```text
retenção do Inbox  >  janela de reentrega do broker
                    +  janela de replay/redelivery configurada
                    +  margem para operação (feriado, incidente, deploy travado)
```

**No PRD do MVP:** cleanup por retenção configurável, com padrão de 7 dias,
tanto para Outbox quanto para Inbox. Esse padrão é ponto de partida, não
verdade universal: se o seu broker reentrega por mais tempo, ou se você faz
replay de dias, suba a retenção antes de subir em produção.

**Evolução possível:** expiração calculada por mensagem no momento da gravação,
porque cada fluxo tem seu ritmo — um comando financeiro e uma notificação não
precisam viver o mesmo tempo no Inbox.

## 3. Idempotência do consumidor: ID da mensagem ou chave natural do evento?

**No PRD do MVP:** chave do Inbox = `MessageId` (+ `ConsumerId` opcional),
registrada para garantir efeito *exactly-once* sobre entrega *at-least-once*.

**Recomendação operacional:** Outbox sem consumidor idempotente é meia solução.
A publicação pode repetir; o efeito, não. Por isso:

- grave o `MessageId` processado na mesma transação do efeito de negócio,
  sempre que o efeito for no mesmo banco;
- chave natural do evento ajuda como segunda trava, mas nem todo evento tem
  uma confiável — não dependa só dela;
- o mesmo `MessageId` consumido por consumidores diferentes são registros
  diferentes: daí o `ConsumerId` na chave.

## 4. O publicador faz polling ou acorda por notificação do banco? E mensagem que falha sempre?

**No PRD do MVP:** dispatcher como `IHostedService` fazendo polling com
`SKIP LOCKED` (Postgres) / `READPAST` (SQL Server), seguro para múltiplas
instâncias disputando a mesma tabela sem duplicar o envio.

Polling curto com índice parcial resolve a maioria dos casos sem complicar a
operação. Notificação do banco (ou CDC) entra quando a latência aperta — e é
exatamente o que está no **roadmap v2.0** como CDC Outbox, fora do MVP.

**Mensagem que falha repetido:** retry com backoff exponencial e jitter;
esgotadas as tentativas, DLQ com alerta — nunca travando as mensagens
seguintes atrás dela. No PRD, retry/redelivery/DLQ fazem parte do pipeline do
MVP (E4), e a DLQ por fila respeita o `x-death` do RabbitMQ (E2).

## Resumo em uma tabela

| Pergunta | Resposta curta | Onde está |
| --- | --- | --- |
| Outbox exposto ao suporte? | Metadados sim, payload restrito, via CLI/Dashboard | Recomendação + PRD (CLI/Dashboard, OTel) |
| Retenção do Inbox? | Maior que reentrega + replay + margem; padrão de 7 dias é só partida | PRD E5/E6 + recomendação |
| Chave de idempotência? | `MessageId` (+ `ConsumerId`), na transação do efeito | PRD E6 |
| Polling ou notificação? | Polling `SKIP LOCKED`/`READPAST` no MVP; CDC na v2.0 | PRD E5 + roadmap |
| Falha repetida? | Retry com jitter, depois DLQ com alerta, sem travar a fila | PRD E2/E4 |

---

*Perguntas reais de quem já sofreu com dual-write em produção valem mais que
qualquer FAQ inventado. Se a sua dúvida de operação não está aqui, abra uma
issue.*
