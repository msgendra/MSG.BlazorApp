using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ApplicationUserClaimsPrincipalFactory
    : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>
{
    public ApplicationUserClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        IOptions<IdentityOptions> optionsAccessor)
        : base(userManager, roleManager, optionsAccessor) { }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        if (!string.IsNullOrWhiteSpace(user.FullName))
            identity.AddClaim(new Claim(AppClaimTypes.FullName, user.FullName));

        if (!string.IsNullOrEmpty(user.Avatar))
            identity.AddClaim(new Claim(AppClaimTypes.AvatarUrl, user.Avatar));

        var settings = user.UserSettings is not null
            ? JsonSerializer.Deserialize<UserSettingsDto>(user.UserSettings) ?? new UserSettingsDto()
            : new UserSettingsDto();

        identity.AddClaim(new Claim(AppClaimTypes.UserSettings, JsonSerializer.Serialize(settings)));

        return identity;
    }
}
