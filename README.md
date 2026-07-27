# MSG.BlazorApp

.NET 10 MudBlazor Admin Application with Clean Architecture.

## Tech Stack
- .NET 10 / Blazor Web App (InteractiveServer per page)
- MudBlazor UI components
- ASP.NET Core Identity (ApplicationUser + ApplicationRole)
- Entity Framework Core + PostgreSQL (Npgsql)
- Serilog (rolling daily file sink)
- FluentValidation + Blazored.FluentValidation
- xUnit + Moq + FluentAssertions

## Prerequisites
- .NET 10 SDK
- PostgreSQL 16+
- dotnet-ef global tool (`dotnet tool install --global dotnet-ef`)

## Getting Started

1. Update the connection string in `src/MSG.BlazorApp.Web/appsettings.json`
2. Apply database migrations:
   ```powershell
   dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
   ```
3. Run the app:
   ```powershell
   dotnet run --project src/MSG.BlazorApp.Web
   ```
4. Login with `admin@msgapp.com` / `Admin@123456`

## Project Structure

```
src/
  MSG.BlazorApp.Domain/          # Entities, interfaces
  MSG.BlazorApp.Contracts/       # DTOs, ServiceResult
  MSG.BlazorApp.Application/     # Service interfaces, validators
  MSG.BlazorApp.Infrastructure/  # EF Core, Identity, service implementations
  MSG.BlazorApp.Web/             # Blazor pages, layouts, Program.cs
tests/
  MSG.BlazorApp.Tests/           # xUnit unit tests
```

## Logs
Written to `Logs/log-YYYYMMDD.txt` (rolling daily, 30-day retention).

## Before Deploying Beyond Local Dev

The values committed in `appsettings.json` are local-dev placeholders only. Before running this anywhere but your own machine:

- Change the seeded `Seed:AdminPassword` / `Seed:ManagerPassword` / `Seed:GenericUserPassword` values (or disable seeding) — these are public defaults documented in this repo.
- Set the real database connection string, SMTP/SendGrid credentials, and JWT signing key via [.NET User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) in development or environment variables / a secret manager (e.g. Key Vault) in production — never commit real values into `appsettings.json`.
- LinkedIn integration credentials (Client ID/Secret) are configured at runtime through the admin Connections page, not `appsettings.json` — no action needed there.

## License
MIT — see [LICENSE](LICENSE).
