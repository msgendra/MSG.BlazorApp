using Microsoft.AspNetCore.Authorization;

namespace MSG.BlazorApp.Web.Authorization;

public record PermissionRequirement(string Permission) : IAuthorizationRequirement;
