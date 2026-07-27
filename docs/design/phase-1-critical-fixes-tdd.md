# Technical Design Document — Phase 1 Critical Fixes

| Field          | Value                                      |
|----------------|--------------------------------------------|
| **Author**     | Aria (@aiox-architect)                     |
| **Date**       | 2026-07-27                                 |
| **Status**     | Draft                                      |
| **Project**    | CorePulse — .NET 10 messaging framework    |
| **Branch**     | `feat/phase1-critical-fixes`               |

---

## Executive Summary

Five critical fixes addressing security vulnerabilities, safe defaults, information leakage, and community readiness for CorePulse v0.2.0. Fixes are ordered by dependency — Fix 1 (Marten CVE) is independent; Fixes 2–4 affect runtime behavior and must be coordinated; Fix 5 is fully independent.

```
Dependency Graph
═══════════════
┌──────────────┐    ┌──────────────────┐    ┌───────────────────┐
│ Fix 1: Marten │    │ Fix 2: RabbitMQ  │    │ Fix 5: Community  │
│ (independent) │    │ (independent)    │    │ (independent)     │
└──────────────┘    └──────────────────┘    └───────────────────┘
                            │
                   ┌────────┴────────┐
                   ▼                 ▼
          ┌────────────────┐ ┌──────────────────┐
          │ Fix 3: Dashboard│ │ Fix 4: Exception │
          │ (independent)   │ │ (independent)    │
          └────────────────┘ └──────────────────┘
```

All five fixes can be implemented as **separate atomic commits** on the same branch. No fix depends on another.

---

## Fix 1: Marten CVE Upgrade

### 1.1 Current State

| Item | Value |
|------|-------|
| **Current version** | `Marten 8.0.0` (line 58, `Directory.Packages.props`) |
| **Target version** | `8.37.0` (latest 8.x patch) |
| **CVE** | TBD — Marten 8.0.x has known vulnerabilities patched in subsequent 8.x releases |
| **Suppressions** | `NU1904` in `CorePulse.Storage.Marten.csproj` line 13 (NuGet audit suppression) |

**Key observation**: The Marten storage provider (`MartenOutboxStorage.cs`) does **not** use Marten's document store or session APIs. It uses raw SQL via `NpgsqlDataSource` and `NpgsqlCommand` directly. The Marten package is a transitive dependency brought in for potential schema management but the actual code is pure Npgsql. This means:

- The upgrade risk is **low** (no direct API surface changes affect this code)
- The `NU1904` suppression was hiding the vulnerability warning
- The real value is eliminating the known CVE from the dependency graph

### 1.2 Migration Path (8.0.0 → 8.37.0)

Marten 8.x maintains backward compatibility within the major version. Key changes between 8.0 and 8.37:

| Area | Change | Impact on CorePulse |
|------|--------|---------------------|
| Minimum .NET | Still supports net8.0 + net10.0 | None |
| `Npgsql` transitive | Upgraded from Npgsql 8.0 → 8.1.x | Compatible |
| Document session API | Additive only | Not used — no impact |
| Schema management | Enhanced | Not used — raw SQL only |
| Breaking changes | None within 8.x | None |

### 1.3 Files to Modify

| # | File | Line | Change |
|---|------|------|--------|
| 1 | `Directory.Packages.props` | 58 | `<PackageVersion Include="Marten" Version="8.0.0" />` → `Version="8.37.0"` |
| 2 | `CorePulse.Storage.Marten.csproj` | 13 | Remove `NU1904` from `<NoWarn>` list |

### 1.4 Code Changes

**`Directory.Packages.props` (line 58)**:
```xml
<!-- BEFORE -->
<PackageVersion Include="Marten" Version="8.0.0" />

<!-- AFTER -->
<PackageVersion Include="Marten" Version="8.37.0" />
```

**`CorePulse.Storage.Marten.csproj` (line 13)**:
```xml
<!-- BEFORE -->
<NoWarn>$(NoWarn);CA1510;CA1822;CA1859;CA1848;CA1873;CS8601;NU1904</NoWarn>

<!-- AFTER -->
<NoWarn>$(NoWarn);CA1510;CA1822;CA1859;CA1848;CA1873;CS8601</NoWarn>
```

