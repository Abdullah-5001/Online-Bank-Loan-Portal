# Harbor Bank — Online Bank Loan Portal

Final Year Project · Punjab Tianjin University of Technology (PTUT) · Muhammad Abdullah Mahmood

A full-stack loan origination portal with **KIBOR + spread pricing**, **debt-burden-ratio underwriting**,
**AES-256 encrypted documents**, **dual-officer (4-eyes) verification** and a **role-scoped repayment ledger**.

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core 10 Web API · Clean Architecture (Domain → Application → Infrastructure → API) |
| Data | SQL Server · Entity Framework Core 10 |
| Security | JWT (15 min, zero clock skew) · rotating refresh tokens in an HttpOnly cookie · bcrypt (WF 12) · AES-256-GCM · rate limiting · RFC 7807 errors |
| Frontend | React 19 · TypeScript · Vite · React Router · lucide icons · self-hosted Fraunces + Plus Jakarta Sans (navy & champagne-gold design system, scroll animations, reduced-motion aware) |
| Tests | xUnit — 68 unit and use-case tests |

---

## 1. Prerequisites

- .NET 10 SDK
- SQL Server (LocalDB, Express or Developer) — default connection: `Server=localhost;Database=HarborLoanPortalDb;Trusted_Connection=True`
- Node.js 20+ and npm

## 2. Configure secrets (one time)

Secrets are **never** stored in `appsettings.json`. From the repository root (PowerShell):

```powershell
powershell -ExecutionPolicy Bypass -File .\setup-dev-secrets.ps1
```

This stores a random `Jwt:SecretKey` (≥ 32 bytes) and a Base64 32-byte `DocumentStorage:EncryptionKey` in .NET User Secrets.
The API refuses to start if either is missing or too short.

> **Upgrading from the previous version?** The keys were renamed (`JwtSettings:SecretKey` → `Jwt:SecretKey`,
> `EncryptionSettings:AesKey` → `DocumentStorage:EncryptionKey`) and the database is now `HarborLoanPortalDb`,
> so run the script again. The old `OnlineBankLoanPortalDb` is not modified.

To use a different SQL Server instance:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.\SQLEXPRESS;Database=HarborLoanPortalDb;Trusted_Connection=True;TrustServerCertificate=True" --project .\src\LoanPortal.API
```

## 3. Run

```powershell
# Terminal 1 — API on http://localhost:5051
dotnet run --project .\src\LoanPortal.API --launch-profile http

# Terminal 2 — React app on http://localhost:5173
cd frontend
npm install
npm run dev
```

In **Development** the API creates the database on first start and seeds demonstration data
(users, 15 months of KIBOR history, six products and nine applications in every life-cycle state).
The Vite dev server proxies `/api` to the API, so the HttpOnly refresh cookie stays same-origin.

Optional single-process deployment: `npm run build:api` builds the React app into `src/LoanPortal.API/wwwroot`,
and the API serves it with SPA fallback and a strict Content-Security-Policy.

## 4. Demo accounts (development seed only)

| Role | Email | Password |
|---|---|---|
| Bank Administrator | admin@harborbank.pk | Admin@12345 |
| Loan Officer | bilal.ahmed@harborbank.pk · fatima.sheikh@harborbank.pk · usman.raza@harborbank.pk · ayesha.siddiqui@harborbank.pk | Officer@12345 |
| Customer | amina.khan@example.com (business, active loan) · zain.ali@example.com (car + top-up) · omar.farooq@example.com (revision requested) · hamza.qureshi@example.com (home loan in review) · mehwish.iqbal@example.com · sadia.rehman@example.com (new) · rabia.nadeem@example.com (rejected) · daniyal.hussain@example.com (fully repaid) | Customer@12345 |

All people, companies and CNIC numbers are fictional. KIBOR values are **illustrative** — publish the official
daily SBP sheet from *Admin → KIBOR rates* before using pricing for real decisions.

## 5. Tests

```powershell
dotnet test
```

Covers the EMI engine (Week 6 worked example, schedules close at exactly 0.00), DBR eligibility rules, all 16
dual-verification combinations, application life-cycle rules, document access control and file-signature
checks, KIBOR publishing, payment rules (Pakistan business date, duplicates, over-payment, loan closure),
lockout and refresh-token reuse detection.

## 5a. Troubleshooting — empty products / KIBOR on the landing page

Loan products and the KIBOR sheet are **reference data** and are now created automatically on every
startup when missing (in every environment, not only with the demo seed). If the landing page still
shows "We couldn't load our loan products" or the yellow/red status banner:

1. Open `http://localhost:5080/api/v1/system/status` — it reports `databaseReachable`, `activeProducts`,
   `kiborEffectiveDate`, `kiborStale` and a list of `issues`.
2. If the page doesn't load at all, the API is not running. Start it from the repo root with
   `dotnet run --project .\src\LoanPortal.API --launch-profile http` and read the console.
   - `Jwt:SecretKey` / `DocumentStorage:EncryptionKey` missing → run `.\setup-dev-secrets.ps1` once.
   - "A network-related or instance-specific error" → SQL Server / LocalDB is not running or the
     connection string in `appsettings.Development.json` is wrong.
3. Start the frontend (`npm run dev`) **after** the API — Vite proxies `/api` to port 5080.

Production: set `Database:BootstrapAdmin:Email` / `Password` (via secrets or env vars) to create the first
admin; demo customers are only seeded when `Database:SeedDemoData` is `true` (Development default).

## 6. Database & migrations

- Development: the schema is created automatically from the EF Core model (`Database:InitializeOnStartup`).
- Production: create migrations and apply them in a maintenance window. Once a migration exists, startup uses `Migrate()` automatically.

```powershell
dotnet tool install --global dotnet-ef
dotnet ef migrations add InitialCreate -p .\src\LoanPortal.Infrastructure -s .\src\LoanPortal.API -o Persistence\Migrations
dotnet ef database update -p .\src\LoanPortal.Infrastructure -s .\src\LoanPortal.API
```

If a development database was created before you added migrations, drop it once (`dotnet ef database drop`) so
migrations own the schema. `database/schema.sql` contains the generated SQL Server DDL for review.

## 7. Project structure

```
OnlineBankLoanPortal/
├── src/
│   ├── LoanPortal.Domain/          Entities with behaviour, enums, pure calculators (EMI, DBR, 4-eyes) — no dependencies
│   ├── LoanPortal.Application/     Use cases, DTOs, validation, ports (repository/crypto/clock interfaces)
│   ├── LoanPortal.Infrastructure/  EF Core + SQL Server, repositories, bcrypt, JWT, AES-GCM storage, seed data
│   └── LoanPortal.API/             Thin /api/v1 controllers, RFC 7807 handler, security headers, rate limits
├── tests/LoanPortal.UnitTests/     xUnit tests + in-memory repository fakes
├── frontend/                       React + TypeScript SPA
├── database/schema.sql             Generated DDL
└── docs/                           Architecture and API reference
```

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md), [docs/API.md](docs/API.md) and the UI previews in `docs/screenshots/`.
