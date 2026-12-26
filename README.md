# Feed Forward

Feed Forward turns restaurant surplus into donated meals. A donor pays a discounted price for surplus meals, a delivery provider hands them to people in need near the restaurant, and a photo of the handover (hands only) proves the donation arrived.

This repository holds the **backend API** (ASP.NET Core, .NET 8, SQL Server). Project documents and UI design boards are kept outside the repository. The web app is React; the AI service (Python / FastAPI) is called only by the API.

## Roles
- **Donor**: picks meals within a budget (AI recommendations), pays, tracks the order, sees the handover photo.
- **Restaurant**: lists discounted surplus meals, receives orders, records daily stats for the surplus forecast.
- **Delivery provider**: accepts orders, picks them up, delivers them and takes the handover photo.
- **Admin**: approves accounts, sets fees, reviews photos and reports, records payouts.

## AI parts (called only by the API, with rule-based fallbacks)
1. Hybrid recommendation of offers for the donor's budget
2. Surplus forecast per restaurant
3. Delivery risk before an order is offered to a provider
4. Handover photo check (face / hand / package)
5. Multi-restaurant donation optimization (CP-SAT)
6. Donor chatbot (Egyptian Arabic and Franco)

## Tech stack
- ASP.NET Core Web API, .NET 8, C#
- Entity Framework Core 8 (Code First, Fluent API), SQL Server / LocalDB
- Swagger (Swashbuckle)
- FluentValidation, JWT bearer auth (refresh token in an httpOnly cookie), xUnit
- Planned: Paymob (test mode), Cloudinary, MailKit, Firebase Cloud Messaging

## Solution layout (N-tier)
```
backend/
├─ FeedForward.sln
├─ FeedForward.DAL   Entities/ (32) · Enums/ · Configurations/ (IEntityTypeConfiguration per entity) · AppDbContext
│                    Repositories/ (generic + specific, no Unit of Work) · External/
├─ FeedForward.BLL   DTOs/ · Interfaces/ · Services/ · Validators/ · Helpers/ · Mapping/ · Errors/
├─ FeedForward.API   Controllers/ · Auth/ · Middleware/ · Filters/ · Program.cs · appsettings.json
└─ FeedForward.Tests xUnit, SQL Server test database FeedForward_Test
```
References: API → BLL → DAL. Controllers never touch the DbContext directly.

## Getting started
Requirements: .NET 8 SDK (or newer SDK with the .NET 8 runtime), SQL Server LocalDB, and the EF Core tool:

```powershell
dotnet tool install --global dotnet-ef --version 8.0.11
```

Build:

```powershell
cd backend
dotnet build FeedForward.sln
```

Set the secrets once per machine (User Secrets of `FeedForward.API`, never in git):

```powershell
cd FeedForward.API
dotnet user-secrets set "Jwt:Key" "<random, at least 32 characters>"
dotnet user-secrets set "AdminRegistration:Code" "<secret code an admin types to register>"
dotnet user-secrets set "SeedAdmin:Email" "admin@feedforward.local"
dotnet user-secrets set "SeedAdmin:Phone" "01000000000"
dotnet user-secrets set "SeedAdmin:Password" "<at least 8 characters with a letter and a digit>"
dotnet user-secrets set "Smtp:Username" "<your Gmail address>"
dotnet user-secrets set "Smtp:Password" "<Gmail App Password, 16 letters>"
dotnet user-secrets set "Paymob:SecretKey" "<Paymob test secret key, egy_sk_test_...>"
dotnet user-secrets set "Paymob:PublicKey" "<Paymob test public key, egy_pk_test_...>"
dotnet user-secrets set "Paymob:HmacSecret" "<Paymob HMAC secret>"
dotnet user-secrets set "Paymob:CardIntegrationId" "<online card integration id (test)>"
dotnet user-secrets set "Paymob:NotificationUrl" "https://<your tunnel>/api/v1/payments/paymob/webhook"   # start-tunnel.ps1 sets this for you
dotnet user-secrets set "Paymob:RedirectionUrl" "http://localhost:5173/payment/result"
dotnet user-secrets set "Cloudinary:CloudName" "<cloud name>"
dotnet user-secrets set "Cloudinary:ApiKey" "<api key>"
dotnet user-secrets set "Cloudinary:ApiSecret" "<api secret>"
dotnet user-secrets set "AI_BASE_URL" "http://127.0.0.1:8000"
dotnet user-secrets set "AI_API_KEY" "<at least 16 characters, the same value as FEEDFORWARD_API_KEY of the AI service>"
dotnet user-secrets set "Fcm:CredentialsPath" "D:\FeedForwardSecrets\fcm.json"
# Paymob Payouts (automatic payouts to wallets, BR-21): only after Paymob enables Payouts and emails the staging credentials
dotnet user-secrets set "PaymobPayouts:BaseUrl" "<staging base URL from Paymob>"
dotnet user-secrets set "PaymobPayouts:ClientId" "<client_id>"
dotnet user-secrets set "PaymobPayouts:ClientSecret" "<client_secret>"
dotnet user-secrets set "PaymobPayouts:Username" "<username>"
dotnet user-secrets set "PaymobPayouts:Password" "<password>"
cd ..
```

