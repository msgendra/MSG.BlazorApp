# MSG.BlazorApp

.NET 10 MudBlazor Admin Application with Clean Architecture.

This is a **starter template**, not a single-purpose app — it ships with a working admin backend, a public-facing site, and a minimal REST API already wired together, so you can drop in your own domain features on top of it or strip out the ones you don't need (see `.claude/memory/feature_module_removal_guide.md`).

## What's Included

**Admin app** (behind login, permission-policy gated):
- Items management — Item Categories and Items catalog, with multi-image/gallery uploads and currency-priced items
- Posts / content management — CRUD editor for blog-style posts (Liquid/Fluid templates), feature-flagged
- LinkedIn integration — OAuth-connect an account/org and compose/publish posts from the admin UI, feature-flagged
- Users, Roles and Permissions — full identity administration with policy-based `Permission:*` authorization
- System Parameters, reference data (Currencies, Languages, Countries/Provinces/Cities)
- Audit log / entity-change history, Hangfire background jobs dashboard, self-service user profile
- Transactional email (SMTP or SendGrid) for welcome/reset-password flows

**Public-facing pages** (no login required):
- Public Items catalog — list and detail pages
- Public Posts — list and detail-by-SEO-slug pages
- Login / registration (flag-gated) / forgot-reset password

**REST API** (`MSG.BlazorApp.Api`):
- JWT Bearer auth (`/api/auth/login`), current-user (`/api/me`) and health endpoints, OpenAPI/Scalar docs — a starting point to build out a full API surface on the same Infrastructure layer as the Blazor app

**Platform**:
- Clean Architecture layering (Domain → Contracts → Application → Infrastructure → Web/Api)
- Localization out of the box (Spanish default, English), per-user culture
- Feature flags (`Features:EnableRegistration` / `LinkedInEnabled` / `PostsEnabled`) to toggle optional modules without code changes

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
  MSG.BlazorApp.Api/             # JWT-authenticated REST API (Controllers, Program.cs)
tests/
  MSG.BlazorApp.Tests/           # xUnit unit tests
```

## Built with Claude Code

This template was designed and implemented end-to-end using [Claude Code](https://claude.com/claude-code), Anthropic's coding agent, following a documented spec-first workflow rather than ad-hoc prompting. The process and its artifacts are kept in the repo on purpose, so anyone continuing this project with an AI agent has the same context:

- **Spec → Plan → Execute**: every feature started as a short design spec (`docs/superpowers/specs/`) capturing the *why* and trade-offs considered, followed by a step-by-step TDD implementation plan (`docs/superpowers/plans/`) with explicit build/test/commit checkpoints per step. (`superpowers` is the name of the Claude Code skill plugin that drives this workflow — hence the folder name.)
- **Persistent memory**: `CLAUDE.md` is what Claude Code reads at the start of every session — run/test/migration commands, critical architecture rules, and a pointer to `.claude/memory/MEMORY.md`, which indexes topical rule files (architecture, MudBlazor conventions, data privacy, localization) plus one memory file per shipped feature. Each feature file records the non-obvious gotchas found while building it (a MudBlazor API quirk, an EF Core concurrency fix, a data-protection edge case) so they get applied consistently instead of rediscovered — or reintroduced as a regression — in a later session.
- **`AGENTS.md`**: a condensed, tool-agnostic quick-reference for any AI coding agent working in this repo (not Claude Code-specific); it still defers to `.claude/memory/` as the source of truth.
- **Feature Module Removal Guide** (`.claude/memory/feature_module_removal_guide.md`): since this is a template meant to be trimmed down, this doc walks through fully removing or flag-disabling an optional `Features/<Name>/` module, using the LinkedIn integration as the worked example.

## Logs
Written to `Logs/log-YYYYMMDD.txt` (rolling daily, 30-day retention).

## Caching
In-memory only — no Redis/distributed cache configured.
- **HybridCache** — decrypted email settings (`Parameters` feature) are cached under the `parameters` tag with a 30-day expiration; effectively refreshed only when an admin saves the Email Settings page, which evicts the tag.
- **OutputCache** — public Posts and Items pages are cached for 10 minutes (varying by culture), under a shared `public-content` tag. Any create/update/delete on Items, Item Categories, or Posts evicts that tag immediately, so public pages reflect edits right away instead of waiting out the TTL. Posts and Items intentionally share one tag (no per-feature isolation), so a write to either evicts both — accepted tradeoff since the worst case is just an extra cache miss.

## Before Deploying Beyond Local Dev

The values committed in `appsettings.json` are local-dev placeholders only. Before running this anywhere but your own machine:

- Change the seeded `Seed:AdminPassword` / `Seed:ManagerPassword` / `Seed:GenericUserPassword` values (or disable seeding) — these are public defaults documented in this repo.
- Set the real database connection string, SMTP/SendGrid credentials, and JWT signing key via [.NET User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) in development or environment variables / a secret manager (e.g. Key Vault) in production — never commit real values into `appsettings.json`.
- LinkedIn integration credentials (Client ID/Secret) are configured at runtime through the admin Connections page, not `appsettings.json` — no action needed there.

## License
MIT — see [LICENSE](LICENSE).
