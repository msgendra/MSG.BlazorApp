using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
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
}
