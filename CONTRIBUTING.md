# Contributing to CorePulse

Thank you for your interest in contributing to CorePulse!

## Quick Start

1. Fork the repository
2. Clone your fork
3. Create a feature branch: `git checkout -b feat/my-feature`
4. Make your changes
5. Run tests: `dotnet test`
6. Commit using Conventional Commits
7. Push and open a Pull Request

## Development Setup

### Prerequisites
- .NET 10 SDK
- Docker Desktop (for integration tests)
- RabbitMQ (via docker-compose or local install)
- PostgreSQL (for Marten/EF Core storage tests)

### Running Tests
```bash
# Unit tests only (no Docker)
dotnet test tests/CorePulse.UnitTests --filter "FullyQualifiedName!~Kafka&FullyQualifiedName!~RabbitMQ"

# Full suite including integration tests
dotnet test tests/CorePulse.UnitTests
```

### Project Structure
- `src/CorePulse.Abstractions` — Interfaces, primitives, contracts (netstandard2.0)
- `src/CorePulse.Core` — Core engine (consumers, outbox, inbox, pipeline, diagnostics)
- `src/CorePulse.Transports.*` — Transport adapters (RabbitMQ, Kafka, InMemory, Azure Service Bus)
- `src/CorePulse.Storage.*` — Storage adapters (EF Core, Marten)
- `src/CorePulse.Dashboard` — Embedded monitoring dashboard (Blazor Server RCL)
- `src/CorePulse.Tools.Cli` — CLI tool (`dotnet-corepulse`)
- `src/CorePulse.Observability` — OpenTelemetry SDK add-on
- `tests/CorePulse.UnitTests` — All unit and integration tests (xUnit + FluentAssertions + NSubstitute)
- `tests/CorePulse.Benchmarks` — Transport benchmarks (BenchmarkDotNet)

## Code Guidelines

### C# Style
- Target framework: net10.0 (multi-target net8.0 for libraries, netstandard2.0 for Abstractions)
- Nullable reference types: enabled
- Implicit usings: enabled
- Follow `.editorconfig` rules (enforced by `dotnet format`)

### Commit Messages
Follow Conventional Commits:
- `feat: add Redis transport`
- `fix: resolve race condition in outbox dispatcher`
- `docs: update architecture diagram`
- `test: add integration tests for Kafka consumer`

### Pull Request Process
1. PR description must reference the related issue
2. All CI checks must pass
3. Code review by at least one maintainer
4. Tests required for new features and bug fixes
5. Update CHANGELOG.md under `[Unreleased]`

## Reporting Issues

- Use GitHub Issues for bugs and feature requests
- Use [SECURITY.md](SECURITY.md) for security vulnerabilities
- Include reproduction steps for bugs

## License

By contributing, you agree that your contributions will be licensed under Apache 2.0.
