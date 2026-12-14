# Security policy

## Supported versions

Security fixes are currently made against the latest source on the default branch.

## Reporting a vulnerability

Please do not report exploitable vulnerabilities in public issues. If GitHub private vulnerability reporting is enabled for this repository, submit a private report there. Otherwise, contact the maintainers through their GitHub profile and ask for a private reporting channel before sharing exploit details. Do not post secrets or proof-of-concept exploit details publicly.

Never include live passwords, JWT signing keys, encryption keys, setup keys, production connection strings, or customer data in an issue, pull request, log excerpt, or screenshot. Rotate any credential that has been exposed.

## Deployment notes

- Use a dedicated SQL login with least privilege; do not use `sa` for a deployed service.
- Store secrets in a managed secret store or a server configuration location protected from ordinary users. Local .NET User Secrets are for development and are not a production secret vault.
- Configure trusted TLS certificates for SQL Server and HTTPS for the web/API hosts.
- Remove/disable the one-time bootstrap setup key after the first administrator has been created.
- Browser access tokens currently use local storage, and a complete refresh-token lifecycle, automated backups, audit logging, and key-rotation tooling are not included. Review these operational and security limits before production deployment.
