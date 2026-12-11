# Security policy

## Supported versions

Security fixes are currently made against the latest source on the default branch.

## Reporting a vulnerability

Please do not report exploitable vulnerabilities in public issues. Use GitHub's private vulnerability reporting for this repository, or contact the maintainers privately before a public repository URL is announced.

Never include live passwords, JWT signing keys, encryption keys, setup keys, production connection strings, or customer data in an issue, pull request, log excerpt, or screenshot. Rotate any credential that has been exposed.

## Deployment notes

- Use a dedicated SQL login with least privilege; do not use `sa` for a deployed service.
- Store secrets in a managed secret store. Local .NET User Secrets are for development and are not an encrypted production vault.
- Configure trusted TLS certificates for SQL Server and HTTPS for the web/API hosts.
- Remove/disable the one-time bootstrap setup key after the first administrator has been created.
- Review token storage, refresh-token lifecycle, authorization, backups, audit logging, and key rotation before production deployment.
