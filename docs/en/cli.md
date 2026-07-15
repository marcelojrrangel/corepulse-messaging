# CLI

The `dotnet corepulse` CLI provides tools for managing and inspecting CorePulse installations.

## Commands

| Command | Description |
|---------|-------------|
| `info` | Display framework version and configuration |
| `doctor` | Check transport and storage connectivity |
| `metrics` | Show real-time metrics from Meter |
| `outbox inspect` | List pending/dead outbox messages |
| `outbox replay` | Replay dead outbox messages |
| `new consumer` | Scaffold a new consumer class |
| `new producer` | Scaffold a new producer class |

## Usage

```bash
# Install the tool
dotnet tool install -g CorePulse.Tools.Cli

# Check connectivity
dotnet corepulse doctor --json

# Inspect outbox
dotnet corepulse outbox inspect --connection "Host=localhost;Database=corepulse"

# Scaffold a consumer
dotnet corepulse new consumer OrderCreated --endpoint orders
```
