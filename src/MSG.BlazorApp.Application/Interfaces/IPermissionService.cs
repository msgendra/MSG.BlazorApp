using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Permissions;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IPermissionService
{
    Task<ServiceResult<List<FeaturePermissionDto>>> GetRolePermissionsAsync(
        string roleId, CancellationToken ct = default);

    Task<ServiceResult> SaveRolePermissionsAsync(
        SaveRolePermissionsRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<string>> GetPermissionClaimValuesAsync(
        IList<string> roleNames, CancellationToken ct = default);
}
