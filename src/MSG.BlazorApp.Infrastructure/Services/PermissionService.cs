using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class PermissionService : IPermissionService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<PermissionService> _logger;

    public PermissionService(IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, ILogger<PermissionService> logger)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<ServiceResult<List<FeaturePermissionDto>>> GetRolePermissionsAsync(
        string roleId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var existing = await db.FeaturePermissions
                .AsNoTracking()
                .Where(fp => fp.RoleId == roleId)
                .ToDictionaryAsync(fp => fp.Feature, ct);

            var result = AppFeatures.All
                .Select(feature => existing.TryGetValue(feature, out var fp)
                    ? new FeaturePermissionDto(feature, fp.CanView, fp.CanAdd, fp.CanEdit, fp.CanDelete)
                    : new FeaturePermissionDto(feature, false, false, false, false))
                .ToList();

            return ServiceResult<List<FeaturePermissionDto>>.Ok(result);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<List<FeaturePermissionDto>>(_logger, ex, nameof(GetRolePermissionsAsync)); }
    }

    public async Task<ServiceResult> SaveRolePermissionsAsync(
        SaveRolePermissionsRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.IsAdmin)
            return ServiceResult.Fail("Access denied.");

        var invalidFeatures = request.Permissions
            .Select(p => p.Feature)
            .Except(AppFeatures.All)
            .ToList();

        if (invalidFeatures.Count > 0)
            return ServiceResult.Fail($"Unknown features: {string.Join(", ", invalidFeatures)}");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);

                var existing = await db.FeaturePermissions
                    .Where(fp => fp.RoleId == request.RoleId)
                    .ToListAsync(ct);
                db.FeaturePermissions.RemoveRange(existing);

                db.FeaturePermissions.AddRange(request.Permissions.Select(p => new FeaturePermission
                {
                    RoleId    = request.RoleId,
                    Feature   = p.Feature,
                    CanView   = p.CanView,
                    CanAdd    = p.CanAdd,
                    CanEdit   = p.CanEdit,
                    CanDelete = p.CanDelete
                }));

                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            });
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(SaveRolePermissionsAsync)); }
    }

    public async Task<IReadOnlyList<string>> GetPermissionClaimValuesAsync(
        IList<string> roleNames, CancellationToken ct = default)
    {
        if (roleNames.Any(r => r.Equals("Admin", StringComparison.OrdinalIgnoreCase)))
        {
            return AppFeatures.All
                .SelectMany(feature => AppFeatures.Actions.All
                    .Select(action => AppFeatures.Permission(feature, action)))
                .ToList();
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var roleIds = await db.Roles
            .Where(r => roleNames.Contains(r.Name!))
            .Select(r => r.Id)
            .ToListAsync(ct);

        var permissions = await db.FeaturePermissions
            .AsNoTracking()
            .Where(fp => roleIds.Contains(fp.RoleId))
            .ToListAsync(ct);

        var granted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var fp in permissions)
        {
            if (fp.CanView)   granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.View));
            if (fp.CanAdd)    granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.Add));
            if (fp.CanEdit)   granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.Edit));
            if (fp.CanDelete) granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.Delete));
        }

        return granted.ToList();
    }
}
