# CorePulse.Dashboard

Blazor dashboard and health check endpoints for CorePulse.

## Endpoints

- `GET /corepulse/health` - JSON health status
- `GET /corepulse/health/ready` - readiness check
- `GET /corepulse/health/live` - liveness check
- `GET /corepulse/` - HTML dashboard page

## Usage

```csharp
builder.Services.AddCorePulseDashboard();
// ...
app.MapCorePulseDashboard();
```
