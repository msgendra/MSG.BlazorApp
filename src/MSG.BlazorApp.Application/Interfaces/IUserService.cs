using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IUserService
{
    Task<ServiceResult<List<UserDto>>> GetAllUsersAsync();
    Task<ServiceResult<UserDto>> GetUserByIdAsync(string id);
    Task<ServiceResult> CreateUserAsync(CreateUserRequest request);
    Task<ServiceResult> UpdateUserAsync(UpdateUserRequest request);
    Task<ServiceResult> DeleteUserAsync(string id);
    Task<ServiceResult> ToggleActiveAsync(string id);
}
