using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Roles;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Infrastructure.Services;

public class RoleService : IRoleService
{
    private readonly RoleManager<ApplicationRole> _roleManager;

    public RoleService(RoleManager<ApplicationRole> roleManager)
    {
        _roleManager = roleManager;
    }

    public async Task<ServiceResult<List<string>>> GetAllRoleNamesAsync()
    {
        var roles = await _roleManager.Roles.Select(r => r.Name!).ToListAsync();
        return ServiceResult<List<string>>.Ok(roles);
    }

    public async Task<ServiceResult<List<RoleDto>>> GetManageableRolesAsync(CancellationToken ct = default)
    {
        var roles = await _roleManager.Roles
            .Where(r => r.NormalizedName != "ADMIN")
            .OrderBy(r => r.Name)
            .Select(r => new RoleDto(r.Id, r.Name!, r.Description))
            .ToListAsync(ct);

        return ServiceResult<List<RoleDto>>.Ok(roles);
    }
}
