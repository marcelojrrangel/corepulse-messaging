# Sprint Plan: Phase 1 Critical Fixes

| Field | Value |
|-------|-------|
| **Sprint Goal** | Fix all critical security vulnerabilities and establish open source community readiness |
| **Sprint Duration** | 5 days |
| **Technical Design Reference** | `docs/design/phase-1-critical-fixes-tdd.md` |
| **Team** | @aiox-dev (Dex), @aiox-qa (Quinn), @aiox-devops (Gage) |
| **Created By** | 🌊 River (@aiox-sm) |

---

## Sprint Backlog (Prioritized Stories)

### Story 1: Marten CVE Upgrade (Priority: CRITICAL)
**As a** security-conscious developer,  
**I want** to upgrade Marten from 8.0.0 to 8.37.0,  
**so that** known CVE vulnerabilities are resolved and the dependency graph is clean.

**Estimated Effort:** ~30 minutes  
**Assigned To:** @aiox-dev (Dex)  
**Quality Gate:** @aiox-qa (Quinn)

### Story 2: Community Files (Priority: HIGH)
**As a** project maintainer,  
**I want** to add CONTRIBUTING.md, CODE_OF_CONDUCT.md, and SECURITY.md files,  
**so that** the project is ready for open source community contributions.

**Estimated Effort:** ~2 hours  
**Assigned To:** @aiox-dev (Dex)  
**Quality Gate:** @aiox-qa (Quinn)

### Story 3: Exception Sanitization (Priority: HIGH)
**As a** security architect,  
**I want** to sanitize exception messages in transport and OTel surfaces,  
**so that** PII and internal details are not leaked to external systems.

**Estimated Effort:** ~4 hours  
**Assigned To:** @aiox-dev (Dex)  
**Quality Gate:** @aiox-qa (Quinn)

### Story 4: RabbitMQ Credentials (Priority: HIGH)
**As a** DevOps engineer,  
**I want** to validate RabbitMQ credentials against unsafe defaults,  
**so that** guest/guest credentials are rejected on non-localhost connections.

**Estimated Effort:** ~2 hours  
**Assigned To:** @aiox-dev (Dex)  
**Quality Gate:** @aiox-qa (Quinn)

### Story 5: Dashboard Auth Default (Priority: HIGH)
**As a** security administrator,  
**I want** dashboard authentication enabled by default with fail-closed behavior,  
**so that** the dashboard is secure by default while preserving local development UX.

**Estimated Effort:** ~3 hours  
**Assigned To:** @aiox-dev (Dex)  
**Quality Gate:** @aiox-qa (Quinn)

---

## Daily Sprint Plan

### Day 1: Foundation & Quick Wins
**Goal:** Complete independent fixes and set up community readiness

| Time Block | Activity | Assignee | Deliverable |
|------------|----------|----------|-------------|
| Morning | Story 1: Marten CVE Upgrade | @aiox-dev | 2 files modified, CVE resolved |
| Morning | Story 2: Community Files | @aiox-dev | 3 new files created |
| Afternoon | Story 1 & 2 verification | @aiox-qa | All tests pass, no vulnerabilities |
| Afternoon | CI/CD setup for Phase 1 | @aiox-devops | Branch `feat/phase1-critical-fixes` ready |

**End of Day 1 Status:**
- ✅ Marten CVE upgrade complete
- ✅ Community files added
- ✅ CI/CD pipeline ready for Phase 1

### Day 2: Security Foundations
**Goal:** Implement exception sanitization utility and core changes

| Time Block | Activity | Assignee | Deliverable |
|------------|----------|----------|-------------|
| Morning | Story 3: Create ExceptionSanitizer utility | @aiox-dev | New utility class in CorePulse.Core |
| Morning | Story 3: Unit tests for sanitizer | @aiox-dev | Test coverage for utility |
| Afternoon | Story 3: ConsumerHost.cs changes | @aiox-dev | 2 locations updated |
| Afternoon | Story 3: TelemetryFilter.cs changes | @aiox-dev | 3 locations updated |
| Afternoon | Story 3 verification | @aiox-qa | All telemetry tests pass |

