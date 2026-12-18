# Architecture

## Clean Architecture

```
            ┌──────────────────────────┐
React SPA → │ LoanPortal.API           │  controllers, auth, rate limits, RFC 7807, security headers
            └────────────┬─────────────┘
                         │ calls use cases (interfaces)
            ┌────────────▼─────────────┐      ┌─────────────────────────────┐
            │ LoanPortal.Application   │◄─────│ LoanPortal.Infrastructure    │ implements ports:
            │ use cases · DTOs · ports │      │ EF Core/SQL Server, bcrypt,  │ repositories, IClock,
            └────────────┬─────────────┘      │ JWT, AES-256-GCM, seeding    │ IDocumentStorage …
                         │                    └─────────────────────────────┘
            ┌────────────▼─────────────┐
            │ LoanPortal.Domain        │  entities + rules + calculators (no dependencies)
            └──────────────────────────┘
```

* **Domain** — aggregates enforce their own invariants. `LoanApplication` exposes `Submit`, `AssignOfficers`,
  `RecordDecision`, `Resubmit` and `RecordPayment`; nothing outside can set `Status` directly.
  `AmortizationCalculator`, `EligibilityCalculator` and `DualVerificationEvaluator` are pure functions.
* **Application** — one service per feature (Auth, Users, Kibor, Products, Eligibility, Applications,
  Documents, Payments, Dashboard). Each validates input (`Validator`, field-level errors), loads aggregates
  through repository ports, calls domain methods, saves through `IUnitOfWork`, and maps to DTOs with
  role-aware visibility. No EF Core, ASP.NET Core or crypto packages are referenced.
* **Infrastructure** — `AppDbContext` with one `IEntityTypeConfiguration` per entity (DECIMAL(18,2) money,
  rates DECIMAL(9,4), enums as strings, check constraints, unique composite indices, rowversion, SQL sequence).
* **API** — thin controllers; all errors flow through `GlobalExceptionHandler`.

## Pricing — KIBOR + spread

* Administrators publish the daily KIBOR sheet (bid/offer for 1W, 1M, 3M, 6M, 9M, 1Y); history is kept.
* Each product names a benchmark tenor and a spread: **annual rate = KIBOR offer (tenor) + spread**.
* On submission the KIBOR rate, its date, the spread and the resulting rate are **snapshotted** on the
  application, so later KIBOR or product changes never alter an existing loan.

## Underwriting — debt-burden ratio (DBR)

```
qualifying income  = salary + 80% × business profit
allowed installment = 40% × qualifying income − existing installments   (SBP consumer cap is 50%)
max eligible amount = present value of the allowed installment at the quoted rate and tenure (capped by product max)
```

Policy values live in `appsettings.json → LendingPolicy` and are validated at startup.

## EMI engine

`EMI = P·r·(1+r)^n / ((1+r)^n − 1)`, `r = annual% / 1200`, computed entirely in `decimal` with
exponentiation by squaring (no `double`). The final installment absorbs rounding so every schedule closes at
exactly 0.00 (PKR 1,500,000 · 14.5% · 36 months → EMI 51,631.47, last installment 51,631.30).

## Life-cycle (state machine)

```
Pending ──assign 2 officers──► UnderReview ──both Approve──► Approved ──fully repaid──► Closed
                                   │  ▲
                 any Revision ─────┘  └──── customer resubmits (decisions reset)
                 any Reject  ─────────────► Rejected
```

## Security controls

| Concern | Control |
|---|---|
| Passwords | bcrypt work factor 12, strong-password policy, constant-time response for unknown emails |
| Brute force | 5 failures → 15-minute lockout; 20 login/register requests per minute per IP |
| Sessions | 15-minute JWT (HMAC-SHA256, zero clock skew); 7-day refresh token stored only as SHA-256 hash, delivered in an `HttpOnly; SameSite=Strict` cookie, rotated on every use; replay of a rotated token revokes every session |
| Immediate revocation | Each request re-checks that the user is active and the role is unchanged |
| Authorization | Fallback policy requires authentication; role policies per endpoint; ownership checks in use cases return 404 (no existence leaks) |
| 4-eyes integrity | Peer decision and its timeline entry hidden from an officer until they decide; unique DB indices on (application, officer) and (application, slot) |
| Documents | Magic-byte type detection, 5 MB limit, AES-256-GCM with per-file nonce and tag, SHA-256 integrity check, GUID file names, in-memory decryption, `Cache-Control: no-store` |
| Data integrity | Check constraints, unique indices, rowversion optimistic concurrency, append-only payment ledger |
| Transport & headers | HSTS + HTTPS redirect (production), CSP, X-Frame-Options, nosniff, Referrer-Policy |
| Errors | RFC 7807 problem details with `traceId`; stack traces never returned |

## Requirements traceability

| Requirement | Implementation |
|---|---|
| FR-1.1 / UC-01 | `AuthService.RegisterCustomerAsync`, 3-step React registration |
| FR-1.2 / UC-02, NFR-2.1, NFR-2.2 | `AuthService.LoginAsync/RefreshAsync/LogoutAsync`, `JwtTokenService`, `BcryptPasswordHasher` |
| FR-1.3 / UC-03 | `UserService` (staff, activation, roles; last-admin guard) |
| FR-2.x / UC-04, UC-05 | `LoanProductService` (soft delete when referenced), KIBOR pricing |
| FR-3.x / UC-06, UC-07 | `LoanApplicationService.SubmitAsync`, `DocumentService`, `AesGcmDocumentStorage` |
| FR-4.1 / UC-08 | Admin dashboard alert + Pending queue |
| FR-4.2 / UC-09 | `LoanApplication.AssignOfficers` + unique indices |
| FR-4.3, FR-4.4 / UC-10, UC-11 | `LoanApplication.RecordDecision` + `DualVerificationEvaluator` |
| FR-5.1 / UC-12 | Customer dashboard, status stepper, timeline |
| FR-5.2, FR-5.3 / UC-13 | `LoanApplication.RecordPayment` (receipt required, balance, closure) |
| FR-5.4 / UC-14 | `PaymentService.GetLedgerAsync` role-scoped filters |
