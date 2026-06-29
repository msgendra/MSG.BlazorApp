using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Web.Components.Shared;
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
    private MemoryStream? _pendingAvatarStream;
    private string? _pendingAvatarFileName;
    private string? _pendingAvatarContentType;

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

    private void OnAvatarFileReceived(AvatarFileData fileData)
    {
        _pendingAvatarStream = new MemoryStream(fileData.Data);
        _pendingAvatarFileName = fileData.FileName;
        _pendingAvatarContentType = fileData.ContentType;
    }

    private async Task HandleUpdateProfile()
    {
        _savingProfile = true;
        try
        {
            var userId = CurrentUser.UserId!;

            if (_pendingAvatarStream is not null)
            {
                var avatarResult = await ProfileService.UpdateAvatarAsync(
                    userId, _pendingAvatarStream, _pendingAvatarFileName ?? "avatar", _pendingAvatarContentType ?? "image/*");

                if (!avatarResult.Success)
                {
                    Notification.ShowError(L["Msg.AvatarUploadFailed"]);
                    return;
                }

                _pendingAvatarStream = null;
                _pendingAvatarFileName = null;
                _pendingAvatarContentType = null;
                SessionState.ApplyAvatar(avatarResult.Data);
            }

            var result = await ProfileService.UpdateProfileAsync(userId, _profileModel);
            if (result.Success)
                Notification.ShowSuccess(L["Msg.ProfileUpdated"]);
            else
                Notification.ShowErrors(result.Errors, L["Msg.ProfileUpdateFailed"]);
        }
        catch (Exception)
        {
            Notification.ShowError(L["Msg.UnexpectedError"]);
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
                Notification.ShowSuccess(L["Msg.PasswordChanged"]);
                _passwordModel.CurrentPassword = string.Empty;
                _passwordModel.NewPassword = string.Empty;
                _passwordModel.ConfirmNewPassword = string.Empty;
            }
            else
            {
                Notification.ShowErrors(result.Errors, L["Msg.PasswordChangeFailed"]);
            }
        }
        catch (Exception)
        {
            Notification.ShowError(L["Msg.UnexpectedError"]);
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
                Notification.ShowSuccess(L["Msg.SettingsSaved"]);
                SessionState.ApplySettings(new UserSettingsDto
                {
                    Theme            = _settingsModel.Theme,
                    IsDarkMode       = _settingsModel.IsDarkMode,
                    SnackbarPosition = _settingsModel.SnackbarPosition,
                    FontFamily       = _settingsModel.FontFamily,
                    CultureCode      = _settingsModel.CultureCode
                });

                await JS.InvokeVoidAsync("blazorCulture.set", _settingsModel.CultureCode);
                var returnUrl = Uri.EscapeDataString(Navigation.ToBaseRelativePath(Navigation.Uri));
                Navigation.NavigateTo($"/account/refresh-auth?returnUrl=/{returnUrl}", forceLoad: true);
            }
            else
            {
                Notification.ShowErrors(result.Errors, L["Msg.SettingsSaveFailed"]);
            }
        }
        catch (Exception)
        {
            Notification.ShowError(L["Msg.UnexpectedError"]);
        }
        finally
        {
            _savingSettings = false;
        }
    }
}
