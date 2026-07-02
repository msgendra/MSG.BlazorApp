# API Project Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add `MSG.BlazorApp.Api`, a new REST API project with JWT Bearer authentication, as a sibling composition root to `Web` — scaffolding + auth only, per `docs/superpowers/specs/2026-07-02-api-project-design.md`.

**Architecture:** New `Microsoft.NET.Sdk.Web` project referencing `Infrastructure` only (same pattern as `Web`). It reuses `IAuthService.ValidateCredentialsAsync` (already exists, no cookie side effects) for login, issues its own signed JWTs, and validates them via ASP.NET Core's JWT Bearer middleware. MVC Controllers, not minimal APIs.

**Tech Stack:** .NET 10, ASP.NET Core Web API (Controllers), `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.9, `Microsoft.AspNetCore.OpenApi` 10.0.9 + `Scalar.AspNetCore` 2.16.8 for docs, xunit 2.9.3 + Moq + FluentAssertions (existing test stack) + `Microsoft.AspNetCore.Mvc.Testing` 10.0.9 for the one HTTP-pipeline test.

## Global Constraints

- `TargetFramework net10.0`, `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>` on every new project — matches every other project in the solution.
- Clean Architecture dependency rule: `Api` project references `Infrastructure` only. It must never reference `Web`, and nothing in `Domain`/`Contracts`/`Application`/`Infrastructure` changes.
- Controllers never let exceptions escape for expected failure paths (bad credentials, missing user) — translate `ServiceResult` failures into HTTP status codes (`401 Unauthorized`), matching the existing "services never throw to the caller" rule.
- Secrets: `appsettings.json` contains **placeholder** values only (`data-privacy.md`). Real `ConnectionStrings:DefaultConnection` and `Jwt:SigningKey` values are set via `dotnet user-secrets` locally, never committed.
- Tests project rule (`dotnet-architecture.md`): **unit tests only, no integration tests against a live database.** The one HTTP-pipeline test in this plan (`MeEndpointTests`) uses an in-process `TestServer` that registers only `AddApiServices` — it never calls `AddApplicationServices`/`AddInfrastructureServices`, so it never touches Postgres or Hangfire.
- Verify every task with: `dotnet build MSG.BlazorApp.slnx` and `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~<TestClassName>"` for the task's new tests, then a full `dotnet test MSG.BlazorApp.slnx` at the end of the plan.
- Exact NuGet versions confirmed available on nuget.org at plan-writing time: `Microsoft.AspNetCore.OpenApi` 10.0.9, `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.9, `Scalar.AspNetCore` 2.16.8, `Microsoft.AspNetCore.Mvc.Testing` 10.0.9.

---

### Task 1: Scaffold the Api project and wire it into the solution

**Files:**
- Create: `src/MSG.BlazorApp.Api/MSG.BlazorApp.Api.csproj`
- Create: `src/MSG.BlazorApp.Api/Program.cs`
- Create: `src/MSG.BlazorApp.Api/appsettings.json`
- Create: `src/MSG.BlazorApp.Api/appsettings.Development.json`
- Create: `src/MSG.BlazorApp.Api/Properties/launchSettings.json`
- Create: `src/MSG.BlazorApp.Api/Extensions/ApiServiceExtensions.cs`
- Create: `src/MSG.BlazorApp.Api/Controllers/HealthController.cs`
- Modify: `MSG.BlazorApp.slnx`
- Modify: `tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj`
- Test: `tests/MSG.BlazorApp.Tests/Api/HealthControllerTests.cs`

**Interfaces:**
- Produces: `ApiServiceExtensions.AddApiServices(this IServiceCollection services, IConfiguration configuration)` — later tasks add to this method's body.
- Produces: `HealthController.Get()` returning `IActionResult`.

- [ ] **Step 1: Create the project file**

`src/MSG.BlazorApp.Api/MSG.BlazorApp.Api.csproj`:
```xml
<Project Sdk="Microsoft.NET.Sdk.Web">

  <ItemGroup>
    <ProjectReference Include="..\MSG.BlazorApp.Infrastructure\MSG.BlazorApp.Infrastructure.csproj" />
  </ItemGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.AspNetCore.OpenApi" Version="10.0.9" />
  </ItemGroup>

  <ItemGroup>
    <AssemblyAttribute Include="System.Runtime.CompilerServices.InternalsVisibleTo">
      <_Parameter1>MSG.BlazorApp.Tests</_Parameter1>
    </AssemblyAttribute>
  </ItemGroup>

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>