**End of Day 2 Status:**
- ✅ ExceptionSanitizer utility created
- ✅ ConsumerHost.cs sanitized
- ✅ TelemetryFilter.cs sanitized
- ✅ Unit tests passing

### Day 3: Security Enhancements
**Goal:** Complete exception sanitization and implement RabbitMQ validation

| Time Block | Activity | Assignee | Deliverable |
|------------|----------|----------|-------------|
| Morning | Story 3: OutboxDispatcherService.cs changes | @aiox-dev | 2 locations updated |
| Morning | Story 3: Integration tests | @aiox-dev | End-to-end verification |
| Afternoon | Story 4: RabbitMQ credential validation | @aiox-dev | Validation method added |
| Afternoon | Story 4: Unit tests for validation | @aiox-dev | Test coverage for validation |
| Afternoon | Story 3 & 4 verification | @aiox-qa | All tests pass |

**End of Day 3 Status:**
- ✅ Exception sanitization complete
- ✅ RabbitMQ validation implemented
- ✅ All security fixes tested

### Day 4: Dashboard Security
**Goal:** Implement dashboard authentication default with fail-closed behavior

| Time Block | Activity | Assignee | Deliverable |
|------------|----------|----------|-------------|
| Morning | Story 5: DashboardOptions.cs changes | @aiox-dev | New defaults and properties |
| Morning | Story 5: DashboardEndpointExtensions.cs changes | @aiox-dev | Fail-closed logic implemented |
| Afternoon | Story 5: Unit tests for dashboard auth | @aiox-dev | Test coverage for auth |
| Afternoon | Story 5: Integration tests | @aiox-dev | End-to-end verification |
| Afternoon | Story 5 verification | @aiox-qa | All tests pass |

**End of Day 4 Status:**
- ✅ Dashboard authentication enabled by default
- ✅ Fail-closed behavior implemented
- ✅ Local development bypass preserved
- ✅ Environment variable override working

### Day 5: Final Verification & Release Prep
**Goal:** Complete verification, documentation, and release preparation

| Time Block | Activity | Assignee | Deliverable |
|------------|----------|----------|-------------|
| Morning | Full test suite verification | @aiox-qa | All tests pass |
| Morning | Security audit verification | @aiox-qa | No vulnerabilities remain |
| Afternoon | CHANGELOG.md update | @aiox-dev | Phase 1 changes documented |
| Afternoon | Final CI/CD verification | @aiox-devops | Build passes on all platforms |
| Afternoon | Sprint retrospective | All | Lessons learned documented |

**End of Day 5 Status:**
- ✅ All Phase 1 fixes complete
- ✅ All tests passing
- ✅ Documentation updated
- ✅ Ready for release

---

## Story Breakdown with Acceptance Criteria

### Story 1: Marten CVE Upgrade

**Acceptance Criteria:**
1. Marten version upgraded from 8.0.0 to 8.37.0 in `Directory.Packages.props`
2. `NU1904` suppression removed from `CorePulse.Storage.Marten.csproj`
3. `dotnet list package --vulnerable` shows clean for Marten
4. Full test suite passes without changes
5. `dotnet restore` completes successfully

**Technical Details:**
- Files to modify: 2
- Risk level: Low (no API surface changes)
- Rollback strategy: Revert version change and re-add suppression

### Story 2: Community Files

**Acceptance Criteria:**
1. `CONTRIBUTING.md` created with contribution guidelines
2. `CODE_OF_CONDUCT.md` created with Contributor Covenant v2.1
3. `SECURITY.md` created with vulnerability reporting process
4. `README.md` updated with links to community files
5. `.github/ISSUE_TEMPLATE/bug_report.md` references SECURITY.md

**Technical Details:**
- Files to create: 3
- Files to modify: 2
- Risk level: Very Low (documentation only)

### Story 3: Exception Sanitization

