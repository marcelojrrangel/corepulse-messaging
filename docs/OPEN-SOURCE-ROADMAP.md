# CorePulse — Open Source Release Roadmap

| Field | Value |
|-------|-------|
| **Author** | AIOX Team |
| **Date** | 2026-07-27 |
| **Status** | Active |
| **Target** | v1.0.0 stable — public open source launch |

---

## Overview

```
Phase 1 (CRITICAL)     Phase 2 (HIGH)         Phase 3 (MEDIUM)
═════════════════      ═══════════════        ═══════════════
Security fixes         Quality & DX           Polish & Launch
Community files        Code quality           Performance
                       English docs           Cross-platform
                                                   
[5 stories]            [6 stories]            [7 stories]
~2 days                ~5 days                ~1 week
       │                      │                      │
       ▼                      ▼                      ▼
   RELEASE GATE 1        RELEASE GATE 2        PUBLIC LAUNCH
```

---

## PHASE 1 — CRITICAL (Security & Community)

**Sprint**: Active — see `SPRINT-PHASE1-CRITICAL-FIXES.md`
**Duration**: 2 days | **Stories**: 5 | **Blocking**: Yes (must complete before any public announcement)

| ID | Story | Effort | Agent | Status |
|----|-------|--------|-------|--------|
| E0-01 | Upgrade Marten 8.0.0 → 8.37.0 (CVE) | 30 min | @aiox-dev | Ready |
| E0-02 | Add CONTRIBUTING.md, CODE_OF_CONDUCT.md, SECURITY.md | 2h | @aiox-dev | Ready |
| E0-03 | Sanitize exception messages in transport/OTel | 4h | @aiox-dev | Ready |
| E0-04 | Validate RabbitMQ guest/guest credentials | 2h | @aiox-dev | Ready |
| E0-05 | Enable Dashboard auth by default (fail-closed) | 3h | @aiox-dev | Ready |

**Gate 1 Criteria**:
- [ ] `dotnet list package --vulnerable` returns clean
- [ ] All 148+ tests passing
- [ ] No `ex.Message` in transport headers or OTel spans
- [ ] Dashboard requires API key by default
- [ ] CONTRIBUTING.md, CODE_OF_CONDUCT.md, SECURITY.md present
- [ ] CHANGELOG.md updated with all Phase 1 changes

---

## PHASE 2 — HIGH (Quality & Developer Experience)

**Sprint**: Pending (starts after Gate 1)
**Duration**: 5 days | **Stories**: 6 | **Blocking**: No (can start after Gate 1)

| ID | Story | Effort | Agent | Priority |
|----|-------|--------|-------|----------|
| E1-01 | Add English README (bilingual) | 3h | @aiox-dev | HIGH |
| E1-02 | Add CI code coverage (coverlet + codecov) | 4h | @aiox-devops | HIGH |
| E1-03 | Fix race condition in MessageBus producer creation | 2h | @aiox-dev | HIGH |
| E1-04 | Add type resolver for OutboxDispatcher | 4h | @aiox-dev | HIGH |
| E1-05 | Add EFCore integration tests | 1 day | @aiox-dev | HIGH |
| E1-06 | Extract shared test helpers (reduce duplication) | 4h | @aiox-dev | MEDIUM |

**Gate 2 Criteria**:
- [ ] README.md available in English (or bilingual)
- [ ] CI reports code coverage with minimum 70% threshold
- [ ] No race conditions in producer creation
- [ ] OutboxDispatcher resolves types from registered assemblies
- [ ] EFCore storage has integration tests
- [ ] Test helpers extracted (no more duplicate `IConsumeContext<T>` fakes)

---

## PHASE 3 — MEDIUM (Polish & Launch Readiness)

**Sprint**: Pending (starts after Gate 2)
**Duration**: 1 week | **Stories**: 7 | **Blocking**: No (final polish before public launch)

