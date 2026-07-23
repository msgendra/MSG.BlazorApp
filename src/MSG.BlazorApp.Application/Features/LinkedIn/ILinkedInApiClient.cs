namespace MSG.BlazorApp.Application.Features.LinkedIn;

public interface ILinkedInApiClient
{
    string BuildAuthorizeUrl(string clientId, string scope, string redirectUri, string state);
    Task<LinkedInTokenResult> ExchangeCodeAsync(string clientId, string clientSecret, string code, string redirectUri, CancellationToken ct = default);
    Task<LinkedInTokenResult> RefreshTokenAsync(string clientId, string clientSecret, string refreshToken, CancellationToken ct = default);
    Task<LinkedInUserInfo> GetUserInfoAsync(string accessToken, CancellationToken ct = default);
    Task<LinkedInImageUploadTarget> InitializeImageUploadAsync(string accessToken, string authorUrn, CancellationToken ct = default);
    Task UploadImageBinaryAsync(string uploadUrl, string accessToken, byte[] imageBytes, CancellationToken ct = default);
    Task<string> CreatePostAsync(string accessToken, LinkedInCreatePostPayload payload, CancellationToken ct = default);
    Task DeletePostAsync(string accessToken, string postUrn, CancellationToken ct = default);
}

public record LinkedInTokenResult(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string? RefreshToken,
    DateTimeOffset? RefreshTokenExpiresAt,
    string Scope);

public record LinkedInUserInfo(string Sub, string Name);

public record LinkedInImageUploadTarget(string UploadUrl, string ImageUrn);

public record LinkedInCreatePostPayload(
    string AuthorUrn,
    string Commentary,
    string? ArticleUrl,
    string? ImageUrn);

public class LinkedInApiException : Exception
{
    public LinkedInApiException(string message) : base(message)
    {
    }
}
