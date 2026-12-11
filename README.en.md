# NetInfraCanvas

An open-source workspace for IT infrastructure inventory and network topology, designed around a .NET 10 API, SQL Server, and React + TypeScript web client.

## Current capabilities

- SQL Server schema for organizations, branches, infrastructure nodes, dynamic lists, racks, port connections, and virtual machines.
- Non-sensitive starter data for a sample organization, branch, room, rack, core switch, and camera list.
- ASP.NET Core API using Dapper and parameterized SQL for managing infrastructure nodes, dynamic lists and rows, and rack allocations.
- One-time first-administrator setup protected by a configured setup key, followed by username/password login and short-lived JWT access tokens.
- JWT bearer validation and Admin/Viewer authorization policies.
- AES-256-GCM encryption service for application secrets and ClosedXML-based Excel export service.
- API endpoints for node create/update/delete, persisted node positions, cable create/read/delete, rack allocation create/read/delete, dynamic-list and row CRUD, and Excel exports.
- React + TypeScript client connected to the API for asset CRUD, draggable topology, persistent cable connections, rack allocation, dynamic-list and row management, and Excel exports.
- Database-managed asset types and reusable property definitions, type-to-property assignments, and a parent/child asset tree.
- Persistent English/Persian language and light/dark appearance controls.
- Windows PowerShell setup and start scripts that keep local connection strings and cryptographic keys in .NET User Secrets outside the repository.

## Project status

This is an actively developed local MVP, not a complete implementation of every feature in the original specification. Refresh-token lifecycle, password disclosure, switch-port/VLAN management, live device polling, branch/map administration, and audit workflows are not implemented. The browser stores the short-lived access token in local storage. Complete these workflows, review security and operational controls, and run a deployment-specific review before production use.

The API requires deployment-provided JWT and encryption secrets. No default administrator credentials or credential samples are seeded. The first administrator is created through a one-time bootstrap endpoint protected by `Bootstrap__SetupKey`.

## Requirements

- .NET 10 SDK
- Node.js 20 or later
- SQL Server 2019 or later, or Azure SQL

## Local setup (Windows PowerShell)

1. For a fresh install, create an empty database and run [`database/001-initial.sql`](database/001-initial.sql) and [`database/002-register-existing-racks.sql`](database/002-register-existing-racks.sql). Skip this step if your database already exists.
2. From the repository root, run the one-time local setup script:

   ```powershell
   .\scripts\Setup-Local.ps1
   ```

   Enter the SQL host, database and login when prompted. The SQL password prompt is hidden. The script generates JWT and AES keys, stores settings in the current Windows user's .NET User Secrets directory, and prints the one-time administrator setup key. User Secrets are local development settings, not encrypted and not suitable as a production secret store. Do not share the setup key.

3. After saving local settings, run this command from the repository root to apply the required migrations, including the tables and starter properties. It uses the saved connection and does not print the password:

   ```powershell
   .\scripts\Update-Database.ps1
   ```

   If the asset type and property tables already exist, the script makes no changes. For an existing database with migrations 001 and 002, this is the only migration needed.

4. Open a PowerShell window at the repository root and start the API:

   ```powershell
   .\scripts\Start-Local.ps1
   ```

5. Open another PowerShell window at the repository root, install web dependencies once, then start the client:

   ```powershell
   cd web
   npm install  # first time only
   cd ..
   .\scripts\Start-Web.ps1
   ```

6. If the database has no users yet, in the web sign-in screen choose **First time here? Set up the first administrator**. Enter the one-time setup key printed by the setup script, choose an administrator username, and set a password of at least 12 characters. If an administrator already exists, skip bootstrap and sign in with that account. The bootstrap endpoint rejects setup after the first user exists.

For subsequent use, run only `Start-Local.ps1` and `Start-Web.ps1`; no SQL password or generated keys are prompted again. The example CORS policy allows the Vite development origin. Configure `Cors__Origins` and replace local User Secrets with a managed secret store before deployment. `Setup-Local.ps1` should only be used to configure or reconfigure this developer machine; it rotates the one-time setup key.

## Architecture and security notes

- The API uses Dapper directly; Entity Framework Core is not included.
- SQL is parameterized. JSON text columns have `ISJSON` constraints; a computed JSON-derived serial number column is indexed.
- Access tokens are issued at login and validated by JWT bearer middleware. Refresh tokens, password reset, and complete account management still need implementation.
- Drag nodes to move them; their positions are written to SQL. Drag a node's bottom handle to another node's top handle to create a persistent cable. Select a cable and press Delete to remove it.
- Admin users can add, edit and delete assets, connect devices, and allocate/unallocate devices in rack front and rear views. Deleting a node also deletes its cables and rack allocation; nodes with child assets cannot be deleted until those children are moved or removed.
- AES-256-GCM uses a fresh 96-bit nonce and 128-bit tag for each encrypted value. `Encryption__Key` must decode to exactly 32 bytes. Plan key rotation and backups before storing real credentials.
- The schema stores VM credentials as JSON; application code must encrypt those values before insertion and enforce password-view authorization before decryption.
- Date-time data is stored in UTC using `datetime2` columns.

## Build checks

Build the API with `dotnet build src/NetInfraCanvas.Api/NetInfraCanvas.Api.csproj` and the web client with `cd web; npm run build`.

## License

MIT. See [LICENSE](LICENSE).