**Acceptance Criteria:**
1. `ExceptionSanitizer` utility created in `CorePulse.Core/Diagnostics/`
2. `ToSafeReason()` method returns only exception type name
3. `ToSafeLastError()` method returns type name + truncated hash
4. ConsumerHost.cs (2 locations) uses sanitized messages
5. TelemetryFilter.cs (3 locations) uses sanitized messages
6. OutboxDispatcherService.cs (2 locations) uses sanitized messages
7. Structured logs and CLI output保留完整消息
8. Unit tests verify sanitization behavior
9. Integration tests verify end-to-end flow

**Technical Details:**
- Files to create: 1 utility + 1 test file
- Files to modify: 3 production files
- Risk level: Medium (debugging workflow changes)
- Debugging recovery: Use correlation IDs and hash lookup

### Story 4: RabbitMQ Credentials

**Acceptance Criteria:**
1. `ValidateForEndpoint()` method added to `RabbitMqOptions`
2. Validation rejects guest/guest on non-localhost connections
3. Validation allows guest/guest on localhost
4. Validation allows custom credentials on any host
5. Clear error message provided for validation failures
6. Unit tests verify all validation scenarios
7. Existing tests continue to pass

**Technical Details:**
- Files to modify: 2
- Files to create: 1 test file
- Risk level: Low (intentional breaking change for security)
- Backward compatibility: Localhost development preserved

### Story 5: Dashboard Auth Default

**Acceptance Criteria:**
1. `RequireAuthentication` defaults to `true`
2. `AllowLocalWithoutAuth` property added (defaults to `true`)
3. Fail-closed behavior when auth enabled but no ApiKey configured
4. 503 response with clear error message for misconfiguration
5. `COREPULSE_DASHBOARD_AUTH=false` environment variable override
6. Localhost bypass preserved for development
7. Unit tests verify default options
8. Integration tests verify auth flow

**Technical Details:**
- Files to modify: 2
- Files to create: 1 test file
- Risk level: Medium (breaking change for existing users)
- Migration guide: Provided in technical design document

---

## Definition of Done

### For Each Story:
- [ ] All acceptance criteria met
- [ ] Code follows project coding standards
- [ ] Unit tests written and passing
- [ ] Integration tests written and passing (where applicable)
- [ ] Code reviewed by at least one team member
- [ ] Documentation updated (if applicable)
- [ ] No security vulnerabilities introduced
- [ ] Backward compatibility considered (breaking changes documented)

### For Sprint:
- [ ] All 5 stories completed
- [ ] Full test suite passing
- [ ] `dotnet build --configuration Release` successful
- [ ] `dotnet list package --vulnerable` shows clean
- [ ] CHANGELOG.md updated with Phase 1 changes
- [ ] Technical design document marked as "Implemented"
- [ ] Branch `feat/phase1-critical-fixes` ready for PR
- [ ] Sprint retrospective completed

### Quality Gates:
- [ ] **Pre-Commit (@aiox-dev):** Run before marking story complete
- [ ] **Pre-PR (@aiox-devops):** Run before creating pull request
- [ ] **Pre-Deployment (@aiox-devops):** Run before production deploy (if applicable)

---

## Risk Mitigation Plan

### High-Risk Items:

**1. Dashboard Auth Breaking Change (Story 5)**
- **Risk:** Existing users without dashboard config will get 503 errors
- **Mitigation:** 
  - `AllowLocalWithoutAuth` preserves local development UX
  - Environment variable `COREPULSE_DASHBOARD_AUTH=false` provides escape hatch
  - Clear error messages guide users to fix configuration
  - Migration guide documented in technical design

**2. Exception Sanitization Debugging Impact (Story 3)**
- **Risk:** Developers may lose debugging context
- **Mitigation:**
  - Structured logs保留完整消息
  - CLI output保留完整消息
  - Hash-based correlation for database errors
  - OTel span events still capture full exception details

**3. RabbitMQ Credential Validation (Story 4)**
- **Risk:** Breaking change for users with guest/guest on remote hosts
- **Mitigation:**
  - Validation only triggers on non-localhost connections
  - Clear error message explains the issue
  - Localhost development preserved
  - Users were already experiencing connection failures

