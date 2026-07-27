# Story 1.5: Dashboard Auth Default

**Status:** Draft  
**Priority:** HIGH  
**Estimated Effort:** ~3 hours  
**Assigned To:** @aiox-dev (Dex)  
**Quality Gate:** @aiox-qa (Quinn)

---

## Story

**As a** security administrator,  
**I want** dashboard authentication enabled by default with fail-closed behavior,  
**so that** the dashboard is secure by default while preserving local development UX.

## Acceptance Criteria

1. `RequireAuthentication` defaults to `true`
2. `AllowLocalWithoutAuth` property added (defaults to `true`)
3. Fail-closed behavior when auth enabled but no ApiKey configured
4. 503 response with clear error message for misconfiguration
5. `COREPULSE_DASHBOARD_AUTH=false` environment variable override
6. Localhost bypass preserved for development
7. Unit tests verify default options
8. Integration tests verify auth flow

## Tasks / Subtasks

- [ ] Update `DashboardOptions.cs`
  - [ ] Change `RequireAuthentication` default to `true`
  - [ ] Add `AllowLocalWithoutAuth` property (default: `true`)
  - [ ] Add XML documentation
- [ ] Update `DashboardEndpointExtensions.cs`
  - [ ] Add environment variable override logic
  - [ ] Implement fail-closed behavior
  - [ ] Add localhost bypass logic
  - [ ] Add 503 response for misconfiguration
- [ ] Create unit tests
  - [ ] Create `DashboardAuthSpecs.cs`
  - [ ] Test default options require authentication
  - [ ] Test AllowLocalWithoutAuth defaults to true
  - [ ] Test environment variable override
- [ ] Create integration tests
  - [ ] Test auth flow with valid API key
  - [ ] Test auth flow without API key (503)
  - [ ] Test localhost bypass
  - [ ] Test environment variable override
- [ ] Verify existing tests
  - [ ] Run all dashboard tests
  - [ ] Verify no breaking changes

## Dev Notes

### Technical Design Reference
- **Full Document:** `docs/design/phase-1-critical-fixes-tdd.md` (Section: Fix 3)
- **Critical Bug:** Auth silently skipped when `RequireAuthentication=true` but `ApiKey=null`
- **Risk Level:** Medium (breaking change for existing users)

### Files to Modify
1. `DashboardOptions.cs` (line 8)
2. `DashboardEndpointExtensions.cs` (lines 24-38)

### Files to Create
1. `DashboardAuthSpecs.cs`

### New Default Behavior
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

### Migration Guide
| Existing Config | After Upgrade | Action Needed |
|-----------------|---------------|---------------|
| No dashboard config | Auth enabled, localhost bypass active | None for local dev. Set `ApiKey` for remote access. |
| `RequireAuthentication = false` explicitly | Still works as configured | None |
| `RequireAuthentication = true` + `ApiKey` set | Still works as configured | None |
| `RequireAuthentication = true` + no `ApiKey` | Now returns 503 | Set an `ApiKey` or set `RequireAuthentication = false` |

### Environment Variable Override
```bash
export COREPULSE_DASHBOARD_AUTH=false
dotnet run
```

### Testing
- **Test Location:** `tests/CorePulse.UnitTests/`
- **Test Framework:** xUnit + FluentAssertions
- **New Tests:** `DashboardAuthSpecs.cs`

## Definition of Done

- [ ] DashboardOptions updated with new defaults
- [ ] DashboardEndpointExtensions updated with fail-closed logic
- [ ] Unit tests written and passing
- [ ] Integration tests written and passing
- [ ] Environment variable override working
- [ ] Localhost bypass preserved
- [ ] Migration guide documented
- [ ] Documentation updated

---

*Story created by 🌊 River (@aiox-sm)*
