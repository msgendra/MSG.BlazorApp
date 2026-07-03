using System.Net;
using System.Net.Http.Headers;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Api.Controllers;
using MSG.BlazorApp.Api.Extensions;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Api.Settings;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Tests.Api;

public class MeEndpointTests : IAsyncLifetime
{
    private static readonly Dictionary<string, string?> TestConfig = new()
    {
        ["Jwt:Issuer"] = "test-issuer",
        ["Jwt:Audience"] = "test-audience",
        ["Jwt:SigningKey"] = "this-is-a-test-signing-key-with-at-least-32-bytes",
        ["Jwt:AccessTokenExpiryMinutes"] = "60"
    };

    private IHost _host = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _host = await new HostBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(TestConfig));
                webBuilder.ConfigureServices((context, services) =>
                {
                    services.AddApiServices(context.Configuration);
                    services.AddControllers().AddApplicationPart(typeof(MeController).Assembly);
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints => endpoints.MapControllers());
                });
            })
            .StartAsync();

        _client = _host.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _host.StopAsync();
        _host.Dispose();
    }

    [Fact]
    public async Task Get_ReturnsUnauthorized_WhenNoTokenProvided()
    {
        var response = await _client.GetAsync("/api/me");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_ReturnsOk_WhenValidTokenProvided()
    {
        var tokenService = new JwtTokenService(Options.Create(new JwtSettings
        {
            Issuer = "test-issuer",
            Audience = "test-audience",
            SigningKey = "this-is-a-test-signing-key-with-at-least-32-bytes",
            AccessTokenExpiryMinutes = 60
        }));
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com" };
        var (accessToken, _) = tokenService.GenerateToken(user, new[] { "Admin" }, Array.Empty<string>());

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var response = await _client.GetAsync("/api/me");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
