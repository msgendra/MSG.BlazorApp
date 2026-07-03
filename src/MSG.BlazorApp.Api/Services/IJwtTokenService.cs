using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Api.Services;

public interface IJwtTokenService
{
    (string AccessToken, DateTime ExpiresAtUtc) GenerateToken(
        ApplicationUser user, IEnumerable<string> roles, IEnumerable<string> permissions);
}
