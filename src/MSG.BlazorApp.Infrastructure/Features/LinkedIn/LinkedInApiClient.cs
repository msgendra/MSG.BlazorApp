using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Features.LinkedIn;

public class LinkedInApiClient : ILinkedInApiClient
{
    private const string HttpClientName = "LinkedIn";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly LinkedInSettings _settings;
    private readonly ILogger<LinkedInApiClient> _logger;

    public LinkedInApiClient(IHttpClientFactory httpClientFactory, IOptions<LinkedInSettings> settings, ILogger<LinkedInApiClient> logger)
    {
        _httpClientFactory = httpClientFactory;
        _settings = settings.Value;
        _logger = logger;
    }

    /// <summary>
    /// LinkedIn's versioned REST APIs have no "latest" sentinel — the LinkedIn-Version header must be a
    /// concrete YYYYMM string, and LinkedIn deprecates versions roughly 12 months after release (a stale
    /// version fails with 426 NONEXISTENT_VERSION). Falling back to "2 months ago" when unconfigured keeps
    /// the header inside LinkedIn's active window automatically, without needing a periodic manual bump.
    /// An explicit LinkedIn:ApiVersion in config still overrides this, to pin a specific tested version.
    /// </summary>
    private string EffectiveApiVersion => string.IsNullOrWhiteSpace(_settings.ApiVersion)
        ? DateTimeOffset.UtcNow.AddMonths(-2).ToString("yyyyMM")
        : _settings.ApiVersion;

    public string BuildAuthorizeUrl(string clientId, string scope, string redirectUri, string state)
    {
        var query = $"response_type=code" +
            $"&client_id={Uri.EscapeDataString(clientId)}" +
            $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
            $"&scope={Uri.EscapeDataString(scope)}" +
            $"&state={Uri.EscapeDataString(state)}";
        return $"https://www.linkedin.com/oauth/v2/authorization?{query}";
    }

