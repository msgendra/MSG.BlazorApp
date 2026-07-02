# API Project Design

## Purpose

Add a new `MSG.BlazorApp.Api` project to the solution: a REST API with JWT Bearer authentication, exposed as a sibling host to the existing Blazor Server `Web` project. This pass covers scaffolding and authentication only — enough to prove the pattern end-to-end. Real business-resource endpoints (Users, Items, etc.) are follow-up work.

## Architecture

Clean Architecture dependency flow is preserved. `Api` becomes a second, independent composition root alongside `Web` — both depend on `Infrastructure`, neither depends on the other:

```
Domain <- Contracts <- Application <- Infrastructure <- Web
                                                       <- Api
Tests -> Domain, Contracts, Application, Infrastructure, Web, Api
```

`Api` is a separate ASP.NET Core host: own `Program.cs`, own `launchSettings.json` (distinct port from `Web`), own `appsettings.json`. It shares the same `AppDbContext`, Identity tables (`Users`, `Roles`, etc.), and all existing `Application` service interfaces — no duplication of business logic.

**Validated via Context7 (`/dotnet/aspnetcore.docs`):**
- .NET 9/10 projects use the built-in OpenAPI document generator (`Microsoft.AspNetCore.OpenApi` package, `AddOpenApi()` / `MapOpenApi()`) rather than Swashbuckle, which is no longer included by default. **Scalar** (`Scalar.AspNetCore` package) is the current recommended interactive documentation UI on top of the generated document.
- The standard pattern for locally-issued JWTs is `AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options => options.TokenValidationParameters = ...)`.

## Components

### Project setup
- `src/MSG.BlazorApp.Api/MSG.BlazorApp.Api.csproj` — `Microsoft.NET.Sdk.Web`, `TargetFramework net10.0`, `ProjectReference` → `MSG.BlazorApp.Infrastructure` only (matches `Web`'s pattern).
- Added to `MSG.BlazorApp.slnx` under `/src/`.
- `ProjectReference` added from `tests/MSG.BlazorApp.Tests` to the new `Api` project (Tests already references `Web` the same way).

### Program.cs
Calls, in order:
1. `builder.Services.AddApplicationServices()`
2. `builder.Services.AddInfrastructureServices(builder.Configuration)` — this internally calls `AddIdentity<ApplicationUser, ApplicationRole>()`, which sets the **cookie** scheme (`IdentityConstants.ApplicationScheme`) as the default authentication/challenge scheme.
3. `builder.Services.AddApiServices(builder.Configuration)` — registers JWT Bearer auth and **must** explicitly set `DefaultAuthenticationScheme` / `DefaultChallengeScheme` to `JwtBearerDefaults.AuthenticationScheme` to override the cookie default from step 2. This is the one real gotcha in this design and must be verified working (a request without a valid JWT must get `401`, not get redirected to a login page or silently treated as anonymous).

Middleware pipeline: `UseHttpsRedirection()` → `UseAuthentication()` → `UseAuthorization()` → `MapControllers()` → `MapOpenApi()` + Scalar UI (dev-only, mirroring `Web`'s existing dev-only branches).

### Extensions/ApiServiceExtensions.cs
- `AddAuthentication(...).AddJwtBearer(...)` with `TokenValidationParameters` (issuer, audience, signing key, lifetime) sourced from `JwtSettings`.
- `AddAuthorization()`
- `AddControllers()`
- `AddOpenApi()`

### Settings/JwtSettings.cs
Bound from a new `Jwt` config section: `Issuer`, `Audience`, `SigningKey`, `AccessTokenExpiryMinutes` (default 60). `SigningKey` stored in User Secrets locally, real secret store in production — same handling as other secrets per `data-privacy.md`.

### Services/IJwtTokenService.cs + JwtTokenService.cs
Takes an `ApplicationUser` and its roles, returns a signed JWT (`sub`, `email`, `role` claims) plus expiry. Lives inside `Api`, not `Application`/`Infrastructure` — JWT shaping is an API-transport concern, not business logic, mirroring how `Web` keeps UI-only services (e.g. `NotificationService`) local to itself.

### Controllers/AuthController.cs
`POST /api/auth/login` — accepts the existing `LoginRequest` (Contracts DTO, no new DTO needed). Calls the existing `IAuthService.ValidateCredentialsAsync(request)` (`Infrastructure/Services/AuthService.cs`), which already validates email/password and lockout state via `UserManager` **without** establishing a cookie session — exactly the primitive a stateless JWT login needs. Zero changes to `Application`/`Infrastructure`.

### Controllers/MeController.cs
`GET /api/me`, `[Authorize]` — returns claims from `HttpContext.User` (id, email, roles). Proves the full JWT round-trip without touching a real business resource.

## Data Flow & Error Handling

**Login:**
1. Client `POST /api/auth/login` with `{ Email, Password }`.
2. `AuthController` calls `IAuthService.ValidateCredentialsAsync` → `ServiceResult<string>`.
3. Failure (bad credentials, locked out) → controller returns `401` with the `ServiceResult` error message. No exceptions cross into the controller, consistent with the existing "services never throw to the caller" rule.
4. Success → controller loads the `ApplicationUser` + roles via `UserManager`, calls `IJwtTokenService.GenerateToken(user, roles)`, returns `200` with `{ accessToken, expiresAt }`.

**Protected endpoint:**
1. Client calls `GET /api/me` with `Authorization: Bearer <token>`.
2. JWT Bearer middleware validates signature/issuer/audience/expiry.
3. `[Authorize]` rejects with `401` if missing/invalid; otherwise `MeController` returns the caller's claims.

**Explicitly out of scope for this pass:** refresh-token issuance/rotation/revocation. Access tokens are short-lived (config-driven expiry) instead. This is real added complexity (storage, revocation lists) that doesn't belong in a "scaffolding + auth only" pass — tracked as explicit future work, not built half-way.

## Testing

- `JwtTokenServiceTests` — generated token contains expected claims and respects configured expiry.
- `AuthControllerTests` — valid login returns a token; invalid credentials return `401`; locked-out account returns `401`. Follows the existing mocking/`TestDbContextFactory` conventions used elsewhere in the test suite.
- A thin integration-style test for `/api/me` (using `WebApplicationFactory<Program>` if practical for this host) verifying anonymous requests are rejected and a valid token is accepted. If `WebApplicationFactory` setup proves disproportionate for this pass, this is scaled down to a unit test on the authorization requirement instead — decided during implementation, not left ambiguous at merge time.

Per project convention (`feedback_test_after_feature.md`), after implementation: add/update tests, `dotnet build MSG.BlazorApp.slnx`, `dotnet test MSG.BlazorApp.slnx`, and report both results before considering the work done.

## Follow-up Work (Not in This Pass)
- Refresh token issuance/rotation/revocation.
- Real business-resource controllers (Users, Items, etc.) reusing existing `Application` services the same way `AuthController` does.
- CORS configuration once a real client (mobile/SPA) origin is known.
