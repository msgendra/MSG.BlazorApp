# Data Privacy & Security Rules

## Secrets — Never in Source Control
Never commit passwords, connection strings, API keys, or tokens to the repository.

Use **User Secrets** in development:
```powershell
dotnet user-secrets init --project src/MSG.BlazorApp.Web
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=...;Password=..." --project src/MSG.BlazorApp.Web
dotnet user-secrets set "Seed:AdminPassword" "YourPassword" --project src/MSG.BlazorApp.Web
```
User secrets are stored outside the project directory (`%APPDATA%\Microsoft\UserSecrets\`) and never committed.

In production use environment variables or a secrets manager (Azure Key Vault, AWS Secrets Manager). Never use `appsettings.Production.json` for real credentials.

`appsettings.json` must only contain **placeholder** values:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=MsgBlazorDb;Username=postgres;Password=yourpassword"
  }
}
```

## PersonalData Attribute
Mark all personally identifiable information (PII) fields on `ApplicationUser` with `[PersonalData]`:
```csharp
[PersonalData] public string? FirstName { get; set; }
[PersonalData] public string? LastName { get; set; }
[PersonalData] public DateOnly? BirthDate { get; set; }
[PersonalData] public string? Address { get; set; }
[PersonalData] public string? ZipCode { get; set; }
[PersonalData] public string? Country { get; set; }
```
This enables ASP.NET Core Identity's personal data download/deletion APIs and makes PII fields auditable.

## Password Policy
Configured in `InfrastructureServiceExtensions`:
```csharp
options.Password.RequireDigit = true;
options.Password.RequireLowercase = true;
options.Password.RequireUppercase = true;
options.Password.RequiredLength = 8;
options.Password.RequireNonAlphanumeric = false;
options.Lockout.MaxFailedAccessAttempts = 5;
options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
options.User.RequireUniqueEmail = true;
```
Do not relax these requirements without explicit approval.

## Authentication Cookie
```csharp
services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/login";
    options.LogoutPath = "/logout";
    options.AccessDeniedPath = "/access-denied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});
```
- Session lifetime: 8 hours with sliding expiration.
- Do not extend beyond 24 hours without a security review.

## Security-Sensitive Service Responses
Never reveal whether a user account exists in error messages on public-facing endpoints:
```csharp
// Correct — ambiguous response
return ServiceResult.Ok("If an account exists, a reset link has been sent.");

// Wrong — leaks account existence
return ServiceResult.Fail("No account found for this email.");
```
Apply this pattern to: ForgotPassword, any "does this email exist" check.

## Input Validation
Validate all input at the boundary (service layer) using FluentValidation. Never trust data from the UI.
- Validators live in `Application/Validators/`.
- Every request DTO has a corresponding `AbstractValidator<T>`.
- Validators are registered via `services.AddValidatorsFromAssemblyContaining<ApplicationAssemblyMarker>()`.

## Authorization
- Admin pages: `@attribute [Authorize]` or `@attribute [Authorize(Roles = "Admin,Manager")]`.
- `Routes.razor` uses `AuthorizeRouteView` — unauthenticated users are redirected to `/login` by `RedirectToLogin`.
- Never rely on UI hiding alone; the `[Authorize]` attribute enforces server-side checks.

## Audit Trail
`AppDbContext.SaveChangesAsync` auto-populates audit fields on every write:
```
CreatedAt / CreatedBy  — set on EntityState.Added
UpdatedAt / UpdatedBy  — set on EntityState.Added and EntityState.Modified
```
`CreatedBy` / `UpdatedBy` are the authenticated user's ID from `ICurrentUserService`. Never set audit fields manually in service code.

## HTTPS
- Always enforce HTTPS in production: `app.UseHttpsRedirection()` and `app.UseHsts()` are active outside Development.
- Do not disable `UseHttpsRedirection` for convenience in staging environments.

## Data Protection (ASP.NET Core)
For encrypting sensitive data at rest (tokens, cookies), use the built-in Data Protection API:
```csharp
services.AddDataProtection();

// In a service:
var protector = provider.CreateProtector("MyApp.MyFeature");
var encrypted = protector.Protect(plainText);
var decrypted = protector.Unprotect(encrypted);
```
Identity and cookie middleware already use Data Protection internally — do not bypass it with custom encryption.

## .gitignore — Sensitive Files
Ensure these are always ignored:
```
appsettings.*.local.json
*.pfx
*.p12
secrets.json
.env
Logs/
```