### 1.5 Test Changes

- Run full test suite — no code changes means no test changes expected
- Verify `dotnet list package --vulnerable` shows clean for Marten
- Run `dotnet restore` to confirm transitive dependency resolution

### 1.6 Rollback Strategy

1. Revert `Directory.Packages.props` line 58 to `Version="8.0.0"`
2. Re-add `NU1904` to `<NoWarn>` in the csproj
3. This is a pure version bump — zero code rollback needed

### 1.7 Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Transitive Npgsql incompatibility | Low | Marten 8.37 pins compatible Npgsql |
| Build failure from new analyzers | Low | Same NoWarn minus NU1904 |
| Runtime behavioral change | Very Low | Raw SQL only, no Marten session API |

---

## Fix 2: RabbitMQ Credentials

### 2.1 Current State

**`RabbitMqOptions.cs` (lines 14–15):**
```csharp
public string Username { get; set; } = "guest";
public string Password { get; set; } = "guest";
```

The `guest`/`guest` defaults are RabbitMQ's built-in credentials, which are **restricted to localhost connections** since RabbitMQ 3.0. In production, these defaults mean:

- Connection to remote hosts fails silently (authentication error at connection time)
- Developers copy-paste defaults into production configs
- Security auditors flag this as a hard-coded credential pattern

**`RabbitMqConnectionManager.cs` (lines 47–56)** consumes these directly:
```csharp
var factory = new ConnectionFactory
{
    UserName = _options.Username,
    Password = _options.Password,
    // ... no validation
};
```

### 2.2 New Validation Flow

**Strategy**: Throw `InvalidOperationException` at **connection time** (in `RabbitMqConnectionManager.CreateConnectionAsync`) if credentials are explicitly `guest`/`guest` and the target host is **not** `localhost`. This is a runtime guard, not a build-time error, to avoid breaking testcontainers (which also use localhost).

**Alternative considered**: Making Username/Password `required` — rejected because it would force all configurations (including dev with local RabbitMQ) to specify credentials explicitly, which is a worse developer experience.

**Chosen approach**: `ValidateCredentials()` method called inside `CreateConnectionAsync`.

### 2.3 Files to Modify

| # | File | Line | Change |
|---|------|------|--------|
| 1 | `RabbitMqOptions.cs` | 14–15 | Keep defaults, add XML doc warning |
| 2 | `RabbitMqConnectionManager.cs` | 45–56 | Add credential validation before `CreateConnectionAsync` |

### 2.4 Code Changes

**`RabbitMqOptions.cs` — Add validation method + doc:**
```csharp
// Add after line 15 (Password property):

/// <summary>
/// Validates credentials against known unsafe defaults.
/// Returns null if valid, or an error message if the combination
/// of username/password/host is insecure.
/// </summary>
internal string? ValidateForEndpoint(string host)
{
    const string defaultUser = "guest";
    const string defaultPass = "guest";

    if (string.Equals(Username, defaultUser, StringComparison.Ordinal) &&
        string.Equals(Password, defaultPass, StringComparison.Ordinal) &&
        !string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase))
    {
        return "Default guest/guest credentials cannot be used with non-localhost hosts. " +
               "Set explicit Username and Password in RabbitMqOptions.";
    }

    if (string.IsNullOrWhiteSpace(Username))
        return "Username must not be empty.";

    if (string.IsNullOrWhiteSpace(Password))
        return "Password must not be empty.";

    return null;
}
```

**`RabbitMqConnectionManager.cs` — Add validation call (before line 47):**
```csharp
private async Task<IConnection> CreateConnectionAsync(CancellationToken cancellationToken)
{
    // ── Credential validation ──
    var firstHost = _options.Connections.FirstOrDefault()?.Host ?? "localhost";
    var validationError = _options.ValidateForEndpoint(firstHost);
    if (validationError is not null)
    {
        throw new InvalidOperationException(
            $"RabbitMQ credential validation failed: {validationError}");
    }
    // ── existing code ──
    var factory = new ConnectionFactory { ... };
}
```

### 2.5 Test Impact

