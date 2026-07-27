# CorePulse.Tools.Cli

Command-line interface for managing and monitoring CorePulse.

## Commands
- `info` — Show transport and configuration info
- `doctor` — Run health checks
- `metrics` — Display runtime metrics
- `outbox inspect` — List pending outbox messages
- `outbox replay` — Replay failed outbox messages

## Usage

```bash
dotnet tool install -g CorePulse.Tools.Cli
corepulse info
```
