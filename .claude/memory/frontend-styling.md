# Frontend Styling Rules (MudBlazor 9.x)

## MudBlazor Providers — Placement Rules
Provider placement depends on whether the layout is **stateful** (interactive circuit) or **stateless** (SSR shell).

**Stateful layout** (`AdminLayout` — has `@code` with `_drawerOpen`): Blazor renders it in the interactive circuit, so providers placed here share the same DI scope as all admin pages. Keep all four providers in the layout:
```razor
<MudThemeProvider />
<MudPopoverProvider />
<MudDialogProvider />
<MudSnackbarProvider />
```

**Prerendering is disabled globally** — `App.razor` sets `<Routes @rendermode="new InteractiveServerRenderMode(prerender: false)" />`. This means the entire app (admin and auth pages alike) skips the SSR pre-render pass. AdminLayout's `MudPopoverProvider` initializes once in the interactive circuit scope; all pages share that scope. No per-page provider exceptions are needed.

**Never add a second `<MudPopoverProvider />`** to any page — it creates a duplicate SectionOutlet subscriber and throws `InvalidOperationException`.

**Stateless layout** (`AuthLayout` — no `@code`): Blazor renders it as a pure SSR shell. Its providers subscribe to the request-scoped DI instance, not the interactive circuit scope. Any `ISnackbar` call from an interactive page will target a *different* instance → snackbar silently does nothing.

Fix: `AuthLayout` keeps only `<MudThemeProvider />`. Each interactive auth page that needs snackbar adds `<MudSnackbarProvider />` at the top of its own markup:
```razor
{{!-- Login.razor / Register.razor / ResetPassword.razor --}}
<MudSnackbarProvider />
<MudPaper ...>...</MudPaper>
```

Do **not** add `MudPopoverProvider`, `MudDialogProvider`, or `MudSnackbarProvider` to `AuthLayout` — they will not reach interactive components.

## Layout Types
| Layout | File | When to use |
|---|---|---|
| `AdminLayout` | `Components/Layout/AdminLayout.razor` | All authenticated admin pages |
| `AuthLayout` | `Components/Layout/AuthLayout.razor` | Login, Register, ForgotPassword, ResetPassword |

Override the default layout per page with `@layout AuthLayout`. Never set a global layout in `Routes.razor`.

## AdminLayout Structure
```razor
<MudLayout>
    <MudAppBar Elevation="1" Color="Color.Primary">
        <MudIconButton Icon="@Icons.Material.Filled.Menu" Color="Color.Inherit" Edge="Edge.Start" OnClick="DrawerToggle" />
        <MudSpacer />
        <UserAvatar />
    </MudAppBar>
    <MudDrawer @bind-Open="_drawerOpen" Variant="DrawerVariant.Responsive" Elevation="2" ClipMode="DrawerClipMode.Always">
        <NavMenu />
    </MudDrawer>
    <MudMainContent>
        <MudContainer MaxWidth="MaxWidth.ExtraLarge" Class="mt-4 mb-4">
            @Body
        </MudContainer>
    </MudMainContent>
</MudLayout>
```
- Drawer variant: `DrawerVariant.Responsive` — collapses on mobile automatically.
- Max content width: `MaxWidth.ExtraLarge`.

## AuthLayout Structure
Centered card layout, no AppBar or Drawer:
```razor
<MudContainer MaxWidth="MaxWidth.Small" Class="d-flex flex-column align-center justify-center" Style="min-height: 100vh;">
    @Body
</MudContainer>
```
Auth pages wrap content in `<MudPaper Class="pa-8 ma-4" Elevation="3" Style="min-width: 360px;">`.

## Render Mode
Per-page only — never global:
```razor
@rendermode @(new InteractiveServerRenderMode())
```
The shorthand `InteractiveServer` may not resolve in this project — always use the constructor form.
Dialog components (`UserCreateDialog`, `UserEditDialog`) have **no** `@rendermode` — they inherit from the hosting page.

## Razor File Structure
Every Razor component with any logic must be split into two files:
- `MyPage.razor` — page/layout directives (`@page`, `@rendermode`, `@layout`, `@attribute`) and HTML markup only. No `@inject`. No `@code`.
- `MyPage.razor.cs` — `partial class` with `[Inject]` properties, fields, lifecycle methods, and event handlers.

See the code-behind pattern section in `dotnet-architecture.md` for namespace and `using` rules.

## Forms & Validation
Use `EditForm` + `FluentValidationValidator` (from Blazored.FluentValidation), **not** `MudForm`:
```razor
<EditForm Model="_model" OnValidSubmit="HandleSubmit">
    <FluentValidationValidator />
    <MudTextField @bind-Value="_model.Email" For="@(() => _model.Email)" ... />
    <MudButton ButtonType="ButtonType.Submit" ...>Submit</MudButton>
</EditForm>
```
- Always include `For="@(() => _model.Property)"` on every `MudTextField` to wire field-level validation messages.
- Use `OnValidSubmit` — never `OnSubmit` (bypasses validation).

