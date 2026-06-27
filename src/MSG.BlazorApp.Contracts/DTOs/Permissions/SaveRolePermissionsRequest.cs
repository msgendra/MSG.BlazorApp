namespace MSG.BlazorApp.Contracts.Permissions;

public record SaveRolePermissionsRequest(
    string RoleId,
    List<FeaturePermissionDto> Permissions
);
