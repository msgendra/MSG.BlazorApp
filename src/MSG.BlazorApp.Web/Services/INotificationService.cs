namespace MSG.BlazorApp.Web.Services;

public interface INotificationService
{
    void ShowSuccess(string message);
    void ShowError(string message);
    void ShowWarning(string message);
    void ShowInfo(string message);

    // Shows each error individually; falls back to fallback if the list is empty.
    void ShowErrors(IEnumerable<string> errors, string? fallback = null);
}
