# Architecture

Layer order (innermost to outermost):
Domain -> Contracts -> Application -> Infrastructure -> Web

- Domain: ApplicationUser (IdentityUser + IAuditableEntity), ApplicationRole, IAuditableEntity
- Contracts: DTOs, ServiceResult<T>, PagedResult<T>
- Application: Service interfaces, FluentValidation validators, ApplicationServiceExtensions
- Infrastructure: AppDbContext (IdentityDbContext), SeedDataService, service implementations
- Web: Program.cs, AdminLayout, AuthLayout, auth pages, admin pages
- Tests: xUnit, Moq, FluentAssertions, MockHelpers pattern

All tables strip AspNet prefix: Users, Roles, UserRoles, UserClaims, UserLogins, UserTokens, RoleClaims.

Domain uses FrameworkReference Include="Microsoft.AspNetCore.App" to access IdentityUser without coupling to EF Core.