</Project>
```

- [ ] **Step 2: Add launch settings**

`src/MSG.BlazorApp.Api/Properties/launchSettings.json`:
```json
{
  "$schema": "https://json.schemastore.org/launchsettings.json",
  "profiles": {
    "https": {
      "commandName": "Project",
      "dotnetRunMessages": true,
      "launchBrowser": false,
      "applicationUrl": "https://localhost:7201;http://localhost:5201",
      "environmentVariables": {
        "ASPNETCORE_ENVIRONMENT": "Development"
      }
    },
    "http": {
      "commandName": "Project",
      "dotnetRunMessages": true,
      "launchBrowser": false,
      "applicationUrl": "http://localhost:5201",
      "environmentVariables": {
        "ASPNETCORE_ENVIRONMENT": "Development"
      }
    }
  }
}
```

- [ ] **Step 3: Add appsettings**

`src/MSG.BlazorApp.Api/appsettings.json`:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=MsgBlazorDb;Username=postgres;Password=yourpassword"
  },
  "Serilog": {
    "Using": [ "Serilog.Sinks.Console" ],
    "MinimumLevel": {
      "Default": "Error",
      "Override": {
        "Microsoft": "Warning",
        "Microsoft.Hosting.Lifetime": "Error",
        "Hangfire": "Error",
        "Hangfire.BackgroundJobServer": "Error",
        "Hangfire.Server.BackgroundProcessingServer": "Error"
      }
    },
    "WriteTo": [ { "Name": "Console" } ],
    "Enrich": [ "FromLogContext", "WithMachineName" ]
  },
  "Hangfire": {
    "WorkerCount": 2,
    "Queues": [ "critical", "default", "low" ]
  },
  "AllowedHosts": "*"
}
```

`src/MSG.BlazorApp.Api/appsettings.Development.json`:
```json
{
  "Serilog": {
    "MinimumLevel": {
      "Default": "Debug",
      "Override": {
        "Microsoft": "Warning",
        "Microsoft.EntityFrameworkCore.Database.Command": "Warning"
      }
    }
  }
}
```

- [ ] **Step 4: Create the (initially minimal) API service extension**

`src/MSG.BlazorApp.Api/Extensions/ApiServiceExtensions.cs`:
```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MSG.BlazorApp.Api.Extensions;

public static class ApiServiceExtensions
{
    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers();
        services.AddOpenApi();

        return services;
    }
}
```

- [ ] **Step 5: Create Program.cs**

`src/MSG.BlazorApp.Api/Program.cs`:
```csharp
using MSG.BlazorApp.Api.Extensions;
using MSG.BlazorApp.Application.Extensions;
using MSG.BlazorApp.Infrastructure.Extensions;
using Serilog;
using Serilog.Events;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) =>
        configuration.ReadFrom.Configuration(context.Configuration)
                     .ReadFrom.Services(services)
                     .Enrich.FromLogContext());

    builder.Services.AddApplicationServices();
    builder.Services.AddInfrastructureServices(builder.Configuration);
    builder.Services.AddApiServices(builder.Configuration);

    var app = builder.Build();

    if (!app.Environment.IsDevelopment())
    {
        app.UseHsts();
    }

    app.UseHttpsRedirection();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
    }

    app.MapControllers();

    app.UseSerilogRequestLogging(options =>
    {
        options.GetLevel = (ctx, _, ex) =>
            ex is not null || ctx.Response.StatusCode >= 500
                ? LogEventLevel.Error
                : LogEventLevel.Debug;
    });

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
```

- [ ] **Step 6: Add the project to the solution and wire up User Secrets**

