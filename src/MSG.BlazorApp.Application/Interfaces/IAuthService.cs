using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Common;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IAuthService
{
    Task<ServiceResult> LoginAsync(LoginRequest request);
    Task<ServiceResult<string>> ValidateCredentialsAsync(LoginRequest request);
    Task<ServiceResult> RegisterAsync(RegisterRequest request);
    Task<ServiceResult> ForgotPasswordAsync(ForgotPasswordRequest request);
    Task<ServiceResult> ResetPasswordAsync(ResetPasswordRequest request);
    Task LogoutAsync();
}
