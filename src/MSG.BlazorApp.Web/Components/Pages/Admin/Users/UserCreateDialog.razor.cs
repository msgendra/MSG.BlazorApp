using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Users;

public partial class UserCreateDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Inject] private IUserService UserService { get; set; } = default!;
    [Inject] private IRoleService RoleService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly CreateUserRequest _model = new();
    private List<string> _roles = [];
    private bool _loading;

    protected override async Task OnInitializedAsync()
    {
        var result = await RoleService.GetAllRoleNamesAsync();
        _roles = result.Data ?? ["Admin", "Manager", "User"];
    }

    private async Task HandleCreate()
    {
        _loading = true;
        try
        {
            var result = await UserService.CreateUserAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(result.Message ?? "User created.");
                MudDialog.Close(DialogResult.Ok(true));
            }
            else
            {
                Notification.ShowErrors(result.Errors, result.Message ?? "Failed.");
            }
        }
        finally
        {
            _loading = false;
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
