# AGENTS.md — Feed Forward Backend

Rules every coding session must follow. Source of truth: docs/SRS.md v1.3 (FR/BR/NFR, FR numbers = graduation report) · docs/CLASSES_SPECS.md v0.4 (32 entities, validation) · the report's ERD and Data Dictionary (Appendix A) · docs/WORK_ORDER.md (order of work) · docs/STATE.md (where we are). AI contract: `api_contract` folder from the AI owner (follow it exactly). All six AI parts are in scope, the donor chatbot included (the AI returns only intent / slots / action; the API runs the action). AI calls use the `X-API-Key` header.

## Stack
- ASP.NET Core Web API (.NET 8, C#) · EF Core Code First · SQL Server on the local machine (SQL Server / LocalDB + SSMS).
- Packages allowed: EF Core (SqlServer, Tools), FluentValidation, JwtBearer, CloudinaryDotNet, MailKit, FirebaseAdmin, xUnit, Swashbuckle.AspNetCore (approved 2026-11-23). **No other package without the owner's approval.** No AutoMapper, no MediatR, no ASP.NET Identity, no SQLite.

## Cost rule
- Every external service runs on a **free** plan only: Paymob **test mode** (test cards, no real money), Cloudinary free plan, OTP by **email** through Gmail SMTP (free, App Password; owner decision 2026-12-10, no SMS) · Brevo free plan later for notifications, Firebase Cloud Messaging, ngrok free or VS Dev Tunnels. Never add a paid service or a paid plan without the owner's approval.

## Solution layout: N-tier (DAL → BLL → PL), no Clean Architecture
```
FeedForward.sln
├─ FeedForward.DAL     Entities/ Enums/ Configurations/ (Fluent API) AppDbContext Migrations/
│                      Repositories/ (IGenericRepository<T>, specific, PageData) External/ (Paymob, Cloudinary, Email (SMTP), Fcm, Ai)
├─ FeedForward.BLL     DTOs/ (requests, responses, Common: ServiceResult / PagedResult, Settings) Interfaces/ Services/ Validators/ (FluentValidation) Helpers/ Mapping/ (manual, static) Errors/ (ErrorCodes)
├─ FeedForward.API     Controllers/ Middleware/ (exception → ProblemDetails) Workers/ (OrderTimerWorker) Program.cs
└─ FeedForward.Tests   one test class per service; SQL Server test DB "FeedForward_Test"
```
References: API → BLL → DAL. Controllers never touch DbContext or repositories.

## Data rules
- Entities match CLASSES_SPECS.md exactly (names, types, lengths). Change the spec first, then the code.
- Configuration only in `IEntityTypeConfiguration<T>` classes named `<Entity>Configuration` (no data annotations on entities).
- Tables plural PascalCase without underscores (`FeeSettings`, `RestaurantLedgerEntries`, `RecommendationEvents`). One role per account: donors and administrators are `Users` rows with that `Role` (no Donor / Admin entities).
- Enums stored as PascalCase strings. Money `decimal(10,2)`, percent `decimal(5,2)` (`GatewayPercent` `decimal(6,4)`). Always `decimal` in C#, never `double`.
- Times: `DateTimeOffset` / `datetimeoffset`, set with `DateTimeOffset.UtcNow`; JSON ISO 8601 with offset.
- Rounding: `MidpointRounding.AwayFromZero`; pricing only through `PricingCalculator` (SRS BR-02), which must pass all 200 cases of `price_test_vectors.json`.
- Constraint names: `PK_<Table>`, `FK_<Table>_<RefTable>_<Column>`, `IX_<Table>_<Cols>`, `UX_<Table>_<Cols>` (unique), `CK_<Table>_<Rule>`.
- **No Unit of Work** (owner decision 2026-12-09, same as the Taska project). Repositories share the scoped `AppDbContext`; `Add` / `Update` / `Delete` only stage, and one `SaveChangesAsync()` on a repository writes everything staged in the request as one transaction. A multi-step change (payment + order status, reserve stock) is staged and saved once. If an explicit transaction is ever needed, explain why to the owner first.
- Services return `ServiceResult` / `ServiceResult<T>` (Succeeded, or ErrorType + `code`); controllers turn a failure into ProblemDetails. Unexpected exceptions go to the global middleware.
- `RowVersion` on Meal and Order; catch `DbUpdateConcurrencyException` → 409.
- Money and AI history are insert-only: FeeSettings, RecommendationSettings, RestaurantLedgerEntries, HandoverProofs (every photo attempt), RecommendationEvents, Forecasts, DeliveryRiskAssessments, ProofChecks are never updated in place except their review / status fields named in CLASSES_SPECS. Ledger balances are always computed from the entries.
- Queries that list data are paged (`page`, `pageSize` ≤ 50) and use `AsNoTracking()`.

## API rules
- Routes `/api/v1/<resource>`. Collections **plural** (`/orders/{id}`), single-instance resources **singular** (`/admin/settings`, `/health`, `/restaurants/me`), multi-word segments kebab-case.
- JSON camelCase. Status codes: 200/201/204, 400 validation, 401, 403, 404 (also "not yours"), 409 state/concurrency/`TOTAL_CHANGED`, 429 rate limit.
- Errors only as ProblemDetails with `code` + `traceId` from the global middleware, following the **joo-api-error-standard** skill. Exception details only in Development; production users get a short Arabic message picked by `code` in the UI. Never return stack traces or messages from external services (Paymob, Cloudinary, SMTP, FCM, AI).
- Success = the object itself (no `data` wrapper). Paged lists return `{ items, page, pageSize, totalCount }`.
- Authentication is JWT bearer (not cookie sessions): access token (15 min) in the response body, sent as `Authorization: Bearer`; the refresh token (7 days, rotated) only in an `httpOnly; Secure; SameSite=Strict` cookie (path `/api/v1/auth`).
- Free-text fields accept Arabic / English only (validator rule, code `LANGUAGE_NOT_ALLOWED`); enums returned in English, the frontend translates.
- `[Authorize(Roles = ...)]` on every controller/action except register, login, verify, forgot/reset, Paymob webhook.
- Take the current user id from the JWT claim, never from the body or the route. Check ownership in the service (no IDOR).
- Request DTOs only; never bind or return entities. Validate every request DTO with a FluentValidation validator (error keys via `.WithErrorCode`).
- Order status changes only through `OrderService` and only along the SRS §4 table (T0–T22). Donation status follows its child orders (BR-15); a photo attempt changes status only through `ProofReviewService` (BR-14).

## AI service rules
- Only the API calls the AI; the frontend never does. One client per AI part, timeout 3 s (photo check 5 s), target p95 < 500 ms:
  `IAiRecommendationClient` (`/recommendations`) · `IAiForecastClient` (`/forecast/surplus`) · `IAiDeliveryRiskClient` (`/delivery-risk`) · `IAiProofClient` (`/proof/verify`) · `IAiOptimizationClient` (`/donations/optimize`).
- Send and read JSON exactly as `api_contract` (no extra fields: the AI answers 422). Map UPPER_SNAKE / lower-case values (`FACE`, `accept`, `OPTIMAL`) to PascalCase enums inside the client. Validate every AI answer before using it.
- AI timeout or error → log it and use the fallback in SRS BR-19 (recommendation sorted by total price · forecast = same-weekday baseline · risk = deadline and workload rules · photo saved hidden as NeedsReview · optimization → single-restaurant recommendations); never fail the user's request.
- Store every AI output with its `ModelVersionId` (RecommendationRequests / Events, Forecasts, DeliveryRiskAssessments, ProofChecks). Forecasts are advice only and are never added to stock.
- Never send the AI a name, phone, email, address or payment data.

## Security
- Passwords: `PasswordHasher<User>`. Refresh tokens, OTPs and photo capture tokens stored hashed.
- Secrets (JWT key, admin registration code, Paymob keys/HMAC, Cloudinary, SMTP, FCM, `AI_BASE_URL`, `AI_API_KEY`) in User Secrets / environment, never in appsettings.json, git or the frontend.
- Paymob webhook: verify HMAC first; process each TransactionRef once; every payment and refund carries an `IdempotencyKey`.

## Naming
- PascalCase classes/properties/methods, camelCase locals and parameters, `_camelCase` private fields (`_unitOfWork`), `I` prefix for interfaces, `Async` suffix for async methods.
- `<Entity>Service`, `<Action><Entity>Request`, `<Entity>Response`, `<Action><Entity>RequestValidator`, `<Entity>Configuration`.
- One class per file; file name = class name.

## Tests
- Test the BRs of the cycle in the service layer against `FeedForward_Test` (recreated per test class).
- External services (including the AI) are replaced in tests by small hand-written test doubles of their interfaces (only in the test project).
- A cycle is done only when its BR tests pass.

## Working with ElwakeelBuild
- One cycle at a time: `plan FR-xx <Cycle>` → `build` → `review` → `done`.
- Refer to FR-xx / BR-xx / NFR-xx by ID (FR numbers = report numbers, `FR-xx.y` for parts); do not paste docs back.