| Test File | Impact | Action |
|-----------|--------|--------|
| `RabbitMqTransportSpecs.cs` | **None** — already uses `corepulse`/`corepulse123` (line 52–53) and container host | No change needed |
| New test needed | — | Add unit test for `ValidateForEndpoint` |

**New test (`RabbitMqOptionsValidationSpecs.cs`):**
```csharp
public sealed class RabbitMqOptionsValidationSpecs
{
    [Fact]
    public void Guest_credentials_on_localhost_is_valid()
    {
        var opts = new RabbitMqOptions { Username = "guest", Password = "guest" };
        opts.ValidateForEndpoint("localhost").Should().BeNull();
    }

    [Fact]
    public void Guest_credentials_on_remote_host_is_invalid()
    {
        var opts = new RabbitMqOptions { Username = "guest", Password = "guest" };
        opts.ValidateForEndpoint("rabbitmq.prod.internal")
            .Should().Contain("guest/guest");
    }

    [Fact]
    public void Custom_credentials_on_remote_host_is_valid()
    {
        var opts = new RabbitMqOptions { Username = "prod-user", Password = "s3cret!" };
        opts.ValidateForEndpoint("rabbitmq.prod.internal").Should().BeNull();
    }

    [Fact]
    public void Empty_username_is_invalid()
    {
        var opts = new RabbitMqOptions { Username = "", Password = "pass" };
        opts.ValidateForEndpoint("localhost").Should().Contain("Username");
    }
}
```

### 2.6 Backward Compatibility

| Scenario | Before | After | Breaking? |
|----------|--------|-------|-----------|
| Local dev (localhost + guest/guest) | Works | Works | No |
| Local dev (custom creds) | Works | Works | No |
| Production (explicit creds) | Works | Works | No |
| Production (guest/guest + remote host) | Fails at AMQP auth | Fails early with clear message | **Yes, intentionally** — but this was already broken at runtime |
| Testcontainers | Works (localhost) | Works (localhost) | No |

### 2.7 Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Breaks users with guest/guest on remote | Low (would fail anyway) | Clear error message |
| Affects CI with non-localhost RabbitMQ | Very Low | CI usually runs localhost or testcontainers |

---

## Fix 3: Dashboard Auth Default

### 3.1 Current Auth Flow

```
Request → /corepulse/*
            │
            ▼
    ┌───────────────────────┐
    │ RequireAuthentication │
    │   == true ?           │
    └───────┬───────┬───────┘
        Yes │       │ No
            ▼       ▼
    ┌──────────┐  ┌────────┐
    │ ApiKey   │  │ PASS   │
    │ set?     │  └────────┘
    └──┬───┬──┘
   Yes │   │ No
       ▼   ▼
  ┌────────┐ ┌────────┐
  │ Header │ │ PASS   │   ← BUG: if RequireAuth=true but ApiKey=null,
  │ match? │ └────────┘     request passes through with NO auth!
  └──┬───┬──┘
  Yes│   │No
     ▼   ▼
  ┌───┐ ┌────┐
  │OK │ │401 │
  └───┘ └────┘
```

**Critical bug**: When `RequireAuthentication = true` but `ApiKey` is `null`, the filter on line 27 evaluates:
```csharp
if (options is { RequireAuthentication: true } && !string.IsNullOrEmpty(options.ApiKey))
```
This means **auth is silently skipped** when `RequireAuthentication` is true but no `ApiKey` is configured. The guard should fail-closed, not fail-open.

### 3.2 New Default Behavior

**Changes:**
1. `RequireAuthentication` defaults to `true` (was `false`)
2. Fix the filter to fail-closed: if `RequireAuthentication` is true and no ApiKey is set, **reject with 503** (misconfiguration) rather than pass through
3. Add environment variable override: `COREPULSE_DASHBOARD_AUTH=false` to disable auth for local dev

### 3.3 Files to Modify

| # | File | Line | Change |
|---|------|------|--------|
| 1 | `DashboardOptions.cs` | 8 | Change default to `true` |
| 2 | `DashboardOptions.cs` | — | Add `AllowLocalWithoutAuth` property |
| 3 | `DashboardEndpointExtensions.cs` | 24–38 | Fix fail-closed logic + env var override |

