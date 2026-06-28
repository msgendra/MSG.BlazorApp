using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Roles;

public class UpdateRoleRequest
{
    public string Id { get; set; } = string.Empty;

    [Display(Name = "Roles.FieldName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Roles.FieldDescription")]
    public string? Description { get; set; }
}
