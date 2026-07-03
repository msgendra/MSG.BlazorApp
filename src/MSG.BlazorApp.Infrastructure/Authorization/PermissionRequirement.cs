using Microsoft.AspNetCore.Authorization;

namespace MSG.BlazorApp.Infrastructure.Authorization;

public record PermissionRequirement(string Permission) : IAuthorizationRequirement;
