# NetInfraCanvas

NetInfraCanvas is an open-source IT infrastructure inventory and network topology workspace. It brings branch assets, device details, rack placement, reusable properties, port/VLAN information, and editable network diagrams into one web application.

> **Project status:** early release / active development. The application is useful for local evaluation and controlled pilots. Review the security and operations notes below before using it with production credentials or exposing it to the internet.

[فارسی بخوانید — README فارسی](README.fa.md) · [Local installation and server deployment (English)](docs/installation.en.md) · [راهنمای نصب فارسی](docs/installation.fa.md)

## What it can do today

- Manage organizations, branches, and a parent/child tree of infrastructure assets.
- Define asset types and reusable property definitions, then assign properties to types. Asset details can hold typed values and descriptions; password values use the AES-256-GCM service.
- View and edit device interfaces, port types, VLANs, tagged/untagged memberships, port notes, and topology connections.
- Place equipment into rack front/rear elevations and manage dynamic custom lists.
- Create multiple topologies for a branch, select existing assets, and keep each topology's node placement, size, style, and cable layout independent.
- Edit diagrams with pan/zoom, selection, resize, alignment, z-order, colors/transparency, cable labels/direction/status, background images, and explicit save/cancel actions. Duplicate a topology to start a separate diagram.
- Export diagrams to SVG/PDF and inventory/list data to Excel.
- Switch between English/LTR and Persian/RTL, and between dark and light appearance.
- Sign in with JWT authentication and Admin/Viewer roles. The initial Admin is created through a one-time bootstrap flow; no default username/password is seeded.

The demo data is synthetic and uses documentation-only IP addresses. It creates a small firewall/core/access/NVR/camera topology for exploration.

## Technology

- ASP.NET Core Web API on .NET 10; Dapper for SQL access (no Entity Framework Core).
- SQL Server 2019+ or Azure SQL; versioned T-SQL scripts in `database/`.
- React 19, TypeScript, Vite, React Flow (`@xyflow/react`), TanStack Table, and i18next.
- ClosedXML for `.xlsx` generation.

## Quick start on Windows

For new users, follow the step-by-step [English installation guide](docs/installation.en.md) or [راهنمای نصب فارسی](docs/installation.fa.md). In short:

1. Install .NET 10 SDK, Node.js LTS, and SQL Server. Start with a new empty database.
2. Clone/download this repository. In SSMS, select the empty database and execute `database/001-initial.sql`, followed by `database/002-register-existing-racks.sql`.
3. From the repository folder run `.\scripts\Setup-Local.ps1`, then `.\scripts\Update-Database.ps1`.
4. Optional: run `.\scripts\Install-DemoData.ps1` to add the sample topology.
5. In one PowerShell window run `.\scripts\Start-Local.ps1`. In another run `.\scripts\Start-Web.ps1` after the first `npm install` in `web/`.
6. Browse to `http://localhost:5173`. Create the first Admin using the one-time setup key printed by `Setup-Local.ps1`.

The helper scripts are designed for Windows PowerShell. They keep local settings in the current Windows user's .NET User Secrets folder, outside the Git checkout. They do not configure a production server.

## Database setup and upgrades

For a **brand-new empty database**, run `database/001-initial.sql`, then `database/002-register-existing-racks.sql` once. Then use `scripts/Update-Database.ps1` to apply/check migrations 003–011 in order. For an existing installation, do not rerun 001 or 002: back up the database, pull the source, then run `Update-Database.ps1`. The migration runner checks schema objects and does not delete application data. Review each SQL file before adapting the process to an organization-specific production change policy.

To populate the optional synthetic demo, run `scripts/Install-DemoData.ps1` after migrations. The SQL script is idempotent and only inserts missing sample rows; it does not update or delete existing rows. It creates no login and no real credentials. On a used database it adds a demo organization, assets, list rows, and topology, so use it only if you want those extra records.

## Production and server deployment

See the [server deployment section in the English guide](docs/installation.en.md#deploy-to-a-windows-server-with-iis) or [راهنمای استقرار IIS](docs/installation.fa.md#استقرار-روی-سرور-ویندوز-با-iis). A server installation needs an HTTPS endpoint, a dedicated least-privilege SQL login, persistent JWT/encryption keys, restricted secret access, a backup/restore plan, and a configured CORS origin. Local User Secrets are for development, not a production secret vault. Never use `sa` for the application on a shared or production server.

The checked-in helper scripts do not configure IIS, Linux services, TLS certificates, firewalls, backups, or secret rotation. There is no Docker deployment file at this time. Treat an internet-facing deployment as an operations/security project and validate it in a staging environment first.

## Known scope and limitations

- The repository is under active development; review permissions and workflows before relying on it as the sole source of inventory truth.
- JWT access tokens are stored by the current browser client in local storage. A complete refresh-token lifecycle and password recovery flow are not provided.
- The application does not discover devices or poll SNMP/agents for live status. Port/VLAN records are managed by users.
- VM schema exists, but a full hypervisor integration and VM administration workflow are not part of this release.
- Audit/event history, automated backup, key rotation tooling, and production monitoring are not included.
- Topologies have practical database/application bounds; the canvas supports zooming and large diagrams but is not mathematically unbounded.
- Topology copies duplicate diagram membership and cable records while referring to the same underlying physical assets. Editing the shared asset itself affects its details wherever that asset is used.
- No default administrator credentials are included. Keep the one-time bootstrap key private and create the first Admin yourself.

## Build from source

```powershell
dotnet build src/NetInfraCanvas.Api/NetInfraCanvas.Api.csproj --configuration Release
Set-Location web
npm ci
npm run build
```

See [CONTRIBUTING.md](CONTRIBUTING.md) for change and schema guidelines. Read [SECURITY.md](SECURITY.md) before reporting security issues. The project is distributed under the [MIT License](LICENSE).

## Roadmap

Planned areas include a safer access-token renewal flow, audit history, operational health/backup guidance, fuller VM workflows, and additional automated integration coverage. Roadmap items are intentions and are not represented as delivered features.
