using MudBlazor;

namespace MSG.BlazorApp.Web.Services;

public class NotificationService : INotificationService
{
    private readonly ISnackbar _snackbar;

    public NotificationService(ISnackbar snackbar) => _snackbar = snackbar;

    public void ShowSuccess(string message) => _snackbar.Add(message, Severity.Success);
    public void ShowError(string message) => _snackbar.Add(message, Severity.Error);
    public void ShowWarning(string message) => _snackbar.Add(message, Severity.Warning);
    public void ShowInfo(string message) => _snackbar.Add(message, Severity.Info);

    public void ShowErrors(IEnumerable<string> errors, string? fallback = null)
    {
        var list = errors.ToList();
        foreach (var error in list)
            _snackbar.Add(error, Severity.Error);
        if (list.Count == 0 && fallback is not null)
            _snackbar.Add(fallback, Severity.Error);
    }
}