| ID | Story | Effort | Agent | Priority |
|----|-------|--------|-------|----------|
| E2-01 | Add security scanning to CI (CodeQL/Dependabot) | 4h | @aiox-devops | HIGH |
| E2-02 | Cross-platform CI matrix (Linux + Windows + macOS) | 3h | @aiox-devops | HIGH |
| E2-03 | Refactor CLI Program.cs into separate command files | 4h | @aiox-dev | MEDIUM |
| E2-04 | Refactor ConsumerHost polling loop (signal-based) | 1 day | @aiox-dev | MEDIUM |
| E2-05 | Add tests for CLI, Dashboard, and Storage providers | 2 days | @aiox-dev | MEDIUM |
| E2-06 | Add GitHub issue/PR templates + CODEOWNERS | 2h | @aiox-devops | LOW |
| E2-07 | Remove committed BenchmarkDotNet artifacts | 30 min | @aiox-devops | LOW |

**Launch Criteria (v1.0.0 stable)**:
- [ ] All Phase 1 + Phase 2 criteria met
- [ ] CodeQL security scanning active
- [ ] CI runs on Linux, Windows, macOS
- [ ] CLI has test coverage
- [ ] Dashboard has test coverage
- [ ] No committed build artifacts in repo
- [ ] GitHub issue/PR templates present
- [ ] Performance benchmarks documented and committed

---

## Execution Order

```
Day 1:  E0-01 (Marten CVE) + E0-02 (Community Files)
Day 2:  E0-03 (Exception Sanitization) + E0-04 (RabbitMQ Credentials)
Day 3:  E0-05 (Dashboard Auth) → GATE 1 → Merge to main
Day 4:  E1-01 (English README) + E1-02 (CI Coverage)
Day 5:  E1-03 (Race Condition) + E1-04 (Type Resolver)
Day 6:  E1-05 (EFCore Tests) + E1-06 (Test Helpers) → GATE 2
Day 7:  E2-01 (Security Scanning) + E2-02 (Cross-Platform CI)
Day 8:  E2-03 (CLI Refactor) + E2-04 (ConsumerHost)
Day 9:  E2-05 (Additional Tests) + E2-06 (Templates) + E2-07 (Cleanup)
Day 10: Final verification → v1.0.0 stable release
```

---

## Branch Strategy

```
main ─────────────────────────────────────────────────────────►
  │                                                            │
  ├── feat/phase1-critical-fixes (merge after Gate 1) ────────┤
  │                                                            │
  ├── feat/phase2-quality-dx (merge after Gate 2) ────────────┤
  │                                                            │
  └── feat/phase3-polish-launch (merge before v1.0.0) ────────┘
```

---

## Risk Register

| Risk | Phase | Impact | Mitigation |
|------|-------|--------|------------|
| Marten 8.37 breaks Marten storage | 1 | Low (raw SQL only) | Verify `dotnet test` after upgrade |
| Dashboard auth default breaks existing users | 1 | Medium | `AllowLocalWithoutAuth` preserves local dev UX |
| Exception sanitization hurts debugging | 1 | Low | Hash correlation + logs unchanged |
| CI coverage tool adds build time | 2 | Low | Run only on main branch |
| Cross-platform CI flakiness | 3 | Medium | Use `continue-on-error` for non-Linux |

---

## Files Reference

| Document | Location |
|----------|----------|
| Technical Design | `docs/design/phase-1-critical-fixes-tdd.md` |
| Sprint Plan | `docs/stories/SPRINT-PHASE1-CRITICAL-FIXES.md` |
| Sprint Summary | `docs/stories/PHASE1-SPRINT-SUMMARY.md` |
| Story E0-01 | `docs/stories/E0-01-Marten-CVE-Upgrade.md` |
| Story E0-02 | `docs/stories/E0-02-Community-Files.md` |
| Story E0-03 | `docs/stories/E0-03-Exception-Sanitization.md` |
| Story E0-04 | `docs/stories/E0-04-RabbitMQ-Credentials.md` |
| Story E0-05 | `docs/stories/E0-05-Dashboard-Auth-Default.md` |
| This Roadmap | `docs/OPEN-SOURCE-ROADMAP.md` |

---

*Last updated: 2026-07-27 by AIOX Team*
