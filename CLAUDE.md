# MSG.BlazorApp - Claude Code Guide

## Project
.NET 10 MudBlazor Admin app. Clean Architecture. PostgreSQL via EF Core. ASP.NET Core Identity.

## Run
```powershell
dotnet run --project src/MSG.BlazorApp.Web
```

## Test
```powershell
dotnet test MSG.BlazorApp.slnx
```

## Migrations
```powershell
dotnet ef migrations add <Name> --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
```

## After Every Feature or Change
After creating or updating any feature, always:
1. Add or update unit tests covering the new/changed behaviour
2. Build: `dotnet build MSG.BlazorApp.slnx`
3. Run tests: `dotnet test MSG.BlazorApp.slnx`
Report build and test results before considering the task done.

## Critical Rules
- No global render mode — per-page `@rendermode @(new InteractiveServerRenderMode())`
- `AddIdentity<ApplicationUser, ApplicationRole>()` — never AddDefaultIdentity
- `AddCascadingAuthenticationState()` in Program.cs — no wrapper component
- All services return `ServiceResult<T>` — no exceptions to UI
- FluentValidation in Blazor via Blazored.FluentValidation (`<FluentValidationValidator />`)
- Table names strip AspNet prefix (Users, Roles, UserRoles, UserClaims, UserLogins, UserTokens, RoleClaims)
- `UseAuthentication()` / `UseAuthorization()` NOT needed — cascading auth state handles it

## Layer Dependencies
Domain <- Contracts <- Application <- Infrastructure <- Web
Tests -> Application, Infrastructure, Domain, Contracts

## Default Admin
Email: admin@msgapp.com | Password: Admin@123456 (configurable under Seed in appsettings.json)

## MudBlazor 9.x Notes
- `ShowMessageBoxAsync` (not ShowMessageBox)
- `Gutters="false"` on MudToolBar (not DisableGutters)
- `@rendermode @(new InteractiveServerRenderMode())` (shorthand InteractiveServer may not resolve)
- `IMudDialogInstance` for dialog CascadingParameter

## Memory & Rules
All project rules and knowledge are in `.claude/`. Read `.claude/MEMORY.md` at the start of any session to find the relevant rule file before making decisions.
- `.claude/dotnet-architecture.md` — project info, architecture, DI, patterns
- `.claude/frontend-styling.md` — MudBlazor components and conventions
- `.claude/data-privacy.md` — secrets, security, data protection

## Claude Code Terminal Rules
- Achieve multi-step goals using a single, direct tool call instead of chaining commands or splitting them into separate steps.
- NEVER use operators like `&&`, `;`, `||`, or `|` — they trigger security blocks.
- To execute tasks in specific directories, use tool-native path flags instead of `cd`:
  - Git: `git -C "G:\Development\Personal\Projects\MSG.BlazorApp" <command>`
  - NPM: `npm --prefix <path> <command>`
  - Dotnet: `dotnet <command> <path-to-csproj-or-sln>`
- Always provide the full absolute path in flags to prevent path resolution overhead.
