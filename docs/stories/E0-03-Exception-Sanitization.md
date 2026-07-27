# Story 1.3: Exception Sanitization

**Status:** Draft  
**Priority:** HIGH  
**Estimated Effort:** ~4 hours  
**Assigned To:** @aiox-dev (Dex)  
**Quality Gate:** @aiox-qa (Quinn)

---

## Story

**As a** security architect,  
**I want** to sanitize exception messages in transport and OTel surfaces,  
**so that** PII and internal details are not leaked to external systems.

## Acceptance Criteria

1. `ExceptionSanitizer` utility created in `CorePulse.Core/Diagnostics/`
2. `ToSafeReason()` method returns only exception type name
3. `ToSafeLastError()` method returns type name + truncated hash
4. ConsumerHost.cs (2 locations) uses sanitized messages
5. TelemetryFilter.cs (3 locations) uses sanitized messages
6. OutboxDispatcherService.cs (2 locations) uses sanitized messages
7. Structured logs and CLI output保留完整消息
8. Unit tests verify sanitization behavior
9. Integration tests verify end-to-end flow

## Tasks / Subtasks

- [ ] Create `ExceptionSanitizer` utility class
  - [ ] Create `src/CorePulse.Core/Diagnostics/ExceptionSanitizer.cs`
  - [ ] Implement `ToSafeReason(Exception ex)` method
  - [ ] Implement `ToSafeLastError(Exception ex)` method
  - [ ] Add XML documentation
- [ ] Update ConsumerHost.cs
  - [ ] Line 229: Replace `ex.Message` with `ExceptionSanitizer.ToSafeReason(ex)`
  - [ ] Line 241: Replace `ex.Message` with `ExceptionSanitizer.ToSafeReason(ex)`
- [ ] Update TelemetryFilter.cs
  - [ ] Line 49: Replace `ex.Message` with `ExceptionSanitizer.ToSafeReason(ex)`
  - [ ] Line 104: Replace `ex.Message` with `ExceptionSanitizer.ToSafeReason(ex)`
  - [ ] Line 169: Replace `ex.Message` with `ExceptionSanitizer.ToSafeReason(ex)`
- [ ] Update OutboxDispatcherService.cs
  - [ ] Line 91: Replace `ex.Message` with `ExceptionSanitizer.ToSafeLastError(ex)`
  - [ ] Line 87: Replace `ex.Message` with `ExceptionSanitizer.ToSafeReason(ex)`
- [ ] Create unit tests
  - [ ] Create `tests/CorePulse.UnitTests/Diagnostics/ExceptionSanitizerSpecs.cs`
  - [ ] Test `ToSafeReason` returns type name only
  - [ ] Test `ToSafeLastError` returns type and hash
  - [ ] Test deterministic hashing
  - [ ] Test different messages produce different hashes
- [ ] Run integration tests
  - [ ] Verify telemetry tests still pass
  - [ ] Verify consumer tests still pass
  - [ ] Verify outbox tests still pass

## Dev Notes

### Technical Design Reference
- **Full Document:** `docs/design/phase-1-critical-fixes-tdd.md` (Section: Fix 4)
- **Sanitization Strategy:** Tiered approach based on destination
- **Risk Level:** Medium (debugging workflow changes)

### Files to Create
1. `src/CorePulse.Core/Diagnostics/ExceptionSanitizer.cs`
2. `tests/CorePulse.UnitTests/Diagnostics/ExceptionSanitizerSpecs.cs`

### Files to Modify
1. `ConsumerHost.cs` (2 locations)
2. `TelemetryFilter.cs` (3 locations)
3. `OutboxDispatcherService.cs` (2 locations)

### Sanitization Rules
| Destination | Strategy | Example |
|-------------|----------|---------|
| Transport (NackAsync) | Type name only | `InvalidOperationException` |
| Database (`last_error`) | Hash + type name | `InvalidOperationException:a3f8c1` |
| OTel spans | Type name only | `InvalidOperationException` |
| Structured logs | Keep full message | `Object reference not set...` |
| CLI output | Keep full message | `Object reference not set...` |

### Debugging Recovery
1. See `NullReferenceException` in DLQ → check structured logs with same correlation ID
2. See `NpgsqlException:a3f8c1b2` in DB → grep logs for hash `a3f8c1b2`
3. OTel dashboard → click span → view `exception` event for full stack trace

### Testing
- **Test Location:** `tests/CorePulse.UnitTests/Diagnostics/`
- **Test Framework:** xUnit + FluentAssertions
- **Existing Tests:** `TelemetrySpecs.cs` line 101 (status code assertion still passes)

## Definition of Done

- [ ] ExceptionSanitizer utility created
- [ ] All 7 locations updated
- [ ] Unit tests written and passing
- [ ] Integration tests passing
- [ ] Structured logs保留完整消息
- [ ] CLI output保留完整消息
- [ ] Documentation updated

---

*Story created by 🌊 River (@aiox-sm)*
