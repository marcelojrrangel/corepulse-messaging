# CorePulse.Dashboard

Blazor Server dashboard for monitoring CorePulse message bus.

## Features
- Real-time message flow visualization
- Outbox and inbox monitoring
- Consumer health checks
- Transport metrics display

## Usage

```csharp
builder.AddCorePulseDashboard(options =>
{
    options.RequireAuthentication = true;
});
```