## MudBlazor 9.x API Changes
| Old (pre-9) | Current (9.x) |
|---|---|
| `ShowMessageBox(...)` | `ShowMessageBoxAsync(...)` |
| `DisableGutters="true"` on `MudToolBar` | `Gutters="false"` |
| `MudDialogInstance` (CascadingParameter) | `IMudDialogInstance` |
| `@rendermode InteractiveServer` | `@rendermode @(new InteractiveServerRenderMode())` |

## Dialogs
```razor
[CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

// Close with result
MudDialog.Close(DialogResult.Ok(true));

// Cancel
MudDialog.Cancel();
```
Open a typed dialog from a page:
```csharp
var parameters = new DialogParameters<UserEditDialog> { { x => x.UserId, user.Id } };
var dialog = await DialogService.ShowAsync<UserEditDialog>("Edit User", parameters);
var result = await dialog.Result;
if (result is { Canceled: false }) await Reload();
```

## Snackbar Feedback
Use `INotificationService` (project wrapper around `ISnackbar`) — never inject `ISnackbar` directly:
```csharp
[Inject] private INotificationService Notification { get; set; } = default!;

// In handlers:
Notification.ShowSuccess(result.Message ?? "User created.");
Notification.ShowError(result.Message ?? "Operation failed.");
Notification.ShowErrors(result.Errors, result.Message ?? "Validation failed.");
```
Show individual errors from `result.Errors` when available; fall back to `result.Message` only if the list is empty.

## Loading States
Always reset loading flags in `try/finally` to prevent permanently locked buttons:
```csharp
_loading = true;
try
{
    var result = await Service.DoSomethingAsync(model);
    // handle result
}
finally
{
    _loading = false;
}
```

## Date Pickers

**All date pickers must use `DatePickerHelper.Format` and `CultureInfo.CurrentUICulture`** — never hardcode a format string.

### Utility class
`src/MSG.BlazorApp.Web/Helpers/DatePickerHelper.cs` — centralizes locale-aware format:
```csharp
public static class DatePickerHelper
{
    public static string Format =>
        Regex.Replace(
            Regex.Replace(
                CultureInfo.CurrentUICulture.DateTimeFormat.ShortDatePattern,
                @"(?<!d)d(?!d)", "dd"),
            @"(?<!M)M(?!M)", "MM");
}
```
Registered globally via `_Imports.razor`: `@using MSG.BlazorApp.Web.Helpers` and `@using System.Globalization`.

### MudDatePicker standard props
```razor
<MudDatePicker
    Culture="@CultureInfo.CurrentUICulture"
    DateFormat="@DatePickerHelper.Format"
    ShowToolbar="false" />
```

### MudDateRangePicker standard props
```razor
<MudDateRangePicker
    DateRange="_dateRange"
    DateRangeChanged="OnDateRangeChanged"
    Culture="@CultureInfo.CurrentUICulture"
    DateFormat="@DatePickerHelper.Format"
    Clearable="true"
    ShowToolbar="false"
    DisplayMonths="2" />
```
`_dateRange` must be initialized to `new DateRange(null, null)` — never left as `null`.

### MudDateRangePicker clear guard
`DateRangeChanged` fires with `null` (not `new DateRange(null, null)`) when the user clicks "Remove date range". Always guard:
```csharp
private async Task OnDateRangeChanged(DateRange range)
{
    _dateRange = range ?? new DateRange(null, null);
    await _table.ReloadServerData();
}
```

## Tables (Server-Side)
For server-side paginated tables with `MudTable.ServerData`, see `OperationCanceledException` handling in `dotnet-architecture.md`.

## Tables (Client-Side)
```razor
<MudTable Items="_items" Filter="FilterFunc" Dense="true" Hover="true" Loading="_loading">
    <HeaderContent>...</HeaderContent>
    <RowTemplate>...</RowTemplate>
</MudTable>
```
Client-side filter function:
```csharp
private bool FilterFunc(UserDto u) =>
    string.IsNullOrWhiteSpace(_search) ||
    (u.FullName?.Contains(_search, StringComparison.OrdinalIgnoreCase) == true) ||
    (u.Email?.Contains(_search, StringComparison.OrdinalIgnoreCase) == true);
```
Always use null-safe `?.Contains(...) == true` — DTO string fields may be null.

## Navigation
- Post-login redirect: `Navigation.NavigateTo(returnUrl ?? "/dashboard", forceLoad: true)` — `forceLoad: true` forces the server to issue a new auth cookie.
- Logout: `Navigation.NavigateTo("/logout", forceLoad: true)` — full reload clears server-side auth state.
- Redirect to login (unauthorized): `Navigation.NavigateTo($"/login?returnUrl=...", forceLoad: false)` — client-side navigation is sufficient here.

## Avatar
`ApplicationUser.Avatar` is stored as `string?` (a URL or file path), never as `byte[]`. Display the first letter of the user's name as a fallback when `Avatar` is null:
```razor
<MudAvatar Color="Color.Primary">
    @(user.FullName?.Substring(0, 1).ToUpper() ?? "?")
</MudAvatar>
```

## Icons
Use `Icons.Material.Filled.*` consistently. Do not mix Outlined and Filled within the same component.