### 3.4 Code Changes

**`DashboardOptions.cs`:**
```csharp
public sealed class DashboardOptions
{
    /// <summary>
    /// If true, requires authentication via API key.
    /// Default: true (secure by default).
    /// Set to false or use COREPULSE_DASHBOARD_AUTH=false env var to disable.
    /// </summary>
    public bool RequireAuthentication { get; set; } = true;

    /// <summary>API key for simple auth. Required when RequireAuthentication is true.</summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// When true, unauthenticated requests from 127.0.0.1 are allowed
    /// even when RequireAuthentication is true. Useful for local development.
    /// Default: true.
    /// </summary>
    public bool AllowLocalWithoutAuth { get; set; } = true;

    /// <summary>Dashboard path (default: /corepulse).</summary>
    public string Path { get; set; } = "/corepulse";

    /// <summary>Refresh interval for Blazor pages (seconds).</summary>
    public int RefreshIntervalSeconds { get; set; } = 5;
}
```

**`DashboardEndpointExtensions.cs` (replace lines 24–38):**
```csharp
// Read env override once at startup
var authEnabledEnv = Environment.GetEnvironmentVariable("COREPULSE_DASHBOARD_AUTH");
var effectiveAuthRequired = options.RequireAuthentication;
if (string.Equals(authEnabledEnv, "false", StringComparison.OrdinalIgnoreCase))
    effectiveAuthRequired = false;

group.AddEndpointFilter(async (context, next) =>
{
    if (!effectiveAuthRequired)
        return await next(context);

    // Allow local development without auth
    if (options.AllowLocalWithoutAuth &&
        context.HttpContext.Connection.RemoteIpAddress is { } addr &&
        (System.Net.IPAddress.IsLoopback(addr) || addr.ToString() == "::1"))
    {
        return await next(context);
    }

    // Fail-closed: RequireAuthentication=true requires an ApiKey
    if (string.IsNullOrEmpty(options.ApiKey))
    {
        context.HttpContext.Response.StatusCode = 503;
        await context.HttpContext.Response.WriteAsJsonAsync(new
        {
            error = "Dashboard authentication is enabled but no API key is configured. " +
                    "Set DashboardOptions.ApiKey or COREPULSE_DASHBOARD_AUTH=false to disable."
        });
        return Results.Empty;
    }

    if (!context.HttpContext.Request.Headers.TryGetValue("X-CorePulse-Key", out var key) ||
        key != options.ApiKey)
    {
        context.HttpContext.Response.StatusCode = 401;
        await context.HttpContext.Response.WriteAsJsonAsync(new
        {
            error = "Unauthorized — provide X-CorePulse-Key header"
        });
        return Results.Empty;
    }

    return await next(context);
});
```

### 3.5 Migration Guide for Existing Users

| Existing Config | After Upgrade | Action Needed |
|-----------------|---------------|---------------|
| No dashboard config | Auth **enabled**, localhost bypass active | None for local dev. Set `ApiKey` for remote access. |
| `RequireAuthentication = false` explicitly | Still works as configured | None |
| `RequireAuthentication = true` + `ApiKey` set | Still works as configured | None |
| `RequireAuthentication = true` + no `ApiKey` | **Now returns 503** instead of silently passing | Set an `ApiKey` or set `RequireAuthentication = false` |

**Env var escape hatch for local dev:**
```bash
export COREPULSE_DASHBOARD_AUTH=false
dotnet run
```

### 3.6 Test Changes

New test file (`DashboardAuthSpecs.cs`):
```csharp
public sealed class DashboardAuthSpecs
{
    [Fact]
    public void Default_options_require_authentication()
    {
        var opts = new DashboardOptions();
        opts.RequireAuthentication.Should().BeTrue();
    }

    [Fact]
    public void AllowLocalWithoutAuth_defaults_to_true()
    {
        var opts = new DashboardOptions();
        opts.AllowLocalWithoutAuth.Should().BeTrue();
    }
}
```

### 3.7 Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Breaks existing dashboard users | Medium | `AllowLocalWithoutAuth` preserves local dev UX |
| Env var override not documented | Low | Migration guide + XML docs |
| Remote IP detection in containerized env | Low | Falls back to auth-required behavior |