Edit `MSG.BlazorApp.slnx` directly — add the new `<Project>` line as the first entry inside the existing `<Folder Name="/src/">` block (alphabetically "Api" sorts before "Application"):
```xml
  <Folder Name="/src/">
    <Project Path="src/MSG.BlazorApp.Api/MSG.BlazorApp.Api.csproj" />
    <Project Path="src/MSG.BlazorApp.Application/MSG.BlazorApp.Application.csproj" />
    <Project Path="src/MSG.BlazorApp.Contracts/MSG.BlazorApp.Contracts.csproj" />
    <Project Path="src/MSG.BlazorApp.Domain/MSG.BlazorApp.Domain.csproj" />
    <Project Path="src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj" />
    <Project Path="src/MSG.BlazorApp.Web/MSG.BlazorApp.Web.csproj" />
  </Folder>
```

Then set up User Secrets:
```powershell
dotnet user-secrets init --project "G:\Development\Personal\Projects\MSG.BlazorApp\src\MSG.BlazorApp.Api\MSG.BlazorApp.Api.csproj"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=MsgBlazorDb;Username=postgres;Password=<your-local-postgres-password>" --project "G:\Development\Personal\Projects\MSG.BlazorApp\src\MSG.BlazorApp.Api\MSG.BlazorApp.Api.csproj"
```
(Use whatever the real local Postgres password is — same value already used for `Web`'s local dev database.)

- [ ] **Step 7: Add the Api project reference to the Tests project**

Edit `tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj`, in the existing `ProjectReference` `ItemGroup`, add:
```xml
    <ProjectReference Include="..\..\src\MSG.BlazorApp.Api\MSG.BlazorApp.Api.csproj" />
```

- [ ] **Step 8: Confirm the scaffold builds**

Run: `dotnet build "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: `Build succeeded.`

- [ ] **Step 9: Write the failing test for the health endpoint**

`tests/MSG.BlazorApp.Tests/Api/HealthControllerTests.cs`:
```csharp
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using MSG.BlazorApp.Api.Controllers;

namespace MSG.BlazorApp.Tests.Api;

public class HealthControllerTests
{
    [Fact]
    public void Get_ReturnsOkWithStatus()
    {
        var sut = new HealthController();

        var result = sut.Get();

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().BeEquivalentTo(new { status = "ok" });
    }
}
```

- [ ] **Step 10: Run the test to verify it fails**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~HealthControllerTests"`
Expected: **compile error** — `MSG.BlazorApp.Api.Controllers.HealthController` does not exist yet.

- [ ] **Step 11: Implement HealthController**

`src/MSG.BlazorApp.Api/Controllers/HealthController.cs`:
```csharp
using Microsoft.AspNetCore.Mvc;

namespace MSG.BlazorApp.Api.Controllers;

[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "ok" });
}
```

- [ ] **Step 12: Run the test to verify it passes**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~HealthControllerTests"`
Expected: `Passed! - Failed: 0, Passed: 1`

- [ ] **Step 13: Commit**

```bash
git add src/MSG.BlazorApp.Api tests/MSG.BlazorApp.Tests/Api/HealthControllerTests.cs tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj MSG.BlazorApp.slnx
git commit -m "feat(api): scaffold MSG.BlazorApp.Api project with health endpoint"
```

---

### Task 2: JwtSettings and JwtTokenService

**Files:**
- Create: `src/MSG.BlazorApp.Api/Settings/JwtSettings.cs`
- Create: `src/MSG.BlazorApp.Api/Services/IJwtTokenService.cs`
- Create: `src/MSG.BlazorApp.Api/Services/JwtTokenService.cs`
- Modify: `src/MSG.BlazorApp.Api/Extensions/ApiServiceExtensions.cs`
- Modify: `src/MSG.BlazorApp.Api/appsettings.json`
- Test: `tests/MSG.BlazorApp.Tests/Api/JwtTokenServiceTests.cs`

**Interfaces:**
- Consumes: nothing from Task 1 beyond the project scaffold.
- Produces: `IJwtTokenService.GenerateToken(ApplicationUser user, IEnumerable<string> roles) : (string AccessToken, DateTime ExpiresAtUtc)` — Task 3 (`MeEndpointTests`) and Task 4 (`AuthController`) call this exact signature.
- Produces: `JwtSettings { string Issuer, string Audience, string SigningKey, int AccessTokenExpiryMinutes }`, section name `JwtSettings.SectionName = "Jwt"`.

- [ ] **Step 1: Write the failing tests**

`tests/MSG.BlazorApp.Tests/Api/JwtTokenServiceTests.cs`:
```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Api.Settings;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Tests.Api;

public class JwtTokenServiceTests
{
    private static JwtTokenService CreateSut(int expiryMinutes = 60) =>
        new(Options.Create(new JwtSettings
        {
            Issuer = "test-issuer",
            Audience = "test-audience",
            SigningKey = "this-is-a-test-signing-key-with-at-least-32-bytes",
            AccessTokenExpiryMinutes = expiryMinutes
        }));

    [Fact]
    public void GenerateToken_IncludesExpectedClaims()
    {
        var sut = CreateSut();
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com" };

        var (accessToken, _) = sut.GenerateToken(user, new[] { "Admin", "Manager" });

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);
        jwt.Subject.Should().Be("user-1");
        jwt.Claims.Should().Contain(c => c.Type == ClaimTypes.Email && c.Value == "x@x.com");
        jwt.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value)
            .Should().BeEquivalentTo("Admin", "Manager");
        jwt.Issuer.Should().Be("test-issuer");
        jwt.Audiences.Should().Contain("test-audience");
    }

    [Fact]
    public void GenerateToken_RespectsConfiguredExpiry()
    {
        var sut = CreateSut(expiryMinutes: 5);
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com" };

        var (_, expiresAtUtc) = sut.GenerateToken(user, Array.Empty<string>());

        expiresAtUtc.Should().BeCloseTo(DateTime.UtcNow.AddMinutes(5), TimeSpan.FromSeconds(5));
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~JwtTokenServiceTests"`
Expected: **compile error** — `JwtTokenService`/`JwtSettings` do not exist yet.

- [ ] **Step 3: Create JwtSettings**

`src/MSG.BlazorApp.Api/Settings/JwtSettings.cs`:
```csharp
namespace MSG.BlazorApp.Api.Settings;

public class JwtSettings
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenExpiryMinutes { get; set; } = 60;
}
```

- [ ] **Step 4: Create IJwtTokenService**

`src/MSG.BlazorApp.Api/Services/IJwtTokenService.cs`:
```csharp
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Api.Services;

public interface IJwtTokenService
{
    (string AccessToken, DateTime ExpiresAtUtc) GenerateToken(ApplicationUser user, IEnumerable<string> roles);
}
```

- [ ] **Step 5: Implement JwtTokenService**

`src/MSG.BlazorApp.Api/Services/JwtTokenService.cs`:
```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MSG.BlazorApp.Api.Settings;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Api.Services;

public class JwtTokenService : IJwtTokenService
{
    private readonly JwtSettings _settings;

    public JwtTokenService(IOptions<JwtSettings> settings)
    {
        _settings = settings.Value;
    }

    public (string AccessToken, DateTime ExpiresAtUtc) GenerateToken(ApplicationUser user, IEnumerable<string> roles)
    {
        var expiresAtUtc = DateTime.UtcNow.AddMinutes(_settings.AccessTokenExpiryMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(ClaimTypes.NameIdentifier, user.Id),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        if (!string.IsNullOrEmpty(user.Email))
            claims.Add(new Claim(ClaimTypes.Email, user.Email));

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.SigningKey));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            expires: expiresAtUtc,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAtUtc);
    }
}
```

This requires the `System.IdentityModel.Tokens.Jwt` and `Microsoft.IdentityModel.Tokens` types, which ship in the ASP.NET Core shared framework referenced by the `Microsoft.NET.Sdk.Web` SDK — no extra package needed yet (Task 3 adds the `Microsoft.AspNetCore.Authentication.JwtBearer` package for the validation side).

> If the build reports these types as missing, add `<PackageReference Include="Microsoft.IdentityModel.Tokens" Version="8.16.0" />` and `<PackageReference Include="System.IdentityModel.Tokens.Jwt" Version="8.16.0" />` to `MSG.BlazorApp.Api.csproj` — but try the build first, since `Sdk.Web` projects normally resolve these from the shared framework already.

- [ ] **Step 6: Register JwtSettings and JwtTokenService in DI**

Edit `src/MSG.BlazorApp.Api/Extensions/ApiServiceExtensions.cs`:
```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Api.Settings;

namespace MSG.BlazorApp.Api.Extensions;

public static class ApiServiceExtensions
{
    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.AddScoped<IJwtTokenService, JwtTokenService>();

        services.AddControllers();
        services.AddOpenApi();

        return services;
    }
}
```

- [ ] **Step 7: Add the Jwt config section (placeholder signing key)**

Edit `src/MSG.BlazorApp.Api/appsettings.json`, add before `"AllowedHosts"`:
```json
  "Jwt": {
    "Issuer": "MSG.BlazorApp.Api",
    "Audience": "MSG.BlazorApp.Clients",
    "SigningKey": "",
    "AccessTokenExpiryMinutes": 60
  },
```

Then set the real secret (never commit it):
```powershell
dotnet user-secrets set "Jwt:SigningKey" "REPLACE-WITH-A-RANDOM-64-CHARACTER-STRING" --project "G:\Development\Personal\Projects\MSG.BlazorApp\src\MSG.BlazorApp.Api\MSG.BlazorApp.Api.csproj"
```

- [ ] **Step 8: Run tests to verify they pass**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~JwtTokenServiceTests"`
Expected: `Passed! - Failed: 0, Passed: 2`

- [ ] **Step 9: Full build check**

Run: `dotnet build "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: `Build succeeded.`

- [ ] **Step 10: Commit**

```bash
git add src/MSG.BlazorApp.Api tests/MSG.BlazorApp.Tests/Api/JwtTokenServiceTests.cs
git commit -m "feat(api): add JwtSettings and JwtTokenService"
```

---

### Task 3: JWT Bearer authentication middleware + protected /api/me endpoint

**Files:**
- Modify: `src/MSG.BlazorApp.Api/MSG.BlazorApp.Api.csproj`
- Modify: `src/MSG.BlazorApp.Api/Extensions/ApiServiceExtensions.cs`
- Modify: `src/MSG.BlazorApp.Api/Program.cs`
- Create: `src/MSG.BlazorApp.Api/Controllers/MeController.cs`
- Modify: `tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj`
- Test: `tests/MSG.BlazorApp.Tests/Api/MeControllerTests.cs`
- Test: `tests/MSG.BlazorApp.Tests/Api/MeEndpointTests.cs`

**Interfaces:**
- Consumes: `IJwtTokenService.GenerateToken(ApplicationUser, IEnumerable<string>)` from Task 2, `JwtSettings` from Task 2.
- Produces: `MeController.Get() : IActionResult` returning `{ id, email, roles }` for an authenticated caller.

This is the task that proves the one real architectural gotcha called out in the design: `AddInfrastructureServices` (called earlier in `Program.cs`) runs `AddIdentity`, which sets the **cookie** scheme as the default authentication/challenge scheme. `AddApiServices` must explicitly override `DefaultAuthenticationScheme`/`DefaultChallengeScheme` to JWT Bearer, otherwise unauthenticated API calls would behave like a cookie app (redirect) instead of returning a clean `401`. The `MeEndpointTests` below assert the `401` directly.

Per the "no live database in tests" rule, `MeEndpointTests` builds a **bare** `TestServer` that registers only `AddApiServices` (JWT auth + controllers) — it never calls `AddApplicationServices`/`AddInfrastructureServices`, so it never needs a Postgres connection.

- [ ] **Step 1: Add the JWT Bearer and test-hosting packages**

Edit `src/MSG.BlazorApp.Api/MSG.BlazorApp.Api.csproj`, in the existing `PackageReference` `ItemGroup`, add:
```xml
    <PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" Version="10.0.9" />
```

Edit `tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj`, in the existing `PackageReference` `ItemGroup`, add:
```xml
    <PackageReference Include="Microsoft.AspNetCore.Mvc.Testing" Version="10.0.9" />
```

Run: `dotnet restore "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: restore succeeds.

- [ ] **Step 2: Write the failing unit test for MeController**

`tests/MSG.BlazorApp.Tests/Api/MeControllerTests.cs`:
```csharp
using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MSG.BlazorApp.Api.Controllers;

namespace MSG.BlazorApp.Tests.Api;

public class MeControllerTests
{
    [Fact]
    public void Get_ReturnsClaimsFromAuthenticatedUser()
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, "user-1"),
            new(ClaimTypes.Email, "x@x.com"),
            new(ClaimTypes.Role, "Admin")
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var sut = new MeController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };

        var result = sut.Get();

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().BeEquivalentTo(new { id = "user-1", email = "x@x.com", roles = new[] { "Admin" } });
    }
}
```

- [ ] **Step 3: Write the failing integration test for the JWT pipeline**

`tests/MSG.BlazorApp.Tests/Api/MeEndpointTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Headers;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Api.Controllers;
using MSG.BlazorApp.Api.Extensions;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Api.Settings;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Tests.Api;

public class MeEndpointTests : IAsyncLifetime
{
    private static readonly Dictionary<string, string?> TestConfig = new()
    {
        ["Jwt:Issuer"] = "test-issuer",
        ["Jwt:Audience"] = "test-audience",
        ["Jwt:SigningKey"] = "this-is-a-test-signing-key-with-at-least-32-bytes",
        ["Jwt:AccessTokenExpiryMinutes"] = "60"
    };

    private IHost _host = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _host = await new HostBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(TestConfig));
                webBuilder.ConfigureServices((context, services) =>
                {
                    services.AddApiServices(context.Configuration);
                    services.AddControllers().AddApplicationPart(typeof(MeController).Assembly);
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints => endpoints.MapControllers());
                });
            })
            .StartAsync();

        _client = _host.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _host.StopAsync();
        _host.Dispose();
    }

    [Fact]
    public async Task Get_ReturnsUnauthorized_WhenNoTokenProvided()
    {
        var response = await _client.GetAsync("/api/me");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_ReturnsOk_WhenValidTokenProvided()
    {
        var tokenService = new JwtTokenService(Options.Create(new JwtSettings
        {
            Issuer = "test-issuer",
            Audience = "test-audience",
            SigningKey = "this-is-a-test-signing-key-with-at-least-32-bytes",
            AccessTokenExpiryMinutes = 60
        }));
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com" };
        var (accessToken, _) = tokenService.GenerateToken(user, new[] { "Admin" });

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var response = await _client.GetAsync("/api/me");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
```

- [ ] **Step 4: Run tests to verify they fail**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~MeControllerTests|FullyQualifiedName~MeEndpointTests"`
Expected: **compile error** — `MeController` does not exist yet.

- [ ] **Step 5: Implement MeController**

`src/MSG.BlazorApp.Api/Controllers/MeController.cs`:
```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MSG.BlazorApp.Api.Controllers;

[ApiController]
[Route("api/me")]
[Authorize]
public class MeController : ControllerBase
{
    [HttpGet]
    public IActionResult Get()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = User.FindFirstValue(ClaimTypes.Email);
        var roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray();

        return Ok(new { id, email, roles });
    }
}
```

- [ ] **Step 6: Wire JWT Bearer authentication into ApiServiceExtensions**

Replace the contents of `src/MSG.BlazorApp.Api/Extensions/ApiServiceExtensions.cs`:
```csharp
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Api.Settings;

namespace MSG.BlazorApp.Api.Extensions;

public static class ApiServiceExtensions
{
    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.AddScoped<IJwtTokenService, JwtTokenService>();

        var jwtSettings = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
            ?? throw new InvalidOperationException("Jwt configuration section is missing.");

        // AddInfrastructureServices (called before this, via AddIdentity) sets the cookie
        // scheme as the default. Override it here so unauthenticated API calls get a
        // clean 401 instead of a cookie-style redirect.
        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticationScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwtSettings.Issuer,
                ValidateAudience = true,
                ValidAudience = jwtSettings.Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SigningKey)),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30)
            };
        });

        services.AddAuthorization();
        services.AddControllers();
        services.AddOpenApi();

        return services;
    }
}
```

- [ ] **Step 7: Add authentication/authorization middleware to Program.cs**

Edit `src/MSG.BlazorApp.Api/Program.cs`, insert before `app.MapControllers();`:
```csharp
    app.UseAuthentication();
    app.UseAuthorization();

```
So the pipeline order becomes: `UseHttpsRedirection()` → (dev-only `MapOpenApi()`) → `UseAuthentication()` → `UseAuthorization()` → `MapControllers()`.

- [ ] **Step 8: Run tests to verify they pass**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~MeControllerTests|FullyQualifiedName~MeEndpointTests"`
Expected: `Passed! - Failed: 0, Passed: 3`

- [ ] **Step 9: Full build and test check**

Run: `dotnet build "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: both succeed with no failures.

- [ ] **Step 10: Commit**

```bash
git add src/MSG.BlazorApp.Api tests/MSG.BlazorApp.Tests/Api/MeControllerTests.cs tests/MSG.BlazorApp.Tests/Api/MeEndpointTests.cs tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj
git commit -m "feat(api): add JWT Bearer authentication and protected /api/me endpoint"
```

---

### Task 4: AuthController — POST /api/auth/login

**Files:**
- Create: `src/MSG.BlazorApp.Api/Controllers/AuthController.cs`
- Test: `tests/MSG.BlazorApp.Tests/Api/AuthControllerTests.cs`

**Interfaces:**
- Consumes: `IAuthService.ValidateCredentialsAsync(LoginRequest) : Task<ServiceResult<string>>` (existing, `Infrastructure/Services/AuthService.cs:49`), `UserManager<ApplicationUser>.FindByIdAsync`/`GetRolesAsync` (existing Identity API), `IJwtTokenService.GenerateToken` (Task 2).
- Produces: `LoginResponse(string AccessToken, DateTime ExpiresAtUtc)` — the JSON body of a successful login.

- [ ] **Step 1: Write the failing tests**

`tests/MSG.BlazorApp.Tests/Api/AuthControllerTests.cs`:
```csharp
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Moq;
using MSG.BlazorApp.Api.Controllers;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Api;

public class AuthControllerTests
{
    private readonly Mock<IAuthService> _authServiceMock = new();
    private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
    private readonly Mock<IJwtTokenService> _tokenServiceMock = new();
    private readonly AuthController _sut;

    public AuthControllerTests()
    {
        _userManagerMock = MockHelpers.CreateUserManager();
        _sut = new AuthController(_authServiceMock.Object, _userManagerMock.Object, _tokenServiceMock.Object);
    }

    [Fact]
    public async Task Login_ReturnsUnauthorized_WhenCredentialsInvalid()
    {
        _authServiceMock.Setup(s => s.ValidateCredentialsAsync(It.IsAny<LoginRequest>()))
            .ReturnsAsync(ServiceResult<string>.Fail("Invalid email or password."));

        var result = await _sut.Login(new LoginRequest { Email = "x@x.com", Password = "wrong" });

        result.Should().BeOfType<UnauthorizedObjectResult>();
    }

    [Fact]
    public async Task Login_ReturnsUnauthorized_WhenUserLookupFails()
    {
        _authServiceMock.Setup(s => s.ValidateCredentialsAsync(It.IsAny<LoginRequest>()))
            .ReturnsAsync(ServiceResult<string>.Ok("user-1"));
        _userManagerMock.Setup(m => m.FindByIdAsync("user-1")).ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.Login(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Should().BeOfType<UnauthorizedObjectResult>();
    }

    [Fact]
    public async Task Login_ReturnsToken_WhenCredentialsValid()
    {
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com" };
        _authServiceMock.Setup(s => s.ValidateCredentialsAsync(It.IsAny<LoginRequest>()))
            .ReturnsAsync(ServiceResult<string>.Ok("user-1"));
        _userManagerMock.Setup(m => m.FindByIdAsync("user-1")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.GetRolesAsync(user)).ReturnsAsync(new List<string> { "Admin" });
        _tokenServiceMock
            .Setup(t => t.GenerateToken(user, It.Is<IEnumerable<string>>(r => r.Contains("Admin"))))
            .Returns(("signed-token", DateTime.UtcNow.AddHours(1)));

        var result = await _sut.Login(new LoginRequest { Email = "x@x.com", Password = "pass" });

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var response = okResult.Value.Should().BeOfType<LoginResponse>().Subject;
        response.AccessToken.Should().Be("signed-token");
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~AuthControllerTests"`
Expected: **compile error** — `MSG.BlazorApp.Api.Controllers.AuthController` does not exist yet.

- [ ] **Step 3: Implement AuthController**

`src/MSG.BlazorApp.Api/Controllers/AuthController.cs`:
```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtTokenService _tokenService;

    public AuthController(
        IAuthService authService,
        UserManager<ApplicationUser> userManager,
        IJwtTokenService tokenService)
    {
        _authService = authService;
        _userManager = userManager;
        _tokenService = tokenService;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var validation = await _authService.ValidateCredentialsAsync(request);
        if (!validation.Success || validation.Data is null)
            return Unauthorized(new { message = validation.Message });

        var user = await _userManager.FindByIdAsync(validation.Data);
        if (user is null)
            return Unauthorized(new { message = "Invalid email or password." });

        var roles = await _userManager.GetRolesAsync(user);
        var (accessToken, expiresAtUtc) = _tokenService.GenerateToken(user, roles);

        return Ok(new LoginResponse(accessToken, expiresAtUtc));
    }
}

public record LoginResponse(string AccessToken, DateTime ExpiresAtUtc);
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~AuthControllerTests"`
Expected: `Passed! - Failed: 0, Passed: 3`

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Api/Controllers/AuthController.cs tests/MSG.BlazorApp.Tests/Api/AuthControllerTests.cs
git commit -m "feat(api): add POST /api/auth/login issuing JWT access tokens"
```

---

### Task 5: OpenAPI/Scalar docs, final verification, manual smoke test

**Files:**
- Modify: `src/MSG.BlazorApp.Api/MSG.BlazorApp.Api.csproj`
- Modify: `src/MSG.BlazorApp.Api/Program.cs`

**Interfaces:**
- Consumes: nothing new — this task only adds developer-facing documentation UI and does final verification.

- [ ] **Step 1: Add the Scalar package**

Edit `src/MSG.BlazorApp.Api/MSG.BlazorApp.Api.csproj`, in the `PackageReference` `ItemGroup`, add:
```xml
    <PackageReference Include="Scalar.AspNetCore" Version="2.16.8" />
```

Run: `dotnet restore "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: restore succeeds.

- [ ] **Step 2: Map Scalar UI in Program.cs (dev-only)**

Edit `src/MSG.BlazorApp.Api/Program.cs`:
1. Add `using Scalar.AspNetCore;` to the top of the file.
2. Change:
```csharp
    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
    }
```
to:
```csharp
    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.MapScalarApiReference();
    }
```

- [ ] **Step 3: Full build and full test suite**

Run: `dotnet build "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: `Build succeeded.`

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: all tests pass, including every test added in Tasks 1–4.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Api/MSG.BlazorApp.Api.csproj src/MSG.BlazorApp.Api/Program.cs
git commit -m "feat(api): add Scalar interactive API documentation"
```

- [ ] **Step 5: Manual smoke test (run once locally, not part of the automated suite)**

Ensure the local Postgres instance used by `Web` is running, then:
```powershell
dotnet run --project "G:\Development\Personal\Projects\MSG.BlazorApp\src\MSG.BlazorApp.Api"
```
In another terminal:
```powershell
# Anonymous call to the protected endpoint -> expect 401
curl.exe -i https://localhost:7201/api/me --insecure

# Login with the seeded admin account -> expect 200 with an accessToken
curl.exe -i https://localhost:7201/api/auth/login --insecure `
  -H "Content-Type: application/json" `
  -d '{"email":"admin@msgapp.com","password":"Admin@123456"}'

# Call /api/me again with the returned accessToken -> expect 200 with id/email/roles
curl.exe -i https://localhost:7201/api/me --insecure -H "Authorization: Bearer <paste accessToken here>"
```
Also open `https://localhost:7201/scalar/v1` in a browser to confirm the interactive API docs render.

Report the results (build output, `dotnet test` summary, and the three smoke-test responses) before considering this plan complete, per this project's "test/build after every feature" rule.

## Follow-up Work (Not in This Plan)
- Refresh token issuance/rotation/revocation.
- Real business-resource controllers (Users, Items, etc.).
- CORS configuration once a real client origin is known.
