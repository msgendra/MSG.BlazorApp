using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Api.Controllers.Features.ItemCategories;
using MSG.BlazorApp.Api.Extensions;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Api.Settings;
using MSG.BlazorApp.Application.Extensions;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Authorization;

namespace MSG.BlazorApp.Tests.Features.ItemCategories;

public class ItemCategoriesValidationTests : IAsyncLifetime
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
                    services.AddApplicationServices();
                    services.AddLocalization();
                    services.AddApiServices(context.Configuration);
                    services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
                    services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
                    services.AddSingleton(new Mock<IItemCategoryService>().Object);
                    services.AddControllers().AddApplicationPart(typeof(ItemCategoriesController).Assembly);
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
    public async Task Create_ReturnsBadRequest_WhenNameIsEmpty()
    {
        var tokenService = new JwtTokenService(Options.Create(new JwtSettings
        {
            Issuer = "test-issuer",
            Audience = "test-audience",
            SigningKey = "this-is-a-test-signing-key-with-at-least-32-bytes",
            AccessTokenExpiryMinutes = 60
        }));
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com" };
        var (accessToken, _) = tokenService.GenerateToken(
            user, new[] { "Admin" }, new[] { "ItemCategories.Add" });

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var response = await _client.PostAsJsonAsync(
            "/api/item-categories", new CreateItemCategoryRequest { Name = "" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
