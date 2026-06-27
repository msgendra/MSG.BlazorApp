using Microsoft.AspNetCore.Identity;

namespace MSG.BlazorApp.Domain.Entities;

public class ApplicationRole : IdentityRole
{
    public ApplicationRole() { }
    public ApplicationRole(string roleName) : base(roleName) { }
    public string? Description { get; set; }
    public ICollection<FeaturePermission> FeaturePermissions { get; set; } = [];
}
