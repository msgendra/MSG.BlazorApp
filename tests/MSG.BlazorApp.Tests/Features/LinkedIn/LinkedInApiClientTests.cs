using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Tests.Features.LinkedIn;

public class LinkedInApiClientTests
{
    private static LinkedInApiClient CreateSut(HttpResponseMessage response, Action<HttpRequestMessage>? onRequest = null, string apiVersion = "202507")
    {
        var handler = new StubHttpMessageHandler(response, onRequest);
        var factory = new FakeHttpClientFactory(handler);
        var settings = Options.Create(new LinkedInSettings
        {
            ClientId = "client-id",
            ClientSecret = "client-secret",
            RedirectUri = "https://localhost:5001/linkedin/callback",
            ApiVersion = apiVersion
        });
        return new LinkedInApiClient(factory, settings, NullLogger<LinkedInApiClient>.Instance);
    }

    [Fact]
    public async Task CreatePostAsync_ApiVersionUnconfigured_FallsBackToTwoMonthsAgo()
    {
        HttpRequestMessage? capturedRequest = null;
        var response = new HttpResponseMessage(HttpStatusCode.Created);
        response.Headers.Add("x-restli-id", "urn:li:share:999");

        var sut = CreateSut(response, request => capturedRequest = request, apiVersion: "");

        var payload = new LinkedInCreatePostPayload("urn:li:person:abc123", "Hello LinkedIn", null, null);
        await sut.CreatePostAsync("access-token", payload);

        var expectedVersion = DateTimeOffset.UtcNow.AddMonths(-2).ToString("yyyyMM");
        capturedRequest!.Headers.GetValues("LinkedIn-Version").Should().ContainSingle().Which.Should().Be(expectedVersion);
    }

    [Fact]
    public void BuildAuthorizeUrl_IncludesClientIdScopeAndState()
    {
        var sut = CreateSut(new HttpResponseMessage(HttpStatusCode.OK));

        var url = sut.BuildAuthorizeUrl("openid profile w_member_social", "https://localhost:5001/linkedin/callback", "state-value");

        url.Should().StartWith("https://www.linkedin.com/oauth/v2/authorization?");
        url.Should().Contain("client_id=client-id");
        url.Should().Contain("state=state-value");
        url.Should().Contain(Uri.EscapeDataString("openid profile w_member_social"));
    }

    [Fact]
    public async Task ExchangeCodeAsync_ParsesTokenResponse()
    {
        var json = """
        {
          "access_token": "access-token-value",
          "expires_in": 5184000,
          "refresh_token": "refresh-token-value",
          "refresh_token_expires_in": 31536000,
          "scope": "openid profile w_member_social"
        }
        """;
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        var sut = CreateSut(response);

        var result = await sut.ExchangeCodeAsync("auth-code", "https://localhost:5001/linkedin/callback");

        result.AccessToken.Should().Be("access-token-value");
        result.RefreshToken.Should().Be("refresh-token-value");
        result.Scope.Should().Be("openid profile w_member_social");
    }

    [Fact]
    public async Task ExchangeCodeAsync_ThrowsOnNon2xx()
    {
        var response = new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("""{"error":"invalid_request"}""", Encoding.UTF8, "application/json")
        };
        var sut = CreateSut(response);

        var act = () => sut.ExchangeCodeAsync("bad-code", "https://localhost:5001/linkedin/callback");

