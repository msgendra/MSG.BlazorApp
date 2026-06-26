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
