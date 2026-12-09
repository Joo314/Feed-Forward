# Feed Forward

Feed Forward turns restaurant surplus into donated meals. A donor pays a discounted price for surplus meals, a delivery provider hands them to people in need near the restaurant, and a photo of the handover (hands only) proves the donation arrived.

This repository holds the **backend API** (ASP.NET Core, .NET 8, SQL Server), the project documents, and the UI design boards. The web app is React; the AI service (Python / FastAPI) is called only by the API.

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
- Planned: FluentValidation, JWT bearer auth, Paymob (test mode), Cloudinary, MailKit, Firebase Cloud Messaging, xUnit

## Solution layout (N-tier)
```
backend/
├─ FeedForward.sln
├─ FeedForward.DAL   Entities/ (32) · Enums/ · Configurations/ (IEntityTypeConfiguration per entity) · AppDbContext
│                    Repositories/ · UnitOfWork/ · External/
├─ FeedForward.BLL   DTOs/ · Validators/ · Services/ · Mapping/ · Errors/
└─ FeedForward.API   Controllers/ · Program.cs · appsettings.json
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

Create the database (connection string `DefaultConnection` in `FeedForward.API/appsettings.json`, database `FeedForwardDb` on `(localdb)\MSSQLLocalDB`):

```powershell
dotnet ef migrations add InitialCreate --project FeedForward.DAL --startup-project FeedForward.API
dotnet ef database update --project FeedForward.DAL --startup-project FeedForward.API
```

Run the API and open Swagger at `/swagger`:

```powershell
dotnet run --project FeedForward.API
```

Secrets (JWT key, admin registration code, Paymob, Cloudinary, SMTP, FCM, AI key) go in User Secrets or environment variables, never in `appsettings.json` or git.

## Documents
- [`docs/SRS.md`](docs/SRS.md): requirements (FR / BR / NFR)
- [`docs/CLASSES_SPECS.md`](docs/CLASSES_SPECS.md): the 32 entities, types and validation
- [`docs/WORK_ORDER.md`](docs/WORK_ORDER.md): order of work, cycle by cycle
- [`docs/STATE.md`](docs/STATE.md): where the project is now
- [`AGENTS.md`](AGENTS.md): coding rules for every contributor
- [`ui/`](ui): logo, design boards and screens

## Contributing
1. Pull the latest `main` and create a branch: `git checkout -b feature/<short-name>`.
2. Follow the rules in `AGENTS.md` (naming, layers, error format, no new packages without approval).
3. Make sure `dotnet build` passes, then push the branch and open a pull request.

## Team
Graduation project team. Backend: Joo314.