### Medium-Risk Items:

**1. Marten Version Upgrade (Story 1)**
- **Risk:** Transitive dependency incompatibilities
- **Mitigation:**
  - Marten 8.x maintains backward compatibility
  - Raw SQL only (no Marten session API used)
  - Full test suite verification

**2. CI/CD Pipeline Integration**
- **Risk:** Build failures on different platforms
- **Mitigation:**
  - Test on Windows, Linux, and macOS
  - Verify .NET 10 SDK compatibility
  - Docker integration tests

### Low-Risk Items:

**1. Community Files (Story 2)**
- **Risk:** Generic content not project-specific
- **Mitigation:**
  - Customize for .NET ecosystem
  - Reference actual project structure
  - Use placeholder contact info

---

## Team Assignments & Responsibilities

### @aiox-dev (Dex) - Implementation
- **Primary Responsibility:** Implement all 5 stories
- **Daily Tasks:**
  - Morning: Implement story tasks
  - Afternoon: Write tests and verify
- **Handoff Points:**
  - After each story completion → @aiox-qa for verification
  - After all stories → @aiox-devops for CI/CD

### @aiox-qa (Quinn) - Testing & Verification
- **Primary Responsibility:** Verify all implementations
- **Daily Tasks:**
  - Morning: Review previous day's implementation
  - Afternoon: Run full test suite verification
- **Quality Gates:**
  - Pre-Commit: Code review and test verification
  - Pre-PR: Full integration test suite
  - Pre-Deployment: Security audit verification

### @aiox-devops (Gage) - CI/CD & Git Operations
- **Primary Responsibility:** Manage branch, CI/CD, and release
- **Daily Tasks:**
  - Monitor build status
  - Manage branch `feat/phase1-critical-fixes`
  - Prepare for PR creation
- **Handoff Points:**
  - After sprint completion → Create PR
  - After PR approval → Merge to main

---

## Communication Plan

### Daily Standup (15 minutes)
- **Time:** Start of each day
- **Participants:** All team members
- **Format:**
  1. What did I complete yesterday?
  2. What will I work on today?
  3. Any blockers?

### Progress Tracking
- **Tool:** Git commits with conventional commit messages
- **Branch:** `feat/phase1-critical-fixes`
- **Commit Sequence:**
  1. `fix(deps): upgrade Marten 8.0.0 → 8.37.0 to resolve CVE`
  2. `docs: add CONTRIBUTING.md, CODE_OF_CONDUCT.md, SECURITY.md`
  3. `fix(security): sanitize exception messages in transport and OTel surfaces`
  4. `fix(security): validate RabbitMQ credentials against unsafe defaults`
  5. `fix(security): enable dashboard authentication by default with fail-closed`
  6. `docs: update CHANGELOG.md for v0.2.0 Phase 1 fixes`

### Escalation Path
- **Technical Issues:** @aiox-dev → @aiox-architect
- **Process Issues:** @aiox-dev → @aiox-sm (River)
- **Quality Issues:** @aiox-dev → @aiox-qa

---

## Success Metrics

### Quantitative:
- **Security:** 0 known CVEs in dependency graph
- **Test Coverage:** ≥ 90% for new code
- **Build Success:** 100% on all platforms
- **Story Completion:** 5/5 stories completed

### Qualitative:
- **Developer Experience:** Clear error messages for misconfigurations
- **Community Readiness:** Complete contribution guidelines
- **Security Posture:** Secure by default with escape hatches
- **Documentation:** Comprehensive technical design and migration guides

---

## Appendix: Technical Design Reference Summary

For detailed implementation guidance, refer to:
- **Full Technical Design:** `docs/design/phase-1-critical-fixes-tdd.md`
- **File Locations:** Specific line numbers and code changes documented
- **Test Patterns:** Existing test patterns to follow
- **Rollback Strategies:** For each fix if needed

---

*Created by 🌊 River (@aiox-sm) - Scrum Master*  
*Date: 2026-07-27*  
*Sprint: Phase 1 Critical Fixes*
