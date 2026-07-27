# Security Policy

## Supported Versions

| Version | Supported |
|---------|-----------|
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

- Default-deny authentication on Dashboard
- Credential validation prevents guest/guest on remote hosts
- Exception sanitization prevents PII leakage in transport headers
- Central package management with NuGet audit enabled
- Dependency scanning via `dotnet list package --vulnerable`
