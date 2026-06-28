using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Roles;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IRoleService
{
    Task<ServiceResult<List<string>>> GetAllRoleNamesAsync();
    Task<ServiceResult<List<RoleDto>>> GetManageableRolesAsync(CancellationToken ct = default);
    Task<ServiceResult<List<RoleDto>>> GetAllRolesAsync(CancellationToken ct = default);
    Task<ServiceResult<RoleDto>> GetRoleByIdAsync(string id, CancellationToken ct = default);
    Task<ServiceResult> CreateRoleAsync(CreateRoleRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateRoleAsync(UpdateRoleRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteRoleAsync(string id, CancellationToken ct = default);
    Task<ServiceResult<bool>> IsRoleNameTakenAsync(string name, string? excludeId = null, CancellationToken ct = default);
}
