# Conventions

- No global render mode; per-page `@rendermode @(new InteractiveServerRenderMode())`
- AddIdentity (not AddDefaultIdentity) — supports ApplicationRole
- AddCascadingAuthenticationState() in Program.cs (not a wrapper component)
- All service methods return ServiceResult / ServiceResult<T>
- FluentValidation in Blazor: Blazored.FluentValidation package (<FluentValidationValidator />)
- Avatar stored as string? (URL/path, not byte[])
- Serilog two-stage bootstrap: CreateBootstrapLogger() then ReadFrom.Configuration
- EF migrations: --project Infrastructure --startup-project Web
- Test mocks: MockHelpers.cs pattern (UserManager, SignInManager, RoleManager)
- MudBlazor 9.x: ShowMessageBoxAsync, Gutters="false", IMudDialogInstance
