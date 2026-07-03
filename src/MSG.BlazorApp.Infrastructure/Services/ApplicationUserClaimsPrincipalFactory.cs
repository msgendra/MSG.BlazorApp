using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ApplicationUserClaimsPrincipalFactory
    : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>
{
    private readonly IPermissionService _permissionService;

    public ApplicationUserClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        IOptions<IdentityOptions> optionsAccessor,
        IPermissionService permissionService)
        : base(userManager, roleManager, optionsAccessor)
    {
        _permissionService = permissionService;
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        if (!string.IsNullOrWhiteSpace(user.FullName))
            identity.AddClaim(new Claim(AppClaimTypes.FullName, user.FullName));

        if (!string.IsNullOrEmpty(user.Avatar))
            identity.AddClaim(new Claim(AppClaimTypes.AvatarUrl, user.Avatar));

        var settings = UserSettingsSerializer.Deserialize(user.UserSettings);
        identity.AddClaim(new Claim(AppClaimTypes.UserSettings, UserSettingsSerializer.Serialize(settings)));

        var roleNames = await UserManager.GetRolesAsync(user);
        var permissions = await _permissionService.GetPermissionClaimValuesAsync(roleNames);

        foreach (var p in permissions)
            identity.AddClaim(new Claim("Permission", p));

        return identity;
    }
}
