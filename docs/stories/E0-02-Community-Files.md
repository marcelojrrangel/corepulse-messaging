# Story 1.2: Community Files

**Status:** Draft  
**Priority:** HIGH  
**Estimated Effort:** ~2 hours  
**Assigned To:** @aiox-dev (Dex)  
**Quality Gate:** @aiox-qa (Quinn)

---

## Story

**As a** project maintainer,  
**I want** to add CONTRIBUTING.md, CODE_OF_CONDUCT.md, and SECURITY.md files,  
**so that** the project is ready for open source community contributions.

## Acceptance Criteria

1. `CONTRIBUTING.md` created with contribution guidelines
2. `CODE_OF_CONDUCT.md` created with Contributor Covenant v2.1
3. `SECURITY.md` created with vulnerability reporting process
4. `README.md` updated with links to community files
5. `.github/ISSUE_TEMPLATE/bug_report.md` references SECURITY.md

## Tasks / Subtasks

- [ ] Create `CONTRIBUTING.md` at repository root
  - [ ] Include quick start guide for contributors
  - [ ] Document development setup prerequisites
  - [ ] Explain project structure
  - [ ] Define code guidelines and commit message format
  - [ ] Describe pull request process
- [ ] Create `CODE_OF_CONDUCT.md` at repository root
  - [ ] Use Contributor Covenant v2.1 template
  - [ ] Set enforcement contact to `security@corepulse.dev` (placeholder)
  - [ ] Include enforcement guidelines with 4 levels
- [ ] Create `SECURITY.md` at repository root
  - [ ] Document supported versions
  - [ ] Provide vulnerability reporting process
  - [ ] Include response timeline expectations
  - [ ] Reference security measures in CorePulse
- [ ] Update `README.md`
  - [ ] Add "Contributing" link to footer
  - [ ] Add "Security" link to footer
- [ ] Update `.github/ISSUE_TEMPLATE/bug_report.md`
  - [ ] Reference SECURITY.md for vulnerability reports

## Dev Notes

### Technical Design Reference
- **Full Document:** `docs/design/phase-1-critical-fixes-tdd.md` (Section: Fix 5)
- **Template Sources:** Contributor Covenant, GitHub Security Advisory pattern
- **Risk Level:** Very Low (documentation only)

### Files to Create
1. `CONTRIBUTING.md`
2. `CODE_OF_CONDUCT.md`
3. `SECURITY.md`

### Files to Modify
1. `README.md` (add links)
2. `.github/ISSUE_TEMPLATE/bug_report.md` (reference SECURITY.md)

### Content Guidelines
- **CONTRIBUTING.md:** Customize for .NET ecosystem, reference actual project structure
- **CODE_OF_CONDUCT.md:** Use standard Contributor Covenant v2.1
- **SECURITY.md:** Follow GitHub Security Advisory pattern

### Testing
- **No Code Tests Required:** Documentation only
- **Verification:** Review content accuracy and completeness

## Definition of Done

- [ ] All 3 community files created
- [ ] README.md updated with links
- [ ] Issue template updated
- [ ] Content reviewed for accuracy
- [ ] Links verified as working

---

*Story created by 🌊 River (@aiox-sm)*