---

## Fix 4: Exception Sanitization

### 4.1 All Locations Where `ex.Message` is Exposed

| # | File | Line | Context | Risk Level |
|---|------|------|---------|------------|
| 1 | `ConsumerHost.cs` | 229 | `reason: ex.Message` passed to `NackAsync` → transport (RabbitMQ headers) | **HIGH** — message text stored in broker headers |
| 2 | `ConsumerHost.cs` | 241 | `reason: $"Max attempts...{ex.Message}"` → `NackAsync` → DLQ | **HIGH** — persisted in DLQ message metadata |
| 3 | `OutboxDispatcherService.cs` | 91 | `IncrementAttemptAsync(msg.Id, ex.Message)` → stored in `last_error` column | **HIGH** — persisted in database |
| 4 | `TelemetryFilter.cs` | 49 | `activity.SetStatus(Error, ex.Message)` → OTel span status | **MEDIUM** — exported to Jaeger/Tempo |
| 5 | `TelemetryFilter.cs` | 104 | Same as above (Send filter) | **MEDIUM** |
| 6 | `TelemetryFilter.cs` | 169 | Same as above (Consume filter) | **MEDIUM** |
| 7 | `OutboxDispatcherService.cs` | 87 | `activity.SetStatus(Error, ex.Message)` → OTel span status | **MEDIUM** |
| 8 | `CorePulseTelemetryExtensions.cs` | 54 | `LogWarning(..., ex.Message)` → log output | **LOW** — logs are internal |
| 9 | `Program.cs` (CLI) | 337, 339 | `ex.Message` in CLI stdout/stderr | **LOW** — local developer tool |

### 4.2 Sanitization Strategy

**Tiered approach based on destination:**

| Destination | Strategy | Detail |
|-------------|----------|--------|
| Transport (NackAsync reason) | **Type name only** | `ex.GetType().Name` — sufficient for DLQ debugging, no data leakage |
| Database (`last_error`) | **Hash + type name** | `$"{ex.GetType().Name}:{Hash(ex.Message)}"` — type for debugging, hash for correlation without PII |
| OTel spans (`SetStatus`) | **Type name only** | `ex.GetType().Name` — OTel already captures full exception via `AddException(ex)` for local exporters |
| Structured logs | **Keep full message** | Logs are internal; full detail aids debugging |
| CLI output | **Keep full message** | Local tool; developer needs the info |

### 4.3 New Utility

Add `ExceptionSanitizer` to `CorePulse.Core`:

```csharp
// New file: src/CorePulse.Core/Diagnostics/ExceptionSanitizer.cs
namespace CorePulse.Diagnostics;

/// <summary>
/// Sanitizes exception information for external surfaces
/// (transport headers, OTel spans, database columns) to prevent
/// PII and internal detail leakage.
/// </summary>
public static class ExceptionSanitizer
{
    /// <summary>
    /// Returns only the exception type name — safe for transport headers and spans.
    /// Example: "InvalidOperationException"
    /// </summary>
    public static string ToSafeReason(Exception ex) =>
        ex.GetType().Name;

    /// <summary>
    /// Returns type name + truncated message hash — safe for database storage.
    /// Example: "InvalidOperationException:a3f8c1"
    /// </summary>
    public static string ToSafeLastError(Exception ex)
    {
        var typeName = ex.GetType().Name;
        var message = ex.Message ?? string.Empty;
        var hash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(message)))
            [..8]; // first 8 hex chars
        return $"{typeName}:{hash}";
    }
}
```

### 4.4 Files to Modify

