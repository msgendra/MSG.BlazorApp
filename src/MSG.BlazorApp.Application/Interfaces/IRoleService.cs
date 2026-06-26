using MSG.BlazorApp.Contracts.Common;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IRoleService
{
    Task<ServiceResult<List<string>>> GetAllRoleNamesAsync();
}
