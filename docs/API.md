# REST API (v1)

Base path `/api/v1`. JSON (camelCase, enums as strings). Errors are `application/problem+json` (RFC 7807) with
`traceId` and, for 400, an `errors` object keyed by field. In Development the OpenAPI document is at `/openapi/v1.json`.

| Method | Endpoint | Access | Purpose |
|---|---|---|---|
| POST | /auth/register | Public | Register a customer (UC-01) |
| POST | /auth/login | Public | Access token in body, refresh token in HttpOnly cookie |
| POST | /auth/refresh | Cookie | Rotate refresh token, new access token |
| POST | /auth/logout | Cookie | Revoke this device's session |
| GET | /auth/me | Signed in | Current profile |
| POST | /auth/change-password | Signed in | Change password (revokes all sessions) |
| GET | /kibor/current | Public | Latest KIBOR sheet with day-on-day change |
| GET | /kibor/history?days=&tenor= | Public | Rate history |
| POST | /kibor/sheets | Admin | Publish a daily sheet (all six tenors) |
| GET | /products | Public | Catalog with live KIBOR + spread rate |
| GET | /products/{id}/schedule?amount=&tenureMonths= | Public | Amortization schedule |
| POST / PUT / DELETE | /products, /products/{id} | Admin | Manage products (delete → deactivate if used) |
| POST | /eligibility/assess | Public | DBR eligibility quote incl. `tenureOptions` (compare periods), `yearlyBreakdown`, `suggestedTenureMonths` / `suggestedAmount` when not affordable |
| GET | /system/status | Public | Health of database + reference data (`ok` / `degraded` / `unavailable`, active products, KIBOR date & staleness, issues) |
| POST | /documents | Customer | Upload (multipart: file, documentType) — encrypted at rest |
| GET | /documents/{id}?inline= | Owner / assigned officer / admin | Decrypted download |
| POST | /applications | Customer | Submit application with uploaded document ids |
| GET | /applications/my | Customer | Own applications |
| GET | /applications/assigned | Loan officer | Assigned review queue |
| GET | /applications?status=&search=&page= | Admin | Paged list |
| GET | /applications/{id} | Owner / assigned officer / admin | Detail with reviews, documents, payments, timeline |
| GET | /applications/{id}/schedule | Same | Schedule at the locked rate |
| POST | /applications/{id}/assign | Admin | Assign two distinct officers |
| POST | /applications/{id}/decision | Assigned officer | Approve / RequiresRevision / Reject |
| POST | /applications/{id}/resubmit | Customer | Respond to a revision request |
| POST | /applications/{id}/payments | Customer | Record a repayment with receipt |
| GET | /payments?applicationId=&from=&to=&search= | Signed in | Role-scoped ledger |
| GET | /users, /users/officers | Admin | Users; officers with workload |
| POST | /users/staff | Admin | Create officer/admin |
| PATCH | /users/{id}/status, /users/{id}/role | Admin | Activate/deactivate, change role |
| GET | /dashboard/admin | Admin | Portfolio KPIs and activity |
| GET | /health | Public | Database health |

Status codes: 200/201/204 success · 400 validation · 401 unauthenticated · 403 forbidden · 404 not found ·
409 conflict (duplicate / concurrency) · 422 business rule · 423 account locked · 429 rate limited · 500 unexpected.
