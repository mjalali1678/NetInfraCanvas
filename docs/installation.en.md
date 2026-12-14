# NetInfraCanvas: installation and server guide

This guide is written for someone who may not work with software every day. Follow the sections in order. The quickest supported path is a Windows PC running PowerShell. The second half covers a Windows Server with IIS. Commands below are run from the repository folder unless a step says otherwise.

[فارسی: راهنمای نصب و استقرار](installation.fa.md) · [Back to project overview](../README.md)

## 1. What you need

### For a local Windows installation

1. **Windows 10/11** and permission to install programs.
2. **.NET 10 SDK** (choose the SDK, not just the runtime): [official .NET 10 download](https://dotnet.microsoft.com/download/dotnet/10.0). After installation, open a new PowerShell window and run `dotnet --version`. It should print a version beginning with `10.`.
3. **Node.js LTS**: install the current LTS release from [nodejs.org](https://nodejs.org/en/download). Node.js includes npm. Open a new PowerShell window and run `node --version` and `npm --version` to check both are recognized.
4. **SQL Server 2019 or later** (SQL Server Express is enough for a small local trial) and SQL Server Management Studio (SSMS) if you want a graphical tool for creating the database and running scripts. SQL Server and SSMS are separate downloads. Use Microsoft's official SQL Server and SSMS download pages.
5. A copy of this repository. Install Git from [git-scm.com](https://git-scm.com/download/win), or download the GitHub repository as a ZIP and extract it to a folder you can find again, for example `C:\NetInfraCanvas`.

The setup script connects with SQL username/password authentication. In SQL Server, Mixed Mode authentication must be enabled and the SQL service must accept connections. Prefer a dedicated SQL login for the application. Do not use the `sa` login on a shared or production server. If SQL Server is on another machine, ask its administrator for the server/instance address, database name, a dedicated login, and firewall/network access. Never put the password in a command or send it in chat.

### For a server

Use a supported Windows Server version with IIS, a SQL Server reachable from the web server, a DNS name, and an HTTPS certificate. You also need administrator access to install the .NET 10 Hosting Bundle and configure IIS. See section 8 before exposing the app to users.

## 2. Get the source and open the right folder

With Git installed, open PowerShell and run:

```powershell
cd C:\
git clone https://github.com/mjalali1678/NetInfraCanvas.git
cd .\NetInfraCanvas
```

If you downloaded a ZIP instead, use `cd` to enter the extracted folder. Confirm you are in the correct place with:

```powershell
Get-ChildItem
```

You should see `database`, `scripts`, `src`, and `web`. Every project command in this guide must be run from this root folder unless it explicitly says to enter `web`.

## 3. Create a database (fresh installation only)

Skip this section if you already have a NetInfraCanvas database with data. **Do not run the initial scripts against a database that already contains application data.**

1. Open SSMS and connect to your SQL Server.
2. In Object Explorer, right-click **Databases** → **New Database…**. Enter `NetInfraCanvas`, then click **OK**.
3. In the top toolbar choose the `NetInfraCanvas` database from the database dropdown.
4. In File Explorer, open this repository's `database` folder and open `001-initial.sql` in SSMS (File → Open → File).
5. Check the selected database says `NetInfraCanvas`, then click **Execute** (or press F5). Wait for the “Query executed successfully” message.
6. Open and execute `002-register-existing-racks.sql` the same way, still with `NetInfraCanvas` selected.

These two files create the initial schema and a small, non-sensitive starter record. If either script reports an error, stop and read the message. Do not repeatedly execute scripts against a database with a partially failed setup. Take a backup and ask an administrator to inspect the failed database before continuing.

## 4. Save the local connection and keys

From the repository root, run:

```powershell
.\scripts\Setup-Local.ps1
```

Answer the prompts:

- `SQL Server address`: press Enter for `localhost` when SQL Server is on this PC. For a named instance, ask the installer/admin for the exact address (for example `localhost\SQLEXPRESS`). For remote SQL, enter the server name/IP supplied by the administrator.
- `Database name`: press Enter for `NetInfraCanvas`.
- `SQL username`: enter the dedicated login. The prompt defaults to `sa` only to accommodate older local installations; use a separate login when possible.
- `SQL password`: type the password and press Enter. The characters are hidden while typing.

The script stores the connection, a JWT signing key, an encryption key, and a one-time Admin setup key in the current Windows profile, outside the repository. It prints the one-time setup key once; keep it private until you use it in section 7. Do not send it to anyone or commit it. Running this setup script again creates a new setup key, so do not rerun it casually after creating the administrator.

## 5. Apply database updates

Still at the repository root, run:

```powershell
.\scripts\Update-Database.ps1
```

The script reads the saved connection and applies/checks migrations 003 through 011. It also installs starter asset types and properties. It should end with a message that asset types, topology tools, encrypted properties, device ports, and VLANs are ready.

For later upgrades, first make a database backup, update the source code, and run this same command. Do not rerun `001-initial.sql` or `002-register-existing-racks.sql` on an existing installation. If the script stops with an error, save the complete error and stop; do not delete columns or tables to make it continue.

## 6. Add optional demo records

This step is optional. It adds a sample organization, server room, rack, firewall, switches, NVR, cameras, ports, cables, list rows, and a topology named **Demo Network Lab**.

```powershell
.\scripts\Install-DemoData.ps1
```

It only inserts missing demo rows; it does not update or delete rows. It creates no user account and no real password. On an existing database it will add these demo records, so skip it if you do not want them. The demo IP addresses are reserved for documentation and are not real reachable devices.

## 7. Start the app and create the first administrator

Keep the API and web client in separate PowerShell windows.

### Window 1: API

From the repository root:

```powershell
.\scripts\Start-Local.ps1
```

Leave this window open. The API should report that it is listening on `http://localhost:5000`. To stop it later, click this window and press **Ctrl+C**.

### Window 2: web client

Open a second PowerShell window and enter the repository root. Install the web packages once:

```powershell
cd .\web
npm install
cd ..
```

Then start the web client:

```powershell
.\scripts\Start-Web.ps1
```

Leave this window open. Visit **http://localhost:5173** in your browser. On first use, choose **First time here? Set up the first administrator**. Enter the setup key printed in section 4, choose a username, and create a password with at least 12 characters. Sign in using the account you just created. If an Admin already exists, do not use the bootstrap option; sign in normally. The bootstrap endpoint only works while the database has no users.

When finished, press **Ctrl+C** in both PowerShell windows. Next time, start only `Start-Local.ps1` and `Start-Web.ps1`; the SQL password and generated keys are not prompted again. For subsequent browser sessions, open the same address and sign in.

## 8. Deploy to a Windows Server with IIS

This is an outline for a system administrator. The repository does not include an automated production deployment script. Test the steps in a staging environment first.

### 8.1 Prepare the server and database

1. Install IIS and the IIS Management Console using **Server Manager → Add roles and features → Web Server (IIS)**.
2. Install the **.NET 10 Hosting Bundle** on the IIS server. It installs the ASP.NET Core Module used by IIS. Restart IIS (or the server) after installation. See Microsoft's [ASP.NET Core Module](https://learn.microsoft.com/aspnet/core/host-and-deploy/aspnet-core-module?view=aspnetcore-10.0) and [Hosting Bundle](https://learn.microsoft.com/aspnet/core/host-and-deploy/iis/hosting-bundle?view=aspnetcore-10.0) instructions.
3. Ensure SQL Server is reachable from the web server. Create the database using section 3 if this is a new installation, then run migrations as in section 5. Use a dedicated SQL login and grant only the permissions required for the app and migrations. Restrict SQL firewall access to the web server/admin host.
4. Back up the database and decide how database backups and encryption-key backups will be protected and restored. The encrypted data cannot be recovered if its encryption key is lost.

### 8.2 Publish the API and web files

On a build machine with .NET 10 SDK and Node.js installed, from the repository root:

```powershell
dotnet publish .\src\NetInfraCanvas.Api\NetInfraCanvas.Api.csproj --configuration Release --output .\artifacts\api
Set-Location .\web
npm ci
$env:VITE_API_URL = 'https://api.example.com'
npm run build
```

Replace `api.example.com` with the real HTTPS host for the API. The client uses this API address when it is built. The web files are placed in `web\dist`; the API publish output is in `artifacts\api`.

Copy the API publish folder to a protected server folder, for example `C:\Apps\NetInfraCanvas\api`. Copy the **contents** of `web\dist` to a separate folder, for example `C:\Apps\NetInfraCanvas\web`.

### 8.3 Configure IIS sites

Create two IIS sites (or equivalent reverse-proxy routes):

- **Web site:** physical path `C:\Apps\NetInfraCanvas\web`, HTTPS binding for the user-facing DNS name, and a default document `index.html`. Configure a Single Page Application fallback so client routes return `index.html` (IIS URL Rewrite is commonly used for this). Do not expose the API publish folder as the web site's static directory.
- **API site:** physical path `C:\Apps\NetInfraCanvas\api`, HTTPS binding for `api.example.com`, and an application pool with **No Managed Code**. The published API includes `web.config`; IIS uses it to start ASP.NET Core.

Install valid TLS certificates and redirect HTTP to HTTPS at IIS/reverse proxy. In IIS, use a dedicated application-pool identity. Give that identity read/execute access to the API folder and write access only to folders the app must write to. Do not give it administrator rights.

For the web site's SPA fallback, install the IIS **URL Rewrite** module, then create a `web.config` in the web folder with the following rule (keep any existing required settings if you already have a web.config):

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <system.webServer>
    <rewrite>
      <rules>
        <rule name="NetInfraCanvas SPA fallback" stopProcessing="true">
          <match url=".*" />
          <conditions logicalGrouping="MatchAll">
            <add input="{REQUEST_FILENAME}" matchType="IsFile" negate="true" />
            <add input="{REQUEST_FILENAME}" matchType="IsDirectory" negate="true" />
          </conditions>
          <action type="Rewrite" url="/" />
        </rule>
      </rules>
    </rewrite>
  </system.webServer>
</configuration>
```

### 8.4 Set server configuration safely

The API requires these configuration values (environment variables use double underscores for `:`):

- `ConnectionStrings__DefaultConnection`
- `Jwt__Issuer` (for example `NetInfraCanvas`)
- `Jwt__Audience` (for example `NetInfraCanvas.Web`)
- `Jwt__SigningKey` (a strong, persistent signing secret; changing it signs out users)
- `Encryption__Key` (Base64 encoding of exactly 32 random bytes; back it up securely because existing encrypted values depend on it)
- `Bootstrap__SetupKey` (a random one-time value, used only to create the first administrator)
- `Cors__Origins__0` (the exact web origin, for example `https://app.example.com`)
- `ASPNETCORE_ENVIRONMENT=Production`

Set these for the API worker using an organization-approved secret store or a server configuration location protected from ordinary users and source control. Limit read access to server administrators and the API identity; do not paste secrets in tickets or commit them. Do not use `Setup-Local.ps1`'s User Secrets as an IIS production secret store. Do not use `sa`; use a dedicated SQL login. Keep the JWT/encryption keys stable across restarts and deployments, and maintain a protected backup of the encryption key.

If configuring environment variables in IIS `web.config`, understand that values written there may be readable by anyone who can read the file. Restrict its ACL and use IIS/Windows protected configuration or your organization's secret management solution. Restart the API application pool after changing configuration.

### 8.5 First login and operating the server

1. Verify `https://api.example.com/health` returns a healthy response.
2. Open the HTTPS web site and use the first-administrator bootstrap flow with the one-time setup key.
3. After the first Admin is created, remove/disable the bootstrap key from the server configuration and restart the API. Keep admin accounts protected and grant Viewer access where suitable.
4. Confirm sign-in, asset editing, topology save, exports, database backup, and restore in staging before inviting users.

Do not expose the development server (`npm run dev` or `Start-Local.ps1`) to a public network. Use the published files and IIS/HTTPS setup above.

## 9. Linux or another hosting platform

The API targets cross-platform .NET 10, and the React client builds to static files. The checked-in setup and database helper scripts are Windows PowerShell scripts that use Windows SQL client APIs; this guide does not certify them for Linux/macOS. On another platform, install the .NET 10 runtime, Node.js LTS, and SQL Server/Azure SQL connectivity, apply database scripts with an approved SQL client, provide the same API configuration through a protected service secret store, and host the API behind an HTTPS reverse proxy and the `web/dist` files as a static SPA. A platform-specific service definition, TLS, permissions, CORS origin, backup, and upgrade procedure must be created and validated by that platform's administrator.

## 10. Troubleshooting

| What you see | What to check |
| --- | --- |
| `dotnet` or `npm` is not recognized | Install the SDK/runtime from the official site, close and reopen PowerShell, then check `dotnet --version` or `npm --version`. |
| SQL login failed / cannot connect | Check SQL Server service, server/instance name, TCP/firewall access, Mixed Mode authentication, database name, login/password, and that the login can connect to that database. Re-run `Setup-Local.ps1` only to correct saved local connection settings. |
| API says a JWT or encryption setting is required | Run `Setup-Local.ps1` on a local development PC and then start the API. For IIS, configure the server settings in section 8.4. |
| Browser says Failed to fetch | Confirm the API window is running; open `http://localhost:5000/health`; confirm the browser address is `http://localhost:5173`; check that no firewall/VPN/browser extension blocks localhost. |
| Browser gets a CORS error | Local dev: use the supplied start scripts. IIS: set `Cors__Origins__0` to the exact browser origin including scheme and port, then restart the API. |
| Login says invalid credentials | Bootstrap once only when there are no users. Otherwise use the existing username/password; this project does not seed a default admin account. |
| Migration fails | Stop; preserve the full error. Confirm database selection and that the initial scripts were run only for a fresh database. Do not drop columns or rerun the initial scripts to bypass an error. Take a backup before trying a repair. |

## 11. Verify a source build

```powershell
dotnet build .\src\NetInfraCanvas.Api\NetInfraCanvas.Api.csproj --configuration Release
Set-Location .\web
npm ci
npm run build
```

The web build should finish with a Vite output summary and no TypeScript errors. See [the main README](../README.md), [contribution notes](../CONTRIBUTING.md), and [security policy](../SECURITY.md) for more information.