| # | File | Lines | Change |
|---|------|-------|--------|
| 1 | `ConsumerHost.cs` | 229 | `ex.Message` → `ExceptionSanitizer.ToSafeReason(ex)` |
| 2 | `ConsumerHost.cs` | 241 | `ex.Message` → `ExceptionSanitizer.ToSafeReason(ex)` |
| 3 | `OutboxDispatcherService.cs` | 91 | `ex.Message` → `ExceptionSanitizer.ToSafeLastError(ex)` |
| 4 | `TelemetryFilter.cs` | 49 | `ex.Message` → `ExceptionSanitizer.ToSafeReason(ex)` |
| 5 | `TelemetryFilter.cs` | 104 | `ex.Message` → `ExceptionSanitizer.ToSafeReason(ex)` |
| 6 | `TelemetryFilter.cs` | 169 | `ex.Message` → `ExceptionSanitizer.ToSafeReason(ex)` |
| 7 | `OutboxDispatcherService.cs` | 87 | `ex.Message` → `ExceptionSanitizer.ToSafeReason(ex)` |

**Files NOT modified** (intentionally kept with full messages):
- `CorePulseTelemetryExtensions.cs:54` — structured log, internal only
- `Program.cs:337,339,396,398` — CLI tool, local only

### 4.5 Code Changes — ConsumerHost.cs

**Line 229 (retry nack):**
```csharp
// BEFORE
await channel.NackAsync(delivered.Tag, requeue: true,
    reason: ex.Message, cancellationToken: stoppingToken);

// AFTER
await channel.NackAsync(delivered.Tag, requeue: true,
    reason: ExceptionSanitizer.ToSafeReason(ex), cancellationToken: stoppingToken);
```

**Line 241 (DLQ nack):**
```csharp
// BEFORE
await channel.NackAsync(delivered.Tag, requeue: false,
    reason: $"Max attempts ({_maxDeliveryAttempts}) exceeded: {ex.Message}",
    cancellationToken: stoppingToken);

// AFTER
await channel.NackAsync(delivered.Tag, requeue: false,
    reason: $"Max attempts ({_maxDeliveryAttempts}) exceeded: {ExceptionSanitizer.ToSafeReason(ex)}",
    cancellationToken: stoppingToken);
```

### 4.6 Code Changes — TelemetryFilter.cs

All three filters (Publish line 49, Send line 104, Consume line 169) follow the same pattern:

```csharp
// BEFORE (e.g., line 49)
activity?.SetStatus(ActivityStatusCode.Error, ex.Message);

// AFTER
activity?.SetStatus(ActivityStatusCode.Error, ExceptionSanitizer.ToSafeReason(ex));
```

The `activity?.AddException(ex)` call on the next line is **kept unchanged** — it's the OTel standard way to record full exception details in the span's event list (only accessible by the collector, not external headers).

### 4.7 Code Changes — OutboxDispatcherService.cs

```csharp
// BEFORE (line 91)
await _storage.IncrementAttemptAsync(msg.Id, ex.Message, ct);

// AFTER
await _storage.IncrementAttemptAsync(msg.Id, ExceptionSanitizer.ToSafeLastError(ex), ct);
```

### 4.8 Impact on Debugging

| Before | After |
|--------|-------|
| DLQ reason: `"Object reference not set to an instance of an object."` | DLQ reason: `"NullReferenceException"` |
| DB last_error: `"Connection refused to 10.0.1.5:5432"` | DB last_error: `"NpgsqlException:a3f8c1b2"` |
| OTel span status: `"Timeout expired..."` | OTel span status: `"TimeoutException"` |
| Structured logs | **Unchanged** — full message preserved |

**Debugging recovery workflow:**
1. See `NullReferenceException` in DLQ → check structured logs with same correlation ID
2. See `NpgsqlException:a3f8c1b2` in DB → grep logs for hash `a3f8c1b2` to find the original message
3. OTel dashboard → click span → view `exception` event for full stack trace

### 4.9 Test Changes

