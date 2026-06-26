# .NET Architecture Rules

## Project
- Solution file: `MSG.BlazorApp.slnx`
- Default admin: `admin@msgapp.com` / `Admin@123456` (override via `Seed` section in appsettings.json)
- Roles: `Admin`, `Manager`, `User` — seeded on startup by `SeedDataService`

## Solution Structure
Clean Architecture — strict dependency flow:
```
Domain <- Contracts <- Application <- Infrastructure <- Web
Tests   -> Domain, Contracts, Application, Infrastructure
```
Never reference a outer layer from an inner one. Domain has zero infrastructure dependencies.

## Project Roles
| Project | Responsibility |
|---|---|
| `Domain` | Entities, interfaces (IAuditableEntity). No EF Core, no HTTP. |
| `Contracts` | DTOs, `ServiceResult<T>`, `PagedResult<T>`. No domain entities exposed. |
| `Application` | Service interfaces (`IAuthService`, `IUserService`, etc.), FluentValidation validators. No implementations. |
| `Infrastructure` | EF Core `AppDbContext`, Identity, service implementations, `SeedDataService`. |
| `Web` | Blazor pages, layouts, `Program.cs`. Composes everything. |
| `Tests` | Unit tests only. No integration tests against a live database. |

## Dependency Injection Pattern
Each layer registers itself via a single extension method:
```csharp
// Application
services.AddApplicationServices();

// Infrastructure
services.AddInfrastructureServices(configuration);
```
`Program.cs` calls both — nothing else. Never register cross-layer services inside a library.

## Service Lifetime
- **Scoped** for all application services (`IAuthService`, `IUserService`, `IRoleService`, `ICurrentUserService`, `IEmailSender`).
- **Scoped** for `AppDbContext` (EF Core default).
- **Singleton** only for stateless utilities (e.g., `ILookupNormalizer`).

## ServiceResult Pattern
All service methods return `ServiceResult` or `ServiceResult<T>`. Never throw exceptions to the UI layer.
```csharp
// Success
return ServiceResult<T>.Ok(data);
return ServiceResult.Ok("Message");

// Failure
return ServiceResult.Fail("Error message.", errors);
return ServiceResult<T>.Fail("Not found.");
```
Callers check `result.Success` before using `result.Data`.

## ASP.NET Core Identity Setup
```csharp
services.AddIdentity<ApplicationUser, ApplicationRole>(options => { ... })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();
```
- Always `AddIdentity` — **never** `AddDefaultIdentity` (does not support `ApplicationRole`).
- `AddCascadingAuthenticationState()` in `Program.cs` — **not** a `<CascadingAuthenticationState>` wrapper in a component.
- `app.UseAuthentication()` and `app.UseAuthorization()` **are required** in `Program.cs` — without them the Identity cookie is never read and users are always anonymous, causing circuit exceptions. Place them after `UseStaticFiles()` and before `UseAntiforgery()`.

## Domain: Accessing ASP.NET Core Types
The `Domain` project uses a `FrameworkReference` (not a NuGet package) to access `IdentityUser`/`IdentityRole`:
```xml
<ItemGroup>
  <FrameworkReference Include="Microsoft.AspNetCore.App" />
</ItemGroup>
```
Do **not** add `Microsoft.AspNetCore.Identity.EntityFrameworkCore` to `Domain` — that couples domain to EF Core.

## Entity Base Patterns
- Regular entities extend `AuditableEntity` (abstract class implementing `IAuditableEntity`).
- `ApplicationUser` extends `IdentityUser` and implements `IAuditableEntity` directly (cannot extend two base classes).
- Audit fields (`CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`) are populated automatically in `AppDbContext.SaveChangesAsync`.

## EF Core Conventions
- Table names strip the `AspNet` prefix: `Users`, `Roles`, `UserRoles`, `UserClaims`, `UserLogins`, `UserTokens`, `RoleClaims`.
- Configure via `ToTable()` in `OnModelCreating`, not data annotations.
- Migrations command: `dotnet ef migrations add <Name> --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web`

## Configuration Access
Inject `IConfiguration` into services only at the Infrastructure or Web layer. Domain and Application must not reference `IConfiguration`.
```csharp
public class MyService(IConfiguration config)
{
    var value = config["Section:Key"];
}
```

## Logging
Serilog two-stage bootstrap — always:
```csharp
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateBootstrapLogger();
// ...
builder.Host.UseSerilog((context, services, config) =>
    config.ReadFrom.Configuration(context.Configuration)
          .ReadFrom.Services(services)
          .Enrich.FromLogContext());
```
Never configure Serilog only from code — always defer to `appsettings.json` via `ReadFrom.Configuration`.
