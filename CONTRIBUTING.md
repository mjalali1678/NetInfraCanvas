# Contributing

Contributions are welcome. Keep pull requests focused and describe the user-facing change, database impact, and security considerations.

## Before opening a pull request

- Build the API: `dotnet build src/NetInfraCanvas.Api/NetInfraCanvas.Api.csproj --configuration Release`.
- Build the client: from `web/`, run `npm ci` and `npm run build`.
- For schema changes, update the SQL initialization script and document how an existing installation should migrate. Do not silently require users to recreate their database.
- Use Dapper and parameterized SQL for database access. Do not add Entity Framework Core.
- Never commit local secrets, credentials, customer data, generated `bin/`, `obj/`, `node_modules/`, or `dist/` output.
- Keep English and Persian UI strings together in `web/src/ui/i18n.ts` and check both LTR and RTL layouts.

## Security reports

Follow [SECURITY.md](SECURITY.md). Do not open a public issue containing a live credential or exploitable vulnerability details.