    public Task<LinkedInTokenResult> ExchangeCodeAsync(string clientId, string clientSecret, string code, string redirectUri, CancellationToken ct = default) =>
        PostTokenRequestAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret,
            ["redirect_uri"] = redirectUri
        }, ct);

    public Task<LinkedInTokenResult> RefreshTokenAsync(string clientId, string clientSecret, string refreshToken, CancellationToken ct = default) =>
        PostTokenRequestAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret
        }, ct);

    private async Task<LinkedInTokenResult> PostTokenRequestAsync(Dictionary<string, string> form, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.PostAsync(
            "https://www.linkedin.com/oauth/v2/accessToken",
            new FormUrlEncodedContent(form), ct);

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("LinkedIn token request failed with {StatusCode}: {Body}", (int)response.StatusCode, body);
            throw new LinkedInApiException($"LinkedIn token request failed with status {(int)response.StatusCode}.");
        }

        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        var now = DateTimeOffset.UtcNow;

        var accessToken = root.GetProperty("access_token").GetString()!;
        var expiresIn = root.GetProperty("expires_in").GetInt64();
        var refreshToken = root.TryGetProperty("refresh_token", out var rt) ? rt.GetString() : null;
        DateTimeOffset? refreshExpiresAt = root.TryGetProperty("refresh_token_expires_in", out var rtExp)
            ? now.AddSeconds(rtExp.GetInt64())
            : null;
        var scope = root.TryGetProperty("scope", out var sc) ? sc.GetString() ?? string.Empty : string.Empty;

        return new LinkedInTokenResult(accessToken, now.AddSeconds(expiresIn), refreshToken, refreshExpiresAt, scope);
    }

    public async Task<LinkedInUserInfo> GetUserInfoAsync(string accessToken, CancellationToken ct = default)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.linkedin.com/v2/userinfo");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await client.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("LinkedIn userinfo request failed with {StatusCode}: {Body}", (int)response.StatusCode, body);
            throw new LinkedInApiException($"LinkedIn userinfo request failed with status {(int)response.StatusCode}.");
        }

        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        var sub = root.GetProperty("sub").GetString()!;
        var name = root.TryGetProperty("name", out var n) ? n.GetString() ?? "LinkedIn Member" : "LinkedIn Member";
        return new LinkedInUserInfo(sub, name);
    }

    public async Task<LinkedInImageUploadTarget> InitializeImageUploadAsync(string accessToken, string authorUrn, CancellationToken ct = default)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.linkedin.com/rest/images?action=initializeUpload");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Add("X-Restli-Protocol-Version", "2.0.0");
        request.Headers.Add("LinkedIn-Version", EffectiveApiVersion);
        request.Content = JsonContent.Create(new { initializeUploadRequest = new { owner = authorUrn } });

        using var response = await client.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("LinkedIn initializeUpload failed with {StatusCode}: {Body}", (int)response.StatusCode, body);
            throw new LinkedInApiException($"LinkedIn image upload initialization failed with status {(int)response.StatusCode}.");
        }

        using var json = JsonDocument.Parse(body);
        var value = json.RootElement.GetProperty("value");
        return new LinkedInImageUploadTarget(
            value.GetProperty("uploadUrl").GetString()!,
            value.GetProperty("image").GetString()!);
    }

    public async Task UploadImageBinaryAsync(string uploadUrl, string accessToken, byte[] imageBytes, CancellationToken ct = default)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Put, uploadUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = new ByteArrayContent(imageBytes);

        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            _logger.LogError("LinkedIn image binary upload failed with {StatusCode}: {Body}", (int)response.StatusCode, body);
            throw new LinkedInApiException($"LinkedIn image binary upload failed with status {(int)response.StatusCode}.");
        }
    }

    public async Task<string> CreatePostAsync(string accessToken, LinkedInCreatePostPayload payload, CancellationToken ct = default)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.linkedin.com/rest/posts");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Add("X-Restli-Protocol-Version", "2.0.0");
        request.Headers.Add("LinkedIn-Version", EffectiveApiVersion);

        object? content = payload.ImageUrn is not null
            ? new { media = new { id = payload.ImageUrn } }
            : payload.ArticleUrl is not null
                ? new { article = new { source = payload.ArticleUrl } }
                : null;

        var body = new Dictionary<string, object?>
        {
            ["author"] = payload.AuthorUrn,
            ["commentary"] = payload.Commentary,
            ["visibility"] = "PUBLIC",
            ["distribution"] = new
            {
                feedDistribution = "MAIN_FEED",
                targetEntities = Array.Empty<object>(),
                thirdPartyDistributionChannels = Array.Empty<object>()
            },
            ["lifecycleState"] = "PUBLISHED",
            ["isReshareDisabledByAuthor"] = false
        };
        if (content is not null) body["content"] = content;

        request.Content = JsonContent.Create(body);

        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var responseBody = await response.Content.ReadAsStringAsync(ct);
            _logger.LogError("LinkedIn create post failed with {StatusCode}: {Body}", (int)response.StatusCode, responseBody);
            throw new LinkedInApiException($"LinkedIn create post failed with status {(int)response.StatusCode}.");
        }

        return response.Headers.TryGetValues("x-restli-id", out var values)
            ? values.First()
            : throw new LinkedInApiException("LinkedIn create post response is missing the x-restli-id header.");
    }

    public async Task DeletePostAsync(string accessToken, string postUrn, CancellationToken ct = default)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"https://api.linkedin.com/rest/posts/{Uri.EscapeDataString(postUrn)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Add("X-Restli-Protocol-Version", "2.0.0");
        request.Headers.Add("X-RestLi-Method", "DELETE");
        request.Headers.Add("LinkedIn-Version", EffectiveApiVersion);

        using var response = await client.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            _logger.LogInformation(
                "LinkedIn post {PostUrn} was already gone (404) when attempting to delete it — likely removed directly on LinkedIn. Treating as deleted.",
                postUrn);
            return;
        }

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            _logger.LogError("LinkedIn delete post failed with {StatusCode}: {Body}", (int)response.StatusCode, body);
            throw new LinkedInApiException($"LinkedIn delete post failed with status {(int)response.StatusCode}.");
        }
    }
}
