using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Roles;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IRoleService
{
    Task<ServiceResult<List<string>>> GetAllRoleNamesAsync();
    Task<ServiceResult<List<RoleDto>>> GetManageableRolesAsync(CancellationToken ct = default);
}
