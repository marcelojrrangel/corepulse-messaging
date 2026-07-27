# Story 1.4: RabbitMQ Credentials

**Status:** Draft  
**Priority:** HIGH  
**Estimated Effort:** ~2 hours  
**Assigned To:** @aiox-dev (Dex)  
**Quality Gate:** @aiox-qa (Quinn)

---

## Story

**As a** DevOps engineer,  
**I want** to validate RabbitMQ credentials against unsafe defaults,  
**so that** guest/guest credentials are rejected on non-localhost connections.

## Acceptance Criteria

1. `ValidateForEndpoint()` method added to `RabbitMqOptions`
2. Validation rejects guest/guest on non-localhost connections
3. Validation allows guest/guest on localhost
4. Validation allows custom credentials on any host
5. Clear error message provided for validation failures
6. Unit tests verify all validation scenarios
7. Existing tests continue to pass

## Tasks / Subtasks

- [ ] Add validation method to `RabbitMqOptions`
  - [ ] Create `ValidateForEndpoint(string host)` method
  - [ ] Add XML documentation
  - [ ] Implement guest/guest validation logic
  - [ ] Implement empty username/password validation
- [ ] Update `RabbitMqConnectionManager`
  - [ ] Add validation call in `CreateConnectionAsync`
  - [ ] Throw `InvalidOperationException` on validation failure
  - [ ] Include clear error message
- [ ] Create unit tests
  - [ ] Create `RabbitMqOptionsValidationSpecs.cs`
  - [ ] Test guest credentials on localhost (valid)
  - [ ] Test guest credentials on remote host (invalid)
  - [ ] Test custom credentials on remote host (valid)
  - [ ] Test empty username (invalid)
  - [ ] Test empty password (invalid)
- [ ] Verify existing tests
  - [ ] Run `RabbitMqTransportSpecs.cs` tests
  - [ ] Verify no changes needed (uses custom credentials)

## Dev Notes

### Technical Design Reference
- **Full Document:** `docs/design/phase-1-critical-fixes-tdd.md` (Section: Fix 2)
- **Strategy:** Runtime guard at connection time
- **Risk Level:** Low (intentional breaking change for security)

### Files to Modify
1. `RabbitMqOptions.cs` (lines 14-15)
2. `RabbitMqConnectionManager.cs` (lines 47-56)

### Files to Create
1. `RabbitMqOptionsValidationSpecs.cs`

### Validation Logic
```csharp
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

### Backward Compatibility
| Scenario | Before | After | Breaking? |
|----------|--------|-------|-----------|
| Local dev (localhost + guest/guest) | Works | Works | No |
| Local dev (custom creds) | Works | Works | No |
| Production (explicit creds) | Works | Works | No |
| Production (guest/guest + remote host) | Fails at AMQP auth | Fails early with clear message | Yes, intentionally |
| Testcontainers | Works (localhost) | Works (localhost) | No |

### Testing
- **Test Location:** `tests/CorePulse.UnitTests/`
- **Test Framework:** xUnit + FluentAssertions
- **Existing Tests:** `RabbitMqTransportSpecs.cs` (uses custom credentials)

## Definition of Done

- [ ] Validation method added to RabbitMqOptions
- [ ] Connection manager updated with validation
- [ ] Unit tests written and passing
- [ ] Existing tests continue to pass
- [ ] Clear error messages provided
- [ ] Documentation updated

---

*Story created by 🌊 River (@aiox-sm)*
