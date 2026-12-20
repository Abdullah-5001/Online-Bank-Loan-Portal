# Deployment

This project uses Neon PostgreSQL and .NET 10. Keep production credentials in the hosting control panel.

## Build

From this directory, run the following in PowerShell.

```powershell
Set-Location frontend
npm.cmd ci
if ($LASTEXITCODE -ne 0) { throw 'Dependency installation failed' }
npm.cmd run build:api
if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed' }
Set-Location ..
dotnet publish src/LoanPortal.API/LoanPortal.API.csproj -c Release -o publish
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
Test-Path publish/wwwroot/index.html
```

The final command should return True. For a Git-based host that runs only `dotnet publish`, commit the generated `src/LoanPortal.API/wwwroot` directory with the source. Rebuild it after frontend changes. Alternatively, run the frontend build before publishing in the host's build pipeline. Do not commit `node_modules` or the publish directory.

## Hosting settings

Set these privately in the hosting environment.

- `ASPNETCORE_ENVIRONMENT` = `Production`
- `DATABASE_URL` = your Neon connection URL, including its TLS options
- `Jwt__SecretKey` = a cryptographically random secret of at least 32 UTF-8 bytes
- `DocumentStorage__EncryptionKey` = a Base64-encoded random 32-byte key

Retain the existing encryption key for any previously encrypted documents. Ensure the application has persistent write access to `DocumentStorage__Path`, and back up encrypted files and keys securely. Never commit credentials or keys.

The application initializes the database on startup by default. Confirm the database and migration permissions before deployment. After applying migrations separately, set `Database__InitializeOnStartup` to `false` if desired. Demo seeding defaults to false.

Confirm the host supports the .NET 10 ASP.NET Core Hosting Bundle and the patched runtime. After deployment check `/`, `/health`, and `/api/v1/system/status`. The health endpoint checks database connectivity with a five-second timeout. Swagger UI is enabled only in Development.

If the site fails to start, inspect the hosting application's runtime/stdout logs. A successful publish log alone cannot confirm startup. Keep detailed logs private.
