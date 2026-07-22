using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Roles;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class RoleService : IRoleService
{
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ILogger<RoleService> _logger;

    public RoleService(
        RoleManager<ApplicationRole> roleManager, IDbContextFactory<AppDbContext> dbFactory, ILogger<RoleService> logger)
    {
        _roleManager = roleManager;
        _dbFactory = dbFactory;
        _logger = logger;
    }

    public async Task<ServiceResult<List<string>>> GetAllRoleNamesAsync()
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var roles = await db.Roles.Select(r => r.Name!).ToListAsync();
            return ServiceResult<List<string>>.Ok(roles);
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<List<string>>(_logger, ex, nameof(GetAllRoleNamesAsync));
        }
    }

    public async Task<ServiceResult<List<RoleDto>>> GetManageableRolesAsync(CancellationToken ct = default)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var roles = await db.Roles
                .AsNoTracking()
                .Where(r => r.NormalizedName != "ADMIN")
                .OrderBy(r => r.Name)
                .Select(r => new RoleDto(r.Id, r.Name!, r.Description))
                .ToListAsync(ct);

            return ServiceResult<List<RoleDto>>.Ok(roles);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<List<RoleDto>>(_logger, ex, nameof(GetManageableRolesAsync));
        }
    }

    public async Task<ServiceResult<List<RoleDto>>> GetAllRolesAsync(CancellationToken ct = default)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var roles = await db.Roles
                .AsNoTracking()
                .OrderBy(r => r.Name)
                .Select(r => new RoleDto(r.Id, r.Name!, r.Description))
                .ToListAsync(ct);

            return ServiceResult<List<RoleDto>>.Ok(roles);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<List<RoleDto>>(_logger, ex, nameof(GetAllRolesAsync));
        }
    }

    public async Task<ServiceResult<RoleDto>> GetRoleByIdAsync(string id, CancellationToken ct = default)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var role = await db.Roles.FindAsync([id], ct);
            if (role is null)
                return ServiceResult<RoleDto>.Fail("Role not found.");

            return ServiceResult<RoleDto>.Ok(new RoleDto(role.Id, role.Name!, role.Description));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<RoleDto>(_logger, ex, nameof(GetRoleByIdAsync));
        }
    }

    public async Task<ServiceResult> CreateRoleAsync(CreateRoleRequest request, CancellationToken ct = default)
    {
        try
        {
            if (await _roleManager.RoleExistsAsync(request.Name))
                return ServiceResult.Fail("A role with that name already exists.");

            var role = new ApplicationRole(request.Name)
            {
                Description = request.Description
            };

            var result = await _roleManager.CreateAsync(role);
            return result.Succeeded
                ? ServiceResult.Ok()
                : ServiceResult.Fail("Failed to create role.", result.Errors.Select(e => e.Description).ToList());
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(CreateRoleAsync));
        }
    }

    public async Task<ServiceResult> UpdateRoleAsync(UpdateRoleRequest request, CancellationToken ct = default)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);

            var nameTaken = await db.Roles
                .AsNoTracking()
                .AnyAsync(r => r.NormalizedName == request.Name.ToUpperInvariant() && r.Id != request.Id, ct);
            if (nameTaken)
                return ServiceResult.Fail("A role with that name already exists.");

            var role = await _roleManager.FindByIdAsync(request.Id);
            if (role is null)
                return ServiceResult.Fail("Role not found.");

            if (role.NormalizedName == "ADMIN")
                return ServiceResult.Fail("The built-in Admin role cannot be modified.");

            role.Name = request.Name;
            role.NormalizedName = request.Name.ToUpperInvariant();
            role.Description = request.Description;

            var updateResult = await _roleManager.UpdateAsync(role);
            return updateResult.Succeeded
                ? ServiceResult.Ok()
                : ServiceResult.Fail("Failed to update role.", updateResult.Errors.Select(e => e.Description).ToList());
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateRoleAsync));
        }
    }

    public async Task<ServiceResult> DeleteRoleAsync(string id, CancellationToken ct = default)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);

            var isBuiltIn = await db.Roles
                .AsNoTracking()
                .AnyAsync(r => r.Id == id && r.NormalizedName == "ADMIN", ct);
            if (isBuiltIn)
                return ServiceResult.Fail("The built-in Admin role cannot be deleted.");

            var hasUsers = await db.UserRoles
                .AsNoTracking()
                .AnyAsync(ur => ur.RoleId == id, ct);
            if (hasUsers)
                return ServiceResult.Fail("Cannot delete a role that has related users.");

            var role = await _roleManager.FindByIdAsync(id);
            if (role is null)
                return ServiceResult.Fail("Role not found.");

            var result = await _roleManager.DeleteAsync(role);
            return result.Succeeded
                ? ServiceResult.Ok()
                : ServiceResult.Fail("Failed to delete role.", result.Errors.Select(e => e.Description).ToList());
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteRoleAsync));
        }
    }

    public async Task<ServiceResult<bool>> IsRoleNameTakenAsync(string name, string? excludeId = null, CancellationToken ct = default)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var normalizedName = name.ToUpperInvariant();
            var exists = await db.Roles
                .AsNoTracking()
                .AnyAsync(r => r.NormalizedName == normalizedName && r.Id != excludeId, ct);

            return ServiceResult<bool>.Ok(exists);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<bool>(_logger, ex, nameof(IsRoleNameTakenAsync));
        }
    }
}
