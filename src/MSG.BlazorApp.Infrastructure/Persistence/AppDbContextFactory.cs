using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MSG.BlazorApp.Infrastructure.Persistence;

public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseNpgsql("Host=localhost;Port=5432;Database=MsgBlazorDb;Username=postgres;Password=yourpassword");

        var currentUserService = new DesignTimeCurrentUserService();
        return new AppDbContext(optionsBuilder.Options, currentUserService);
    }
}

internal class DesignTimeCurrentUserService : MSG.BlazorApp.Application.Interfaces.ICurrentUserService
{
    public string? UserId => null;
    public string? UserName => null;
    public bool IsAuthenticated => false;
    public bool IsAdmin => false;
    public bool HasPermission(string permission) => false;
    public IReadOnlyList<string> Roles => [];
}
