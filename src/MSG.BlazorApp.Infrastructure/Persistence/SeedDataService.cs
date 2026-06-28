using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using Org.BouncyCastle.Bcpg.Sig;
using System.Data;

namespace MSG.BlazorApp.Infrastructure.Persistence;

public class SeedDataService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SeedDataService> _logger;
    private readonly AppDbContext _db;

    private static readonly string[] Roles = ["Admin", "Manager", "User"];

    // Default permissions per non-Admin role: (view, add, edit, delete)
    private static readonly Dictionary<string, (bool view, bool add, bool edit, bool delete)> DefaultPermissions = new()
    {
        ["Manager"] = (true, true, true, false),
        ["User"]    = (true, false, false, false),
    };

    private static readonly Dictionary<string, (string isoCode, string Name)> Currencies = new() {
        ["ARS"] = ("ARS", "Peso Argentino"),
        ["USD"] = ("USD", "US Dollar"),
        ["EUR"] = ("EUR", "Euro")
    };

    public SeedDataService(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        IConfiguration configuration,
        ILogger<SeedDataService> logger,
        AppDbContext db)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _configuration = configuration;
        _logger = logger;
        _db = db;
    }

    public async Task SeedAsync()
    {
        _db.AuditingEnabled = false;
        try
        {
            await SeedRolesAsync();
            await SeedAdminUserAsync();
            await SeedManagerUserAsync();
            await SeedUserAsync();
            await SeedDefaultPermissionsAsync();
            await SeedCurrenciesAsync();
        }
        finally
        {
            _db.AuditingEnabled = true;
        }
    }

    private async Task SeedRolesAsync()
    {
        foreach (var roleName in Roles)
        {
            if (!await _roleManager.RoleExistsAsync(roleName))
            {
                var result = await _roleManager.CreateAsync(new ApplicationRole(roleName));
                if (!result.Succeeded)
                    _logger.LogError("Failed to create role {Role}: {Errors}", roleName,
                        string.Join(", ", result.Errors.Select(e => e.Description)));
            }
        }
    }

    private async Task SeedAdminUserAsync()
    {
        var email = _configuration["Seed:AdminEmail"] ?? "admin@msgapp.com";
        var password = _configuration["Seed:AdminPassword"] ?? "Admin@123456";

        if (await _userManager.FindByEmailAsync(email) is not null)
            return;

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "System",
            LastName = "Admin",
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, "Admin");
        }
        else
        {
            _logger.LogError("Failed to seed admin user: {Errors}",
                string.Join(", ", result.Errors.Select(e => e.Description)));
        }
    }

    private async Task SeedManagerUserAsync()
    {
        var email = _configuration["Seed:ManagerEmail"] ?? "manager@msgapp.com";
        var password = _configuration["Seed:ManagerPassword"] ?? "Manager@123456";

        if (await _userManager.FindByEmailAsync(email) is not null)
            return;

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "Manager",
            LastName = "Manager",
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, "Manager");
        }
        else
        {
            _logger.LogError("Failed to seed manager user: {Errors}",
                string.Join(", ", result.Errors.Select(e => e.Description)));
        }
    }

    private async Task SeedUserAsync()
    {
        var email = _configuration["Seed:GenericUserEmail"] ?? "user@msgapp.com";
        var password = _configuration["Seed:GenericUserPassword"] ?? "User@123456";

        if (await _userManager.FindByEmailAsync(email) is not null)
            return;

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "Generic",
            LastName = "User",
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, "User");
        }
        else
        {
            _logger.LogError("Failed to seed generic user: {Errors}",
                string.Join(", ", result.Errors.Select(e => e.Description)));
        }
    }

    private async Task SeedDefaultPermissionsAsync()
    {
        foreach (var (roleName, defaults) in DefaultPermissions)
        {
            var role = await _roleManager.FindByNameAsync(roleName);
            if (role is null) continue;

            foreach (var feature in AppFeatures.All)
            {
                var exists = await _db.FeaturePermissions
                    .AnyAsync(fp => fp.RoleId == role.Id && fp.Feature == feature);

                if (exists) continue;

                _db.FeaturePermissions.Add(new FeaturePermission
                {
                    RoleId = role.Id,
                    Feature = feature,
                    CanView   = defaults.view,
                    CanAdd    = defaults.add,
                    CanEdit   = defaults.edit,
                    CanDelete = defaults.delete
                });
            }
        }

        await _db.SaveChangesAsync();
    }

    private async Task SeedCurrenciesAsync()
    {
        foreach (var (isoCode, data) in Currencies)
        {
            var exists = await _db.Currencies
                    .AnyAsync(c => c.ISO == isoCode);

            if (exists) continue;

            _db.Currencies.Add(new Currency
            {
                ISO = isoCode,
                Name = data.Name
            });
        }

        await _db.SaveChangesAsync();
    }
}