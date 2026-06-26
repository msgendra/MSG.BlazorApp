using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Tests.Helpers;

public static class MockHelpers
{
    public static Mock<UserManager<ApplicationUser>> CreateUserManager()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        var options = new Mock<IOptions<IdentityOptions>>();
        options.Setup(o => o.Value).Returns(new IdentityOptions());
        var passwordHasher = new Mock<IPasswordHasher<ApplicationUser>>();
        var userValidators = new List<IUserValidator<ApplicationUser>>();
        var passwordValidators = new List<IPasswordValidator<ApplicationUser>>();
        var keyNormalizer = new Mock<ILookupNormalizer>();
        keyNormalizer.Setup(n => n.NormalizeName(It.IsAny<string>())).Returns<string>(s => s?.ToUpperInvariant()!);
        keyNormalizer.Setup(n => n.NormalizeEmail(It.IsAny<string>())).Returns<string>(s => s?.ToUpperInvariant()!);
        var errors = new IdentityErrorDescriber();
        var services = new Mock<IServiceProvider>();
        var logger = new Mock<ILogger<UserManager<ApplicationUser>>>();

        return new Mock<UserManager<ApplicationUser>>(
            store.Object, options.Object, passwordHasher.Object,
            userValidators, passwordValidators, keyNormalizer.Object,
            errors, services.Object, logger.Object);
    }

    public static Mock<SignInManager<ApplicationUser>> CreateSignInManager(
        Mock<UserManager<ApplicationUser>> userManager)
    {
        var contextAccessor = new Mock<IHttpContextAccessor>();
        var claimsFactory = new Mock<IUserClaimsPrincipalFactory<ApplicationUser>>();
        var options = new Mock<IOptions<IdentityOptions>>();
        options.Setup(o => o.Value).Returns(new IdentityOptions());
        var logger = new Mock<ILogger<SignInManager<ApplicationUser>>>();
        var schemes = new Mock<IAuthenticationSchemeProvider>();
        var confirmation = new Mock<IUserConfirmation<ApplicationUser>>();

        return new Mock<SignInManager<ApplicationUser>>(
            userManager.Object, contextAccessor.Object, claimsFactory.Object,
            options.Object, logger.Object, schemes.Object, confirmation.Object);
    }

    public static Mock<RoleManager<ApplicationRole>> CreateRoleManager()
    {
        var store = new Mock<IRoleStore<ApplicationRole>>();
        var validators = new List<IRoleValidator<ApplicationRole>>();
        var keyNormalizer = new Mock<ILookupNormalizer>();
        var errors = new IdentityErrorDescriber();
        var logger = new Mock<ILogger<RoleManager<ApplicationRole>>>();

        return new Mock<RoleManager<ApplicationRole>>(
            store.Object, validators, keyNormalizer.Object, errors, logger.Object);
    }

    public static IStringLocalizer<MSG.BlazorApp.Contracts.Localization.SharedResource> CreateLocalizer()
    {
        var mock = new Mock<IStringLocalizer<MSG.BlazorApp.Contracts.Localization.SharedResource>>();
        mock.Setup(l => l[It.IsAny<string>()])
            .Returns((string key) => new LocalizedString(key, key));
        return mock.Object;
    }
}