```csharp
// New file: tests/CorePulse.UnitTests/Diagnostics/ExceptionSanitizerSpecs.cs

public sealed class ExceptionSanitizerSpecs
{
    [Fact]
    public void ToSafeReason_returns_type_name_only()
    {
        var ex = new InvalidOperationException("sensitive user data: SSN 123-45-6789");
        ExceptionSanitizer.ToSafeReason(ex).Should().Be("InvalidOperationException");
    }

    [Fact]
    public void ToSafeLastError_returns_type_and_hash()
    {
        var ex = new InvalidOperationException("connection refused");
        var result = ExceptionSanitizer.ToSafeLastError(ex);
        result.Should().StartWith("InvalidOperationException:");
        result.Should().MatchRegex(@"^InvalidOperationException:[0-9a-f]{8}$");
    }

    [Fact]
    public void ToSafeLastError_same_message_same_hash()
    {
        var ex1 = new InvalidOperationException("boom");
        var ex2 = new InvalidOperationException("boom");
        ExceptionSanitizer.ToSafeLastError(ex1).Should().Be(ExceptionSanitizer.ToSafeLastError(ex2));
    }

    [Fact]
    public void ToSafeLastError_different_message_different_hash()
    {
        var ex1 = new InvalidOperationException("boom");
        var ex2 = new InvalidOperationException("bang");
        ExceptionSanitizer.ToSafeLastError(ex1).Should().NotBe(ExceptionSanitizer.ToSafeLastError(ex2));
    }
}
```

Existing telemetry tests (`TelemetrySpecs.cs` line 101) assert `span.Status.Should().Be(ActivityStatusCode.Error)` — this still passes because we only change the **description string**, not the status code.

### 4.10 Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Breaks DLQ inspection tools that parse reason | Low | Type name is more useful than full message |
| Hash collision in DB last_error | Very Low | 8 hex chars = 4 billion values; type name provides disambiguation |
| Removes useful debugging info from spans | Low | `AddException(ex)` still captures full details in span events |
| CLI tools lose error context | None | CLI not modified |

---

## Fix 5: Community Files

### 5.1 Files to Create

| # | File | Template Source |
|---|------|-----------------|
| 1 | `CONTRIBUTING.md` | Contributor Covenant + .NET ecosystem best practices |
| 2 | `CODE_OF_CONDUCT.md` | Contributor Covenant v2.1 |
| 3 | `SECURITY.md` | GitHub Security Advisory pattern |

### 5.2 CONTRIBUTING.md Structure

```markdown
# Contributing to CorePulse

Thank you for your interest in contributing to CorePulse!

## Quick Start

1. Fork the repository
2. Clone your fork
3. Create a feature branch: `git checkout -b feat/my-feature`
4. Make your changes
5. Run tests: `dotnet test`
6. Commit using [Conventional Commits](https://www.conventionalcommits.org/)
7. Push and open a Pull Request

## Development Setup

### Prerequisites
- .NET 10 SDK
- Docker Desktop (for integration tests)
- RabbitMQ (via docker-compose or local install)
- PostgreSQL (for Marten/EF Core storage tests)

### Running Tests
\```bash
# Unit tests only (no Docker)
dotnet test tests/CorePulse.UnitTests

# Full suite including integration tests
docker-compose up -d
dotnet test
\```

### Project Structure
- `src/CorePulse.Abstractions` — Interfaces, primitives, contracts
- `src/CorePulse.Core` — Core engine (consumers, outbox, inbox, pipeline, diagnostics)
- `src/CorePulse.Transports.*` — Transport adapters (RabbitMQ, Kafka, etc.)
- `src/CorePulse.Storage.*` — Storage adapters (EF Core, Marten)
- `src/CorePulse.Dashboard` — Embedded monitoring dashboard
- `src/CorePulse.Tools.Cli` — CLI tool (`dotnet-corepulse`)

## Code Guidelines

### C# Style
- Target framework: net10.0 (multi-target net8.0 for libraries)
- Nullable reference types: enabled
- Implicit usings: enabled
- Follow `.editorconfig` rules (enforced by `dotnet format`)

### Commit Messages
Follow [Conventional Commits](https://www.conventionalcommits.org/):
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
```

### 5.3 CODE_OF_CONDUCT.md

