using Microsoft.AspNetCore.Components;
using MSG.BlazorApp.Application.Interfaces;

namespace MSG.BlazorApp.Web.Components.Pages.Admin;

public partial class Dashboard
{
    [Inject] private IUserService UserService { get; set; } = default!;

    private int _totalUsers;
    private int _activeUsers;
    private int _adminCount;
    private int _inactiveUsers;

    protected override async Task OnInitializedAsync()
    {
        var result = await UserService.GetAllUsersAsync();
        if (result.Success && result.Data is not null)
        {
            _totalUsers = result.Data.Count;
            _activeUsers = result.Data.Count(u => u.IsActive);
            _inactiveUsers = result.Data.Count(u => !u.IsActive);
            _adminCount = result.Data.Count(u => u.Roles.Contains("Admin"));
        }
    }
}