        await act.Should().ThrowAsync<LinkedInApiException>();
    }

    [Fact]
    public async Task GetUserInfoAsync_ParsesSubAndName()
    {
        var json = """{"sub":"abc123","name":"Test Member"}""";
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        var sut = CreateSut(response);

        var result = await sut.GetUserInfoAsync("access-token");

        result.Sub.Should().Be("abc123");
        result.Name.Should().Be("Test Member");
    }

    [Fact]
    public async Task InitializeImageUploadAsync_ParsesUploadUrlAndImageUrn()
    {
        var json = """
        {
          "value": {
            "uploadUrlExpiresAt": 1650567510704,
            "uploadUrl": "https://www.linkedin.com/dms-uploads/example",
            "image": "urn:li:image:abc123"
          }
        }
        """;
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        var sut = CreateSut(response);

        var result = await sut.InitializeImageUploadAsync("access-token", "urn:li:person:abc123");

        result.UploadUrl.Should().Be("https://www.linkedin.com/dms-uploads/example");
        result.ImageUrn.Should().Be("urn:li:image:abc123");
    }

    [Fact]
    public async Task CreatePostAsync_SendsExpectedBodyAndReturnsUrnFromHeader()
    {
        HttpRequestMessage? capturedRequest = null;
        string? capturedBody = null;
        var response = new HttpResponseMessage(HttpStatusCode.Created);
        response.Headers.Add("x-restli-id", "urn:li:share:999");

        var sut = CreateSut(response, request =>
        {
            capturedRequest = request;
            capturedBody = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        });

        var payload = new LinkedInCreatePostPayload("urn:li:person:abc123", "Hello LinkedIn", null, null);
        var urn = await sut.CreatePostAsync("access-token", payload);

        urn.Should().Be("urn:li:share:999");
        capturedRequest!.RequestUri!.ToString().Should().Be("https://api.linkedin.com/rest/posts");
        capturedBody.Should().Contain("\"author\":\"urn:li:person:abc123\"");
        capturedBody.Should().Contain("\"commentary\":\"Hello LinkedIn\"");
    }

    [Fact]
    public async Task CreatePostAsync_ThrowsWhenHeaderMissing()
    {
        var sut = CreateSut(new HttpResponseMessage(HttpStatusCode.Created));
        var payload = new LinkedInCreatePostPayload("urn:li:person:abc123", "Hello", null, null);

        var act = () => sut.CreatePostAsync("access-token", payload);

        await act.Should().ThrowAsync<LinkedInApiException>();
    }

    [Fact]
    public async Task DeletePostAsync_SendsCorrectUrlAndHeaders()
    {
        HttpRequestMessage? capturedRequest = null;
        var response = new HttpResponseMessage(HttpStatusCode.NoContent);

        var sut = CreateSut(response, request => capturedRequest = request);

        await sut.DeletePostAsync("access-token", "urn:li:share:999");

        capturedRequest!.Method.Should().Be(HttpMethod.Delete);
        capturedRequest.RequestUri!.ToString().Should().Be($"https://api.linkedin.com/rest/posts/{Uri.EscapeDataString("urn:li:share:999")}");
        capturedRequest.Headers.Authorization!.Parameter.Should().Be("access-token");
        capturedRequest.Headers.GetValues("X-RestLi-Method").Should().ContainSingle().Which.Should().Be("DELETE");
        capturedRequest.Headers.GetValues("X-Restli-Protocol-Version").Should().ContainSingle().Which.Should().Be("2.0.0");
    }

    [Fact]
    public async Task DeletePostAsync_404NotFound_DoesNotThrow()
    {
        var response = new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("""{"code":"NOT_FOUND","message":"Could not find entity","status":404}""", Encoding.UTF8, "application/json")
        };
        var sut = CreateSut(response);

        var act = () => sut.DeletePostAsync("access-token", "urn:li:share:999");

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task DeletePostAsync_ThrowsOnNon2xx()
    {
        var response = new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("""{"message":"Not authorized to delete this post"}""", Encoding.UTF8, "application/json")
        };
        var sut = CreateSut(response);

        var act = () => sut.DeletePostAsync("access-token", "urn:li:share:999");

        await act.Should().ThrowAsync<LinkedInApiException>();
    }

    private sealed class FakeHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpMessageHandler _handler;
        public FakeHttpClientFactory(HttpMessageHandler handler) => _handler = handler;
        public HttpClient CreateClient(string name) => new(_handler);
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpResponseMessage _response;
        private readonly Action<HttpRequestMessage>? _onRequest;

        public StubHttpMessageHandler(HttpResponseMessage response, Action<HttpRequestMessage>? onRequest = null)
        {
            _response = response;
            _onRequest = onRequest;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            _onRequest?.Invoke(request);
            return Task.FromResult(_response);
        }
    }
}
