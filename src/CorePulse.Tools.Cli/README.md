# CorePulse.Tools.CLI

Command-line tool for CorePulse administration.

## Commands

```bash
dotnet-corepulse info                # Show version and sources
dotnet-corepulse doctor              # Validate connections
dotnet-corepulse metrics             # Show live metrics
dotnet-corepulse outbox inspect      # List outbox messages
dotnet-corepulse outbox replay <id>  # Replay a dead message
```

## Options

Use `-u|--url` to point to a running app (default: http://localhost:8080).
Use `--json` for JSON output.