Create or update the database (`FeedForwardDb` on `(localdb)\MSSQLLocalDB`, connection string `DefaultConnection` in `FeedForward.API/appsettings.json`):

```powershell
dotnet ef database update --project FeedForward.DAL --startup-project FeedForward.API
```

Run the API and open Swagger at `http://localhost:5031/swagger`. On start the seed adds the first admin, the fee and recommendation settings, the areas and the rule-based model versions (only what is missing). Verification and reset codes are sent by email through Gmail SMTP (set `Smtp:Username` and `Smtp:Password` in User Secrets); in Development, until they are set, the email is written to the console log. Payments use Paymob in **test mode** (test cards, no real money) and images use the Cloudinary free plan; until their keys are set the API still starts and those endpoints answer `503 SERVICE_UNAVAILABLE`. Paymob calls the webhook on your machine through a free tunnel (VS Dev Tunnels or ngrok) pointed at the API's http port. A background worker runs the order timers (BR-07) every minute. The AI photo check may refuse a handover photo (the courier takes another), but it does not accept one by itself while `Proofs:AutoAccept` is `false` (the default): an administrator approves each photo before the courier is paid. Turn it on only after `ai_service/tools/box_test.py` says `ready` on 100 real box photos. Notifications are also sent by email (key events) and by push through Firebase Cloud Messaging (free) when `Fcm:CredentialsPath` points at the service-account JSON (keep it outside the repo; `fcm.json` is git-ignored). Restaurants and providers are paid automatically through Paymob Payouts to their wallet (BR-21: the restaurant at pickup, the provider after the photo is accepted and, for donor orders, the 24 h report window); until the `PaymobPayouts` secrets are set, payouts wait as Pending and nothing is sent.

```powershell
dotnet run --project FeedForward.API --launch-profile http
```

To test payments, open the tunnel in a second terminal from `backend` and keep it running. The script creates your own free Dev Tunnel the first time (GitHub sign-in) and saves `Paymob:NotificationUrl` for you; restart the API after the first run:

```powershell
winget install Microsoft.devtunnel   # once
powershell -ExecutionPolicy Bypass -File .\start-tunnel.ps1
```

The other Paymob keys are still needed in User Secrets: ask the owner for them, they are never in git.

Run the tests (they create their own database `FeedForward_Test`):

```powershell
dotnet test FeedForward.Tests
```

## Documents
- [`AGENTS.md`](AGENTS.md): coding rules for every contributor

## Contributing
1. Pull the latest `main` and create a branch: `git checkout -b feature/<short-name>`.
2. Follow the rules in `AGENTS.md` (naming, layers, error format, no new packages without approval).
3. Make sure `dotnet build` passes, then push the branch and open a pull request.

## Team
Graduation project team. Backend: Joo314.
