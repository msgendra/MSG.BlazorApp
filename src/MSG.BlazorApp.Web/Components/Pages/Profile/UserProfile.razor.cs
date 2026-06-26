using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Profile;

public partial class UserProfile
{
    [Inject] private IProfileService ProfileService { get; set; } = default!;
    [Inject] private ICurrentUserService CurrentUser { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private UserSessionState SessionState { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private ProfileDto? _profile;
    private bool _loadError;
    private bool _savingProfile;
    private bool _savingPassword;
    private bool _savingSettings;
    private IBrowserFile? _pendingAvatar;

    private readonly UpdateProfileRequest _profileModel = new();
    private readonly ChangePasswordRequest _passwordModel = new();
    private readonly UpdateSettingsRequest _settingsModel = new();

    private DateTime? _birthDate
    {
        get => _profileModel.BirthDate.HasValue
            ? _profileModel.BirthDate.Value.ToDateTime(TimeOnly.MinValue)
            : null;
        set => _profileModel.BirthDate = value.HasValue
            ? DateOnly.FromDateTime(value.Value)
            : null;
    }

    protected override async Task OnInitializedAsync()
    {
        var userId = CurrentUser.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            _loadError = true;
            return;
        }

        var result = await ProfileService.GetProfileAsync(userId);
        if (!result.Success || result.Data is null)
        {
            _loadError = true;
            return;
        }

        _profile = result.Data;
        _profileModel.FirstName = _profile.FirstName ?? string.Empty;
        _profileModel.LastName = _profile.LastName ?? string.Empty;
        _profileModel.PhoneNumber = _profile.PhoneNumber;
        _profileModel.BirthDate = _profile.BirthDate;
        _profileModel.Address = _profile.Address;
        _profileModel.ZipCode = _profile.ZipCode;
        _profileModel.Country = _profile.Country;

        if (_profile.Settings is not null)
        {
            _settingsModel.Theme            = _profile.Settings.Theme;
            _settingsModel.IsDarkMode       = _profile.Settings.IsDarkMode;
            _settingsModel.SnackbarPosition = _profile.Settings.SnackbarPosition;
            _settingsModel.FontFamily       = _profile.Settings.FontFamily;
            _settingsModel.CultureCode      = _profile.Settings.CultureCode;
        }
    }

    private void OnAvatarFileSelected(IBrowserFile file) => _pendingAvatar = file;

    private async Task HandleUpdateProfile()
    {
        _savingProfile = true;
        try
        {
            var userId = CurrentUser.UserId!;

            if (_pendingAvatar is not null)
            {
                using var stream = _pendingAvatar.OpenReadStream(maxAllowedSize: 2L * 1024 * 1024);
                var avatarResult = await ProfileService.UpdateAvatarAsync(
                    userId, stream, _pendingAvatar.Name, _pendingAvatar.ContentType);

                if (!avatarResult.Success)
                {
                    Notification.ShowError(avatarResult.Message ?? "Failed to upload avatar.");
                    return;
                }

                _pendingAvatar = null;
                SessionState.ApplyAvatar(avatarResult.Data);
            }

            var result = await ProfileService.UpdateProfileAsync(userId, _profileModel);
            if (result.Success)
                Notification.ShowSuccess(result.Message ?? "Profile updated.");
            else
                Notification.ShowErrors(result.Errors, result.Message ?? "Failed to update profile.");
        }
        catch (Exception)
        {
            Notification.ShowError("An unexpected error occurred. Please try again.");
        }
        finally
        {
            _savingProfile = false;
        }
    }

    private async Task HandleChangePassword()
    {
        _savingPassword = true;
        try
        {
            var result = await ProfileService.ChangePasswordAsync(CurrentUser.UserId!, _passwordModel);
            if (result.Success)
            {
                Notification.ShowSuccess(result.Message ?? "Password changed.");
                _passwordModel.CurrentPassword = string.Empty;
                _passwordModel.NewPassword = string.Empty;
                _passwordModel.ConfirmNewPassword = string.Empty;
            }
            else
            {
                Notification.ShowErrors(result.Errors, result.Message ?? "Failed to change password.");
            }
        }
        catch (Exception)
        {
            Notification.ShowError("An unexpected error occurred. Please try again.");
        }
        finally
        {
            _savingPassword = false;
        }
    }

    private async Task HandleSaveSettings()
    {
        _savingSettings = true;
        try
        {
            var result = await ProfileService.UpdateSettingsAsync(CurrentUser.UserId!, _settingsModel);
            if (result.Success)
            {
                Notification.ShowSuccess(result.Message ?? "Settings saved.");
                SessionState.ApplySettings(new UserSettingsDto
                {
                    Theme            = _settingsModel.Theme,
                    IsDarkMode       = _settingsModel.IsDarkMode,
                    SnackbarPosition = _settingsModel.SnackbarPosition,
                    FontFamily       = _settingsModel.FontFamily,
                    CultureCode      = _settingsModel.CultureCode
                });

                await JS.InvokeVoidAsync("blazorCulture.set", _settingsModel.CultureCode);
                Navigation.NavigateTo(Navigation.Uri, forceLoad: true);
            }
            else
            {
                Notification.ShowErrors(result.Errors, result.Message ?? "Failed to update settings.");
            }
        }
        catch (Exception)
        {
            Notification.ShowError("An unexpected error occurred. Please try again.");
        }
        finally
        {
            _savingSettings = false;
        }
    }
}
