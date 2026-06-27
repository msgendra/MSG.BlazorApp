namespace MSG.BlazorApp.Contracts.Permissions;

public record FeaturePermissionDto(
    string Feature,
    bool CanView,
    bool CanAdd,
    bool CanEdit,
    bool CanDelete
);
