# Dashboard

CorePulse inclui um dashboard Blazor RCL para monitoramento em tempo real.

## Configuração

```csharp
builder.Services.AddCorePulseDashboard();
app.MapCorePulseDashboard();
```

## Páginas

| Página | Descrição |
|--------|-----------|
| Home | Visão geral do transporte, armazenamento e uptime |
| Timeline | Visualização do fluxo de mensagens em tempo real |
| Outbox Backlog | Mensagens pendentes e mortas do outbox |
| DLQ | Navegador da fila de mensagens mortas |
| Metrics | Gráficos de mensagens produzidas, consumidas e retry |
