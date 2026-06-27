using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ApplicationUserClaimsPrincipalFactory
    : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;

    public ApplicationUserClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        IOptions<IdentityOptions> optionsAccessor,
        IDbContextFactory<AppDbContext> dbFactory)
        : base(userManager, roleManager, optionsAccessor)
    {
        _dbFactory = dbFactory;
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

        if (roleNames.Any(r => r.Equals("Admin", StringComparison.OrdinalIgnoreCase)))
        {
            foreach (var (_, features) in AppFeatures.Groups)
                foreach (var feature in features)
                    foreach (var action in AppFeatures.Actions.All)
                        identity.AddClaim(new Claim("Permission", AppFeatures.Permission(feature, action)));
        }
        else
        {
            await using var db = await _dbFactory.CreateDbContextAsync();

            var roleIds = await RoleManager.Roles
                .Where(r => roleNames.Contains(r.Name!))
                .Select(r => r.Id)
                .ToListAsync();

            var permissions = await db.FeaturePermissions
                .AsNoTracking()
                .Where(fp => roleIds.Contains(fp.RoleId))
                .ToListAsync();

            var granted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var fp in permissions)
            {
                if (fp.CanView)   granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.View));
                if (fp.CanAdd)    granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.Add));
                if (fp.CanEdit)   granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.Edit));
                if (fp.CanDelete) granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.Delete));
            }

            foreach (var p in granted)
                identity.AddClaim(new Claim("Permission", p));
        }

        return identity;
    }
}