Full [Contributor Covenant v2.1](https://www.contributor-covenant.org/version/2/1/code_of_conduct/) text with:
- Enforcement contact: `security@corepulse.dev` (placeholder)
- Enforcement guidelines with 4 levels (Correction → Warning → Temporary Ban → Permanent Ban)

### 5.4 SECURITY.md

```markdown
# Security Policy

## Supported Versions

| Version | Supported          |
|---------|--------------------|
| 0.1.x   | :white_check_mark: |

## Reporting a Vulnerability

**Please do NOT report security vulnerabilities through public GitHub issues.**

Instead, please report them via email to: **security@corepulse.dev**

### What to include
- Description of the vulnerability
- Steps to reproduce
- Potential impact
- Suggested fix (if any)

### Response Timeline
- **Acknowledgment**: within 48 hours
- **Initial assessment**: within 1 week
- **Fix or mitigation**: within 30 days for critical, 90 days for others

## Security Measures in CorePulse

- Default-deny authentication on Dashboard (Fix 3)
- Credential validation prevents guest/guest on remote hosts (Fix 2)
- Exception sanitization prevents PII leakage in transport headers (Fix 4)
- Central package management with NuGet audit enabled
```

### 5.5 Files to Modify

| # | File | Change |
|---|------|--------|
| 1 | `README.md` | Add "Contributing" and "Security" links to footer |
| 2 | `.github/ISSUE_TEMPLATE/bug_report.md` | Reference SECURITY.md for vulnerability reports |

### 5.6 Risk Assessment

| Risk | Likelihood | Mitigation |
|------|-----------|------------|
| Community files feel generic | Low | Customize for .NET ecosystem, reference actual project structure |
| Wrong enforcement contact | Medium | Use placeholder, update when org email is set up |

---

## CHANGELOG.md Update

Add to `[Unreleased]` section (at the top of the existing `### Added` block):

```markdown
## [Unreleased]

### Security
- **Marten CVE upgrade** — Updated Marten from 8.0.0 to 8.37.0 to address known vulnerabilities (Fix 1)
- **RabbitMQ credential validation** — guest/guest credentials now rejected on non-localhost connections with clear error message (Fix 2)
- **Dashboard auth enabled by default** — Dashboard now requires API key authentication by default; localhost bypass preserved for development (Fix 3)
- **Exception sanitization** — Transport headers, OTel span descriptions, and database error columns no longer contain raw exception messages; type names + hashes used instead (Fix 4)

### Added
- `ExceptionSanitizer` — Utility for safe exception message handling across transport and observability surfaces
- `CONTRIBUTING.md` — Contribution guidelines for the CorePulse project
- `CODE_OF_CONDUCT.md` — Contributor Covenant v2.1
- `SECURITY.md` — Vulnerability reporting process

### Changed
- `DashboardOptions.RequireAuthentication` default changed from `false` to `true`
- `DashboardOptions.AllowLocalWithoutAuth` added (default: `true`)
- Environment variable `COREPULSE_DASHBOARD_AUTH=false` can disable dashboard auth for local development
```

---

## Implementation Plan

### Recommended Commit Sequence

| Commit | Fix | Message | Files |
|--------|-----|---------|-------|
| 1 | Fix 1 | `fix(deps): upgrade Marten 8.0.0 → 8.37.0 to resolve CVE` | 2 files |
| 2 | Fix 5 | `docs: add CONTRIBUTING.md, CODE_OF_CONDUCT.md, SECURITY.md` | 3 files |
| 3 | Fix 4 | `fix(security): sanitize exception messages in transport and OTel surfaces` | 5 files + 2 new |
| 4 | Fix 2 | `fix(security): validate RabbitMQ credentials against unsafe defaults` | 2 files + 1 new |
| 5 | Fix 3 | `fix(security): enable dashboard authentication by default with fail-closed` | 2 files + 1 new |
| 6 | — | `docs: update CHANGELOG.md for v0.2.0 Phase 1 fixes` | 1 file |

### CI Verification After Each Commit

```bash
dotnet build --configuration Release
dotnet test tests/CorePulse.UnitTests
dotnet list package --vulnerable  # Verify Fix 1
```

---

## Appendix A: NoWarn Cleanup

After removing `NU1904` from `CorePulse.Storage.Marten.csproj`, verify no other `NU19xx` suppressions exist across the solution:

```bash
# Search for NU19xx in all csproj files
grep -r "NU19" src/ --include="*.csproj"
```

## Appendix B: Environment Variables Reference

| Variable | Default | Effect |
|----------|---------|--------|
| `COREPULSE_DASHBOARD_AUTH` | `true` | Set to `false` to disable dashboard auth in local dev |

---

*End of Technical Design Document*
