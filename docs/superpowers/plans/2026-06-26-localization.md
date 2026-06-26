# Localization Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add full Spanish/English UI localization to MSG.BlazorApp — all labels, validation messages, and page titles respond to the user's per-account language setting stored in `UserSettings`.

**Architecture:** Cookie + Middleware (Approach A). `UseRequestLocalization` reads a `.AspNetCore.Culture` cookie on every request and sets `CultureInfo.CurrentCulture`/`CurrentUICulture` for the circuit. Translations live in two `.resx` files embedded in the `Contracts` project and accessed everywhere via `IStringLocalizer<SharedResource>`. Language preference is stored as `CultureCode` in the existing `UserSettings` JSON column — no migration needed.

**Tech Stack:** .NET 10, Blazor Server, ASP.NET Core Localization middleware, `IStringLocalizer<SharedResource>`, FluentValidation 12.x (auto-translates built-in messages via `CultureInfo.CurrentUICulture`), MudBlazor 9.x, xUnit + Moq.

## Global Constraints

- Default culture: `"es"` (Spanish). Supported: `["es", "en-US"]`.
- All `.resx` files: Build Action = **Embedded Resource**. Location: `src/MSG.BlazorApp.Contracts/Localization/`.
- `AddLocalization()` — NO `ResourcesPath` argument (shared-resource class pattern is incompatible with it).
- `UseRequestLocalization` goes in `WebEndpointExtensions.MapWebEndpoints()` **before** `MapRazorComponents`.
- All validators receiving `IStringLocalizer<SharedResource>` are registered via DI (`AddValidatorsFromAssemblyContaining`) — constructor injection works automatically.
- Per-page `@rendermode @(new InteractiveServerRenderMode())` — never global.
- Code-behind files need explicit `using Microsoft.Extensions.Localization;` and `using MSG.BlazorApp.Contracts.Localization;` — `_Imports.razor` `@using` directives do not apply to `.razor.cs`.
- Build command: `dotnet build MSG.BlazorApp.slnx`
- Test command: `dotnet test MSG.BlazorApp.slnx`

---

## File Map

| Action | File |
|---|---|
| **Create** | `src/MSG.BlazorApp.Contracts/Localization/SupportedCultures.cs` |
| **Create** | `src/MSG.BlazorApp.Contracts/Localization/SharedResource.cs` |
| **Create** | `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx` |
| **Create** | `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx` |
| **Modify** | `src/MSG.BlazorApp.Contracts/MSG.BlazorApp.Contracts.csproj` |
| **Modify** | `src/MSG.BlazorApp.Contracts/Users/UserSettingsDto.cs` |
| **Modify** | `src/MSG.BlazorApp.Contracts/Users/UpdateSettingsRequest.cs` |
| **Modify** | `src/MSG.BlazorApp.Application/MSG.BlazorApp.Application.csproj` |
| **Modify** | `src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs` |
| **Modify** | `src/MSG.BlazorApp.Web/Extensions/WebEndpointExtensions.cs` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/App.razor` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/_Imports.razor` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Layout/AdminLayout.razor.cs` |
| **Modify** | `src/MSG.BlazorApp.Application/Validators/LoginRequestValidator.cs` |
| **Modify** | `src/MSG.BlazorApp.Application/Validators/ForgotPasswordRequestValidator.cs` |
| **Modify** | `src/MSG.BlazorApp.Application/Validators/RegisterRequestValidator.cs` |
| **Modify** | `src/MSG.BlazorApp.Application/Validators/CreateUserRequestValidator.cs` |
| **Modify** | `src/MSG.BlazorApp.Application/Validators/ChangePasswordRequestValidator.cs` |
| **Modify** | `src/MSG.BlazorApp.Application/Validators/ResetPasswordRequestValidator.cs` |
| **Modify** | `src/MSG.BlazorApp.Application/Validators/UpdateProfileRequestValidator.cs` |
| **Create** | `src/MSG.BlazorApp.Application/Validators/UpdateSettingsRequestValidator.cs` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Auth/Login.razor` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Auth/Login.razor.cs` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Auth/Register.razor` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Auth/Register.razor.cs` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Auth/ForgotPassword.razor` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Auth/ForgotPassword.razor.cs` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Auth/ResetPassword.razor` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Auth/ResetPassword.razor.cs` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Admin/Dashboard.razor` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Admin/Dashboard.razor.cs` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserList.razor` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserList.razor.cs` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserCreateDialog.razor` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserCreateDialog.razor.cs` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserEditDialog.razor` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserEditDialog.razor.cs` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor` |
| **Modify** | `src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor.cs` |
| **Modify** | `tests/MSG.BlazorApp.Tests/Helpers/MockHelpers.cs` |
| **Create** | `tests/MSG.BlazorApp.Tests/Validators/UpdateSettingsRequestValidatorTests.cs` |
| **Modify** | `tests/MSG.BlazorApp.Tests/Validators/RegisterRequestValidatorTests.cs` |
| **Modify** | `tests/MSG.BlazorApp.Tests/Validators/CreateUserRequestValidatorTests.cs` |
| **Modify** | `tests/MSG.BlazorApp.Tests/Validators/ChangePasswordRequestValidatorTests.cs` |
| **Modify** | `tests/MSG.BlazorApp.Tests/Validators/UpdateProfileRequestValidatorTests.cs` |

---

## Task 1: Foundation — SupportedCultures, UserSettings model extension, resource files

**Files:**
- Create: `src/MSG.BlazorApp.Contracts/Localization/SupportedCultures.cs`
- Create: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.cs`
- Create: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`
- Create: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`
- Modify: `src/MSG.BlazorApp.Contracts/MSG.BlazorApp.Contracts.csproj`
- Modify: `src/MSG.BlazorApp.Contracts/Users/UserSettingsDto.cs`
- Modify: `src/MSG.BlazorApp.Contracts/Users/UpdateSettingsRequest.cs`
- Create: `tests/MSG.BlazorApp.Tests/Localization/SupportedCulturesTests.cs`

**Interfaces:**
- Produces: `SupportedCultures.All` (`string[]`), `SupportedCultures.Default` (`string`), `UserSettingsDto.CultureCode` (`string`), `UpdateSettingsRequest.CultureCode` (`string`), `SharedResource` marker class

- [ ] **Step 1: Write failing tests**

```csharp
// tests/MSG.BlazorApp.Tests/Localization/SupportedCulturesTests.cs
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Tests.Localization;

public class SupportedCulturesTests
{
    [Fact]
    public void Default_Is_Spanish() =>
        Assert.Equal("es", SupportedCultures.Default);

    [Fact]
    public void All_Contains_Spanish() =>
        Assert.Contains("es", SupportedCultures.All);

    [Fact]
    public void All_Contains_English() =>
        Assert.Contains("en-US", SupportedCultures.All);

    [Fact]
    public void Default_Is_In_All() =>
        Assert.Contains(SupportedCultures.Default, SupportedCultures.All);

    [Fact]
    public void UserSettingsDto_DefaultCultureCode_IsSpanish() =>
        Assert.Equal("es", new MSG.BlazorApp.Contracts.Users.UserSettingsDto().CultureCode);

    [Fact]
    public void UpdateSettingsRequest_DefaultCultureCode_IsSpanish() =>
        Assert.Equal("es", new MSG.BlazorApp.Contracts.Users.UpdateSettingsRequest().CultureCode);

    [Fact]
    public void UserSettingsSerializer_RoundTrip_PreservesCultureCode()
    {
        var settings = new MSG.BlazorApp.Contracts.Users.UserSettingsDto { CultureCode = "en-US" };
        var json = MSG.BlazorApp.Contracts.Users.UserSettingsSerializer.Serialize(settings);
        var result = MSG.BlazorApp.Contracts.Users.UserSettingsSerializer.Deserialize(json);
        Assert.Equal("en-US", result.CultureCode);
    }

    [Fact]
    public void UserSettingsSerializer_OldJson_DefaultsCultureCode()
    {
        // JSON without CultureCode field — simulates existing stored settings
        const string oldJson = """{"Theme":"Indigo","IsDarkMode":false,"SnackbarPosition":"TopRight","FontFamily":"Roboto"}""";
        var result = MSG.BlazorApp.Contracts.Users.UserSettingsSerializer.Deserialize(oldJson);
        Assert.Equal("es", result.CultureCode);
    }
}
```

- [ ] **Step 2: Run tests — expect build failure** (SupportedCultures doesn't exist)

```
dotnet test MSG.BlazorApp.slnx
```

Expected: compilation error — `MSG.BlazorApp.Contracts.Localization` namespace not found.

- [ ] **Step 3: Create SupportedCultures.cs**

```csharp
// src/MSG.BlazorApp.Contracts/Localization/SupportedCultures.cs
namespace MSG.BlazorApp.Contracts.Localization;

public static class SupportedCultures
{
    public static readonly string[] All = ["es", "en-US"];
    public const string Default = "es";
}
```

- [ ] **Step 4: Create SharedResource.cs marker**

```csharp
// src/MSG.BlazorApp.Contracts/Localization/SharedResource.cs
namespace MSG.BlazorApp.Contracts.Localization;

public class SharedResource { }
```

- [ ] **Step 5: Add CultureCode to UserSettingsDto**

Replace the entire file content:
```csharp
// src/MSG.BlazorApp.Contracts/Users/UserSettingsDto.cs
namespace MSG.BlazorApp.Contracts.Users;

public record UserSettingsDto
{
    public ThemePreference Theme { get; init; } = ThemePreference.Indigo;
    public bool IsDarkMode { get; init; } = false;
    public SnackbarPosition SnackbarPosition { get; init; } = SnackbarPosition.TopRight;
    public FontFamily FontFamily { get; init; } = FontFamily.Roboto;
    public string CultureCode { get; init; } = Localization.SupportedCultures.Default;
}
```

- [ ] **Step 6: Add CultureCode to UpdateSettingsRequest**

Replace the entire file content:
```csharp
// src/MSG.BlazorApp.Contracts/Users/UpdateSettingsRequest.cs
namespace MSG.BlazorApp.Contracts.Users;

public class UpdateSettingsRequest
{
    public ThemePreference Theme { get; set; } = ThemePreference.Indigo;
    public bool IsDarkMode { get; set; } = false;
    public SnackbarPosition SnackbarPosition { get; set; } = SnackbarPosition.TopRight;
    public FontFamily FontFamily { get; set; } = FontFamily.Roboto;
    public string CultureCode { get; set; } = Localization.SupportedCultures.Default;
}
```

- [ ] **Step 7: Create SharedResource.resx (Spanish — default)**

```xml
<!-- src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx -->
<?xml version="1.0" encoding="utf-8"?>
<root>
  <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
  <resheader name="version"><value>2.0</value></resheader>
  <resheader name="reader"><value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
  <resheader name="writer"><value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>

  <!-- Common -->
  <data name="Common.Save" xml:space="preserve"><value>Guardar</value></data>
  <data name="Common.SaveChanges" xml:space="preserve"><value>Guardar Cambios</value></data>
  <data name="Common.Saving" xml:space="preserve"><value>Guardando...</value></data>
  <data name="Common.Cancel" xml:space="preserve"><value>Cancelar</value></data>
  <data name="Common.Delete" xml:space="preserve"><value>Eliminar</value></data>
  <data name="Common.Create" xml:space="preserve"><value>Crear</value></data>
  <data name="Common.Creating" xml:space="preserve"><value>Creando...</value></data>
  <data name="Common.Email" xml:space="preserve"><value>Correo electrónico</value></data>
  <data name="Common.Password" xml:space="preserve"><value>Contraseña</value></data>
  <data name="Common.ConfirmPassword" xml:space="preserve"><value>Confirmar contraseña</value></data>
  <data name="Common.FirstName" xml:space="preserve"><value>Nombre</value></data>
  <data name="Common.LastName" xml:space="preserve"><value>Apellido</value></data>
  <data name="Common.Role" xml:space="preserve"><value>Rol</value></data>
  <data name="Common.Address" xml:space="preserve"><value>Dirección</value></data>
  <data name="Common.ZipCode" xml:space="preserve"><value>Código Postal</value></data>
  <data name="Common.Country" xml:space="preserve"><value>País</value></data>

  <!-- Auth -->
  <data name="Auth.SignIn" xml:space="preserve"><value>Ingresar</value></data>
  <data name="Auth.SigningIn" xml:space="preserve"><value>Ingresando...</value></data>
  <data name="Auth.LoginFailed" xml:space="preserve"><value>Error al iniciar sesión. Por favor intenta nuevamente.</value></data>
  <data name="Auth.RememberMe" xml:space="preserve"><value>Recordarme</value></data>
  <data name="Auth.ForgotPassword" xml:space="preserve"><value>¿Olvidaste tu contraseña?</value></data>
  <data name="Auth.NoAccount" xml:space="preserve"><value>¿No tienes cuenta? Regístrate</value></data>
  <data name="Auth.CreateAccount" xml:space="preserve"><value>Crear cuenta</value></data>
  <data name="Auth.Creating" xml:space="preserve"><value>Creando...</value></data>
  <data name="Auth.HaveAccount" xml:space="preserve"><value>¿Ya tienes cuenta? Inicia sesión</value></data>
  <data name="Auth.ResetPasswordTitle" xml:space="preserve"><value>Restablecer contraseña</value></data>
  <data name="Auth.ResetPasswordInstruction" xml:space="preserve"><value>Ingresa tu correo y te enviaremos un enlace de restablecimiento.</value></data>
  <data name="Auth.SendResetLink" xml:space="preserve"><value>Enviar enlace</value></data>
  <data name="Auth.Sending" xml:space="preserve"><value>Enviando...</value></data>
  <data name="Auth.ResetLinkSent" xml:space="preserve"><value>Si existe una cuenta con ese correo, se ha enviado un enlace de restablecimiento.</value></data>
  <data name="Auth.BackToSignIn" xml:space="preserve"><value>Volver a Iniciar Sesión</value></data>
  <data name="Auth.SetNewPasswordTitle" xml:space="preserve"><value>Establecer nueva contraseña</value></data>
  <data name="Auth.Resetting" xml:space="preserve"><value>Restableciendo...</value></data>
  <data name="Auth.ResetPasswordButton" xml:space="preserve"><value>Restablecer contraseña</value></data>

  <!-- Navigation -->
  <data name="Nav.Dashboard" xml:space="preserve"><value>Panel</value></data>
  <data name="Nav.Users" xml:space="preserve"><value>Usuarios</value></data>

  <!-- Dashboard -->
  <data name="Dashboard.Title" xml:space="preserve"><value>Panel</value></data>
  <data name="Dashboard.TotalUsers" xml:space="preserve"><value>Total de Usuarios</value></data>
  <data name="Dashboard.ActiveUsers" xml:space="preserve"><value>Usuarios Activos</value></data>
  <data name="Dashboard.Admins" xml:space="preserve"><value>Administradores</value></data>
  <data name="Dashboard.Inactive" xml:space="preserve"><value>Inactivos</value></data>

  <!-- Users -->
  <data name="Users.Title" xml:space="preserve"><value>Usuarios</value></data>
  <data name="Users.SearchPlaceholder" xml:space="preserve"><value>Buscar por nombre o correo...</value></data>
  <data name="Users.NewUser" xml:space="preserve"><value>Nuevo Usuario</value></data>
  <data name="Users.ColumnName" xml:space="preserve"><value>Nombre</value></data>
  <data name="Users.ColumnEmail" xml:space="preserve"><value>Correo electrónico</value></data>
  <data name="Users.ColumnRole" xml:space="preserve"><value>Rol</value></data>
  <data name="Users.ColumnStatus" xml:space="preserve"><value>Estado</value></data>
  <data name="Users.ColumnActions" xml:space="preserve"><value>Acciones</value></data>
  <data name="Users.Active" xml:space="preserve"><value>Activo</value></data>
  <data name="Users.Inactive" xml:space="preserve"><value>Inactivo</value></data>
  <data name="Users.CountFooter" xml:space="preserve"><value>{0} usuario(s)</value></data>
  <data name="Users.CreateTitle" xml:space="preserve"><value>Crear Nuevo Usuario</value></data>
  <data name="Users.CreateButton" xml:space="preserve"><value>Crear Usuario</value></data>
  <data name="Users.EditTitle" xml:space="preserve"><value>Editar Usuario</value></data>
  <data name="Users.SelfActiveWarning" xml:space="preserve"><value>No puedes cambiar tu propio estado activo.</value></data>
  <data name="Users.LoadError" xml:space="preserve"><value>Error al cargar datos del usuario.</value></data>
  <data name="Users.DeleteConfirmTitle" xml:space="preserve"><value>Confirmar eliminación</value></data>
  <data name="Users.DeleteConfirmMessage" xml:space="preserve"><value>¿Eliminar el usuario {0}? Esta acción no se puede deshacer.</value></data>

  <!-- Profile -->
  <data name="Profile.Title" xml:space="preserve"><value>Mi Perfil</value></data>
  <data name="Profile.LoadError" xml:space="preserve"><value>Error al cargar tu perfil. Por favor actualiza la página.</value></data>
  <data name="Profile.PersonalInfoTab" xml:space="preserve"><value>Información Personal</value></data>
  <data name="Profile.ChangePasswordTab" xml:space="preserve"><value>Cambiar Contraseña</value></data>
  <data name="Profile.SettingsTab" xml:space="preserve"><value>Configuración</value></data>
  <data name="Profile.PhoneNumber" xml:space="preserve"><value>Teléfono</value></data>
  <data name="Profile.BirthDate" xml:space="preserve"><value>Fecha de nacimiento</value></data>
  <data name="Profile.CurrentPassword" xml:space="preserve"><value>Contraseña actual</value></data>
  <data name="Profile.NewPassword" xml:space="preserve"><value>Nueva contraseña</value></data>
  <data name="Profile.ConfirmNewPassword" xml:space="preserve"><value>Confirmar nueva contraseña</value></data>
  <data name="Profile.Changing" xml:space="preserve"><value>Cambiando...</value></data>
  <data name="Profile.ChangePasswordButton" xml:space="preserve"><value>Cambiar Contraseña</value></data>

  <!-- Settings -->
  <data name="Settings.Theme" xml:space="preserve"><value>Tema</value></data>
  <data name="Settings.NotificationPosition" xml:space="preserve"><value>Posición de notificaciones</value></data>
  <data name="Settings.Typography" xml:space="preserve"><value>Tipografía</value></data>
  <data name="Settings.DarkMode" xml:space="preserve"><value>Modo oscuro</value></data>
  <data name="Settings.Language" xml:space="preserve"><value>Idioma</value></data>
  <data name="Settings.SaveSettings" xml:space="preserve"><value>Guardar configuración</value></data>

  <!-- Validation (custom messages only — FluentValidation built-ins auto-translate) -->
  <data name="Validation.PasswordNeedsUppercase" xml:space="preserve"><value>La contraseña debe contener una letra mayúscula.</value></data>
  <data name="Validation.PasswordNeedsLowercase" xml:space="preserve"><value>La contraseña debe contener una letra minúscula.</value></data>
  <data name="Validation.PasswordNeedsDigit" xml:space="preserve"><value>La contraseña debe contener un número.</value></data>
  <data name="Validation.PasswordsMustMatch" xml:space="preserve"><value>Las contraseñas no coinciden.</value></data>
  <data name="Validation.InvalidPhoneFormat" xml:space="preserve"><value>Formato de número de teléfono inválido.</value></data>
  <data name="Validation.BirthDateMustBeInPast" xml:space="preserve"><value>La fecha de nacimiento debe ser en el pasado.</value></data>
  <data name="Validation.InvalidCulture" xml:space="preserve"><value>El idioma seleccionado no es válido.</value></data>
</root>
```

- [ ] **Step 8: Create SharedResource.en-US.resx (English)**

Same XML structure as above with English values:
```xml
<!-- src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx -->
<?xml version="1.0" encoding="utf-8"?>
<root>
  <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
  <resheader name="version"><value>2.0</value></resheader>
  <resheader name="reader"><value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
  <resheader name="writer"><value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>

  <data name="Common.Save" xml:space="preserve"><value>Save</value></data>
  <data name="Common.SaveChanges" xml:space="preserve"><value>Save Changes</value></data>
  <data name="Common.Saving" xml:space="preserve"><value>Saving...</value></data>
  <data name="Common.Cancel" xml:space="preserve"><value>Cancel</value></data>
  <data name="Common.Delete" xml:space="preserve"><value>Delete</value></data>
  <data name="Common.Create" xml:space="preserve"><value>Create</value></data>
  <data name="Common.Creating" xml:space="preserve"><value>Creating...</value></data>
  <data name="Common.Email" xml:space="preserve"><value>Email</value></data>
  <data name="Common.Password" xml:space="preserve"><value>Password</value></data>
  <data name="Common.ConfirmPassword" xml:space="preserve"><value>Confirm Password</value></data>
  <data name="Common.FirstName" xml:space="preserve"><value>First Name</value></data>
  <data name="Common.LastName" xml:space="preserve"><value>Last Name</value></data>
  <data name="Common.Role" xml:space="preserve"><value>Role</value></data>
  <data name="Common.Address" xml:space="preserve"><value>Address</value></data>
  <data name="Common.ZipCode" xml:space="preserve"><value>Zip Code</value></data>
  <data name="Common.Country" xml:space="preserve"><value>Country</value></data>

  <data name="Auth.SignIn" xml:space="preserve"><value>Sign In</value></data>
  <data name="Auth.SigningIn" xml:space="preserve"><value>Signing in...</value></data>
  <data name="Auth.LoginFailed" xml:space="preserve"><value>Login failed. Please try again.</value></data>
  <data name="Auth.RememberMe" xml:space="preserve"><value>Remember me</value></data>
  <data name="Auth.ForgotPassword" xml:space="preserve"><value>Forgot your password?</value></data>
  <data name="Auth.NoAccount" xml:space="preserve"><value>Don't have an account? Register</value></data>
  <data name="Auth.CreateAccount" xml:space="preserve"><value>Create Account</value></data>
  <data name="Auth.Creating" xml:space="preserve"><value>Creating...</value></data>
  <data name="Auth.HaveAccount" xml:space="preserve"><value>Already have an account? Sign in</value></data>
  <data name="Auth.ResetPasswordTitle" xml:space="preserve"><value>Reset Password</value></data>
  <data name="Auth.ResetPasswordInstruction" xml:space="preserve"><value>Enter your email and we will send a reset link.</value></data>
  <data name="Auth.SendResetLink" xml:space="preserve"><value>Send Reset Link</value></data>
  <data name="Auth.Sending" xml:space="preserve"><value>Sending...</value></data>
  <data name="Auth.ResetLinkSent" xml:space="preserve"><value>If an account with that email exists, a reset link has been sent.</value></data>
  <data name="Auth.BackToSignIn" xml:space="preserve"><value>Back to Sign In</value></data>
  <data name="Auth.SetNewPasswordTitle" xml:space="preserve"><value>Set New Password</value></data>
  <data name="Auth.Resetting" xml:space="preserve"><value>Resetting...</value></data>
  <data name="Auth.ResetPasswordButton" xml:space="preserve"><value>Reset Password</value></data>

  <data name="Nav.Dashboard" xml:space="preserve"><value>Dashboard</value></data>
  <data name="Nav.Users" xml:space="preserve"><value>Users</value></data>

  <data name="Dashboard.Title" xml:space="preserve"><value>Dashboard</value></data>
  <data name="Dashboard.TotalUsers" xml:space="preserve"><value>Total Users</value></data>
  <data name="Dashboard.ActiveUsers" xml:space="preserve"><value>Active Users</value></data>
  <data name="Dashboard.Admins" xml:space="preserve"><value>Admins</value></data>
  <data name="Dashboard.Inactive" xml:space="preserve"><value>Inactive</value></data>

  <data name="Users.Title" xml:space="preserve"><value>Users</value></data>
  <data name="Users.SearchPlaceholder" xml:space="preserve"><value>Search by name or email...</value></data>
  <data name="Users.NewUser" xml:space="preserve"><value>New User</value></data>
  <data name="Users.ColumnName" xml:space="preserve"><value>Name</value></data>
  <data name="Users.ColumnEmail" xml:space="preserve"><value>Email</value></data>
  <data name="Users.ColumnRole" xml:space="preserve"><value>Role</value></data>
  <data name="Users.ColumnStatus" xml:space="preserve"><value>Status</value></data>
  <data name="Users.ColumnActions" xml:space="preserve"><value>Actions</value></data>
  <data name="Users.Active" xml:space="preserve"><value>Active</value></data>
  <data name="Users.Inactive" xml:space="preserve"><value>Inactive</value></data>
  <data name="Users.CountFooter" xml:space="preserve"><value>{0} user(s)</value></data>
  <data name="Users.CreateTitle" xml:space="preserve"><value>Create New User</value></data>
  <data name="Users.CreateButton" xml:space="preserve"><value>Create User</value></data>
  <data name="Users.EditTitle" xml:space="preserve"><value>Edit User</value></data>
  <data name="Users.SelfActiveWarning" xml:space="preserve"><value>You cannot change your own active status.</value></data>
  <data name="Users.LoadError" xml:space="preserve"><value>Failed to load user data.</value></data>
  <data name="Users.DeleteConfirmTitle" xml:space="preserve"><value>Confirm Delete</value></data>
  <data name="Users.DeleteConfirmMessage" xml:space="preserve"><value>Delete user {0}? This cannot be undone.</value></data>

  <data name="Profile.Title" xml:space="preserve"><value>My Profile</value></data>
  <data name="Profile.LoadError" xml:space="preserve"><value>Failed to load your profile. Please refresh the page.</value></data>
  <data name="Profile.PersonalInfoTab" xml:space="preserve"><value>Personal Info</value></data>
  <data name="Profile.ChangePasswordTab" xml:space="preserve"><value>Change Password</value></data>
  <data name="Profile.SettingsTab" xml:space="preserve"><value>Settings</value></data>
  <data name="Profile.PhoneNumber" xml:space="preserve"><value>Phone Number</value></data>
  <data name="Profile.BirthDate" xml:space="preserve"><value>Birth Date</value></data>
  <data name="Profile.CurrentPassword" xml:space="preserve"><value>Current Password</value></data>
  <data name="Profile.NewPassword" xml:space="preserve"><value>New Password</value></data>
  <data name="Profile.ConfirmNewPassword" xml:space="preserve"><value>Confirm New Password</value></data>
  <data name="Profile.Changing" xml:space="preserve"><value>Changing...</value></data>
  <data name="Profile.ChangePasswordButton" xml:space="preserve"><value>Change Password</value></data>

  <data name="Settings.Theme" xml:space="preserve"><value>Theme</value></data>
  <data name="Settings.NotificationPosition" xml:space="preserve"><value>Notification Position</value></data>
  <data name="Settings.Typography" xml:space="preserve"><value>Typography</value></data>
  <data name="Settings.DarkMode" xml:space="preserve"><value>Dark Mode</value></data>
  <data name="Settings.Language" xml:space="preserve"><value>Language</value></data>
  <data name="Settings.SaveSettings" xml:space="preserve"><value>Save Settings</value></data>

  <data name="Validation.PasswordNeedsUppercase" xml:space="preserve"><value>Password must contain an uppercase letter.</value></data>
  <data name="Validation.PasswordNeedsLowercase" xml:space="preserve"><value>Password must contain a lowercase letter.</value></data>
  <data name="Validation.PasswordNeedsDigit" xml:space="preserve"><value>Password must contain a digit.</value></data>
  <data name="Validation.PasswordsMustMatch" xml:space="preserve"><value>Passwords do not match.</value></data>
  <data name="Validation.InvalidPhoneFormat" xml:space="preserve"><value>Invalid phone number format.</value></data>
  <data name="Validation.BirthDateMustBeInPast" xml:space="preserve"><value>Birth date must be in the past.</value></data>
  <data name="Validation.InvalidCulture" xml:space="preserve"><value>The selected language is not valid.</value></data>
</root>
```

- [ ] **Step 9: Update Contracts.csproj — add EmbeddedResource items**

Add inside the first `<ItemGroup>` (or a new one):
```xml
<ItemGroup>
  <EmbeddedResource Include="Localization\SharedResource.resx" />
  <EmbeddedResource Include="Localization\SharedResource.en-US.resx" />
</ItemGroup>
```

- [ ] **Step 10: Run tests — all should pass**

```
dotnet test MSG.BlazorApp.slnx
```

Expected: all new tests pass. No existing tests broken.

- [ ] **Step 11: Commit**

```
git add src/MSG.BlazorApp.Contracts/ tests/MSG.BlazorApp.Tests/Localization/
git commit -m "feat(localization): add SupportedCultures, CultureCode field, and resource files"
```

---

## Task 2: Middleware + Application localization infrastructure

**Files:**
- Modify: `src/MSG.BlazorApp.Application/MSG.BlazorApp.Application.csproj`
- Modify: `src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs`
- Modify: `src/MSG.BlazorApp.Web/Extensions/WebEndpointExtensions.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/_Imports.razor`

**Interfaces:**
- Consumes: `SupportedCultures.All`, `SupportedCultures.Default`
- Produces: `IStringLocalizer<SharedResource>` resolvable from DI in Application and Web layers

- [ ] **Step 1: Add Localization.Abstractions to Application.csproj**

Add inside the NuGet `<ItemGroup>`:
```xml
<PackageReference Include="Microsoft.Extensions.Localization.Abstractions" Version="10.0.9" />
```

- [ ] **Step 2: Register AddLocalization in WebServiceExtensions**

Add one line after `builder.Services.AddHttpContextAccessor()`:
```csharp
builder.Services.AddLocalization();
```

- [ ] **Step 3: Add UseRequestLocalization to WebEndpointExtensions**

Add before `app.MapRazorComponents<...>()`:
```csharp
using Microsoft.AspNetCore.Localization;
using MSG.BlazorApp.Contracts.Localization;

// inside MapWebEndpoints(), before MapRazorComponents:
var locOptions = new RequestLocalizationOptions()
    .SetDefaultCulture(SupportedCultures.Default)
    .AddSupportedCultures(SupportedCultures.All)
    .AddSupportedUICultures(SupportedCultures.All);

locOptions.RequestCultureProviders.Clear();
locOptions.RequestCultureProviders.Add(new CookieRequestCultureProvider());

app.UseRequestLocalization(locOptions);
```

The full updated `MapWebEndpoints` method:
```csharp
public static WebApplication MapWebEndpoints(this WebApplication app)
{
    app.MapAuthEndpoints();

    var locOptions = new RequestLocalizationOptions()
        .SetDefaultCulture(SupportedCultures.Default)
        .AddSupportedCultures(SupportedCultures.All)
        .AddSupportedUICultures(SupportedCultures.All);

    locOptions.RequestCultureProviders.Clear();
    locOptions.RequestCultureProviders.Add(new CookieRequestCultureProvider());

    app.UseRequestLocalization(locOptions);

    app.MapRazorComponents<MSG.BlazorApp.Web.Components.App>()
        .AddInteractiveServerRenderMode();
    return app;
}
```

- [ ] **Step 4: Add localization namespaces to _Imports.razor**

Append to `src/MSG.BlazorApp.Web/Components/_Imports.razor`:
```razor
@using Microsoft.Extensions.Localization
@using MSG.BlazorApp.Contracts.Localization
```

- [ ] **Step 5: Build — verify no errors**

```
dotnet build MSG.BlazorApp.slnx
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 6: Commit**

```
git add src/MSG.BlazorApp.Application/MSG.BlazorApp.Application.csproj src/MSG.BlazorApp.Web/Extensions/ src/MSG.BlazorApp.Web/Components/_Imports.razor
git commit -m "feat(localization): wire AddLocalization and UseRequestLocalization middleware"
```

---

## Task 3: JS cookie interop + AdminLayout culture sync

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/App.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Layout/AdminLayout.razor.cs`

**Interfaces:**
- Consumes: `UserSettingsDto.CultureCode`
- Produces: `window.blazorCulture.set(value)` JS function; AdminLayout syncs cookie on every login

- [ ] **Step 1: Add blazorCulture JS to App.razor**

In `App.razor`, add a new `<script>` block between the existing MudBlazor script and the blazor.web.js script:

```html
<script>
    window.blazorCulture = {
        get: () => {
            const match = document.cookie.match(/\.AspNetCore\.Culture=([^;]+)/);
            return match ? decodeURIComponent(match[1]) : null;
        },
        set: (value) => {
            const encoded = `c%3D${value}%7Cuic%3D${value}`;
            document.cookie = `.AspNetCore.Culture=${encoded}; path=/; max-age=31536000`;
        }
    };
</script>
```

The value format `c%3D{culture}%7Cuic%3D{culture}` is URL-encoded `c={culture}|uic={culture}`, which is exactly what `CookieRequestCultureProvider` expects.

- [ ] **Step 2: Update AdminLayout.razor.cs — inject IJSRuntime and sync cookie**

Replace the entire file:
```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;
using MudBlazor;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Web.Services;
using MSG.BlazorApp.Web.Themes;

namespace MSG.BlazorApp.Web.Components.Layout;

public partial class AdminLayout : IDisposable
{
    [Inject] private ISnackbar Snackbar { get; set; } = default!;
    [Inject] private UserSessionState SessionState { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;

    [CascadingParameter] private Task<AuthenticationState> AuthState { get; set; } = default!;

    private MudTheme _theme = AppThemes.Indigo;
    private bool _isDarkMode;
    private bool _drawerOpen = true;

    protected override async Task OnInitializedAsync()
    {
        var auth = await AuthState;
        var user = auth.User;

        var settings = UserSettingsSerializer.Deserialize(user.FindFirstValue(AppClaimTypes.UserSettings));

        SessionState.Initialize(
            settings,
            user.FindFirstValue(AppClaimTypes.AvatarUrl),
            user.FindFirstValue(AppClaimTypes.FullName) ?? user.Identity?.Name);

        await JS.InvokeVoidAsync("blazorCulture.set", settings.CultureCode);

        SessionState.OnChange += OnSessionChanged;
        ApplySettings();
    }

    private void ApplySettings()
    {
        _theme = SessionState.Theme;
        _isDarkMode = SessionState.IsDarkMode;
        Snackbar.Configuration.PositionClass = SessionState.SnackbarPositionClass;
    }

    private void OnSessionChanged()
    {
        ApplySettings();
        InvokeAsync(StateHasChanged);
    }

    private void DrawerToggle() => _drawerOpen = !_drawerOpen;

    public void Dispose() => SessionState.OnChange -= OnSessionChanged;
}
```

- [ ] **Step 3: Build and test**

```
dotnet build MSG.BlazorApp.slnx
dotnet test MSG.BlazorApp.slnx
```

Expected: Build succeeded, all tests pass.

- [ ] **Step 4: Commit**

```
git add src/MSG.BlazorApp.Web/Components/App.razor src/MSG.BlazorApp.Web/Components/Layout/AdminLayout.razor.cs
git commit -m "feat(localization): add blazorCulture JS interop and AdminLayout cookie sync"
```

---

## Task 4: Validators — localize custom messages + create UpdateSettingsRequestValidator

**Strategy:**
- Validators with ONLY built-in FluentValidation rules (`NotEmpty`, `EmailAddress`, `MaximumLength`, `MinimumLength`, `Equal`) that have hardcoded `.WithMessage()`: **remove** the `.WithMessage()` call — FluentValidation auto-translates built-in messages via `CultureInfo.CurrentUICulture`.
- Validators with custom `Matches()` or `Must()` rules: add `IStringLocalizer<SharedResource>` constructor parameter and use `localizer["Key"]`.
- Tests: update fixtures that use parameterless `new ValidatorName()` to pass a mock localizer; add mock helper to `MockHelpers.cs`.

**Files:**
- Modify: `src/MSG.BlazorApp.Application/Validators/LoginRequestValidator.cs` (remove WithMessage)
- Modify: `src/MSG.BlazorApp.Application/Validators/ForgotPasswordRequestValidator.cs` (remove WithMessage)
- Modify: `src/MSG.BlazorApp.Application/Validators/RegisterRequestValidator.cs` (add localizer)
- Modify: `src/MSG.BlazorApp.Application/Validators/CreateUserRequestValidator.cs` (add localizer)
- Modify: `src/MSG.BlazorApp.Application/Validators/ChangePasswordRequestValidator.cs` (add localizer)
- Modify: `src/MSG.BlazorApp.Application/Validators/ResetPasswordRequestValidator.cs` (add localizer)
- Modify: `src/MSG.BlazorApp.Application/Validators/UpdateProfileRequestValidator.cs` (add localizer)
- Create: `src/MSG.BlazorApp.Application/Validators/UpdateSettingsRequestValidator.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Helpers/MockHelpers.cs`
- Create: `tests/MSG.BlazorApp.Tests/Validators/UpdateSettingsRequestValidatorTests.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Validators/RegisterRequestValidatorTests.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Validators/CreateUserRequestValidatorTests.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Validators/ChangePasswordRequestValidatorTests.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Validators/UpdateProfileRequestValidatorTests.cs`

**Interfaces:**
- Consumes: `IStringLocalizer<SharedResource>`, `SupportedCultures.All`
- Produces: `UpdateSettingsRequestValidator` (registered via DI automatically)

- [ ] **Step 1: Add CreateLocalizer helper to MockHelpers.cs**

Add this static method to the `MockHelpers` class:
```csharp
public static IStringLocalizer<MSG.BlazorApp.Contracts.Localization.SharedResource> CreateLocalizer()
{
    var mock = new Mock<IStringLocalizer<MSG.BlazorApp.Contracts.Localization.SharedResource>>();
    mock.Setup(l => l[It.IsAny<string>()])
        .Returns((string key) => new Microsoft.Extensions.Localization.LocalizedString(key, key));
    return mock.Object;
}
```

Add using at the top of MockHelpers.cs:
```csharp
using Microsoft.Extensions.Localization;
```

- [ ] **Step 2: Write failing test for UpdateSettingsRequestValidator**

```csharp
// tests/MSG.BlazorApp.Tests/Validators/UpdateSettingsRequestValidatorTests.cs
using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Validators;

public class UpdateSettingsRequestValidatorTests
{
    private readonly UpdateSettingsRequestValidator _sut = new(MockHelpers.CreateLocalizer());

    [Theory]
    [InlineData("es")]
    [InlineData("en-US")]
    public void CultureCode_Valid_WhenSupported(string code)
    {
        var model = new UpdateSettingsRequest { CultureCode = code };
        _sut.TestValidate(model).ShouldNotHaveValidationErrorFor(x => x.CultureCode);
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("")]
    [InlineData("en")]
    [InlineData("zh-CN")]
    public void CultureCode_Invalid_WhenUnsupported(string code)
    {
        var model = new UpdateSettingsRequest { CultureCode = code };
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.CultureCode);
    }
}
```

- [ ] **Step 3: Run test — expect build failure** (UpdateSettingsRequestValidator doesn't exist)

```
dotnet test MSG.BlazorApp.slnx
```

Expected: compilation error.

- [ ] **Step 4: Create UpdateSettingsRequestValidator**

```csharp
// src/MSG.BlazorApp.Application/Validators/UpdateSettingsRequestValidator.cs
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateSettingsRequestValidator : AbstractValidator<UpdateSettingsRequest>
{
    public UpdateSettingsRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.CultureCode)
            .Must(c => SupportedCultures.All.Contains(c))
            .WithMessage(x => localizer["Validation.InvalidCulture"]);
    }
}
```

- [ ] **Step 5: Update LoginRequestValidator — remove hardcoded WithMessage**

Replace entire file:
```csharp
using FluentValidation;
using MSG.BlazorApp.Contracts.Auth;

namespace MSG.BlazorApp.Application.Validators;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}
```

- [ ] **Step 6: Update ForgotPasswordRequestValidator**

Replace entire file:
```csharp
using FluentValidation;
using MSG.BlazorApp.Contracts.Auth;

namespace MSG.BlazorApp.Application.Validators;

public class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
    }
}
```

- [ ] **Step 7: Update RegisterRequestValidator — add localizer**

Replace entire file:
```csharp
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]").WithMessage(x => localizer["Validation.PasswordNeedsUppercase"])
            .Matches("[0-9]").WithMessage(x => localizer["Validation.PasswordNeedsDigit"]);
        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.Password).WithMessage(x => localizer["Validation.PasswordsMustMatch"]);
    }
}
```

- [ ] **Step 8: Update CreateUserRequestValidator**

Replace entire file:
```csharp
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Validators;

public class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]").WithMessage(x => localizer["Validation.PasswordNeedsUppercase"])
            .Matches("[0-9]").WithMessage(x => localizer["Validation.PasswordNeedsDigit"]);
        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.Password).WithMessage(x => localizer["Validation.PasswordsMustMatch"]);
        RuleFor(x => x.Role).NotEmpty();
    }
}
```

- [ ] **Step 9: Update ChangePasswordRequestValidator**

Replace entire file:
```csharp
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Validators;

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]").WithMessage(x => localizer["Validation.PasswordNeedsUppercase"])
            .Matches("[a-z]").WithMessage(x => localizer["Validation.PasswordNeedsLowercase"])
            .Matches("[0-9]").WithMessage(x => localizer["Validation.PasswordNeedsDigit"]);
        RuleFor(x => x.ConfirmNewPassword)
            .NotEmpty()
            .Equal(x => x.NewPassword).WithMessage(x => localizer["Validation.PasswordsMustMatch"]);
    }
}
```

- [ ] **Step 10: Update ResetPasswordRequestValidator**

Replace entire file:
```csharp
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]").WithMessage(x => localizer["Validation.PasswordNeedsUppercase"])
            .Matches("[0-9]").WithMessage(x => localizer["Validation.PasswordNeedsDigit"]);
        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.NewPassword).WithMessage(x => localizer["Validation.PasswordsMustMatch"]);
    }
}
```

- [ ] **Step 11: Update UpdateProfileRequestValidator**

Replace entire file:
```csharp
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PhoneNumber)
            .Matches(@"^\+?[0-9\s\-\(\)]{7,20}$")
            .WithMessage(x => localizer["Validation.InvalidPhoneFormat"])
            .When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
        RuleFor(x => x.BirthDate)
            .Must(d => d < DateOnly.FromDateTime(DateTime.Today))
            .WithMessage(x => localizer["Validation.BirthDateMustBeInPast"])
            .When(x => x.BirthDate.HasValue);
        RuleFor(x => x.Address).MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Address));
        RuleFor(x => x.ZipCode).MaximumLength(20).When(x => !string.IsNullOrWhiteSpace(x.ZipCode));
        RuleFor(x => x.Country).MaximumLength(100).When(x => !string.IsNullOrWhiteSpace(x.Country));
    }
}
```

- [ ] **Step 12: Update existing validator test fixtures to inject mock localizer**

`RegisterRequestValidatorTests.cs` — change `new RegisterRequestValidator()` to `new RegisterRequestValidator(MockHelpers.CreateLocalizer())`. Add `using MSG.BlazorApp.Tests.Helpers;` at the top.

`CreateUserRequestValidatorTests.cs` — same pattern.

`ChangePasswordRequestValidatorTests.cs` — same pattern.

`UpdateProfileRequestValidatorTests.cs` — change `new UpdateProfileRequestValidator()` to `new UpdateProfileRequestValidator(MockHelpers.CreateLocalizer())`. Add `using MSG.BlazorApp.Tests.Helpers;`.

- [ ] **Step 13: Run all tests — all must pass**

```
dotnet test MSG.BlazorApp.slnx
```

Expected: all tests pass including new UpdateSettingsRequestValidatorTests.

- [ ] **Step 14: Commit**

```
git add src/MSG.BlazorApp.Application/Validators/ tests/MSG.BlazorApp.Tests/
git commit -m "feat(localization): localize validator messages via IStringLocalizer"
```

---

## Task 5: Auth page components

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Auth/Login.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Auth/Login.razor.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Auth/Register.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Auth/Register.razor.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Auth/ForgotPassword.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Auth/ForgotPassword.razor.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Auth/ResetPassword.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Auth/ResetPassword.razor.cs`

**Interfaces:**
- Consumes: `IStringLocalizer<SharedResource>` via `[Inject] private IStringLocalizer<SharedResource> L`

- [ ] **Step 1: Add L injection to Login.razor.cs**

Add to the `[Inject]` properties:
```csharp
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;

[Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
```

- [ ] **Step 2: Replace hardcoded strings in Login.razor**

Replace entire file:
```razor
@page "/login"
@rendermode @(new InteractiveServerRenderMode())
@layout AuthLayout

<PageTitle>@L["Auth.SignIn"]</PageTitle>

<MudSnackbarProvider />

<MudPaper Class="pa-8 ma-4" Elevation="3" Style="min-width: 360px;">
    <MudText Typo="Typo.h5" Class="mb-4" Align="Align.Center">@L["Auth.SignIn"]</MudText>

    @if (Error is not null)
    {
        <MudAlert Severity="Severity.Error" Class="mb-3">@L["Auth.LoginFailed"]</MudAlert>
    }

    <EditForm Model="_model" OnValidSubmit="HandleLogin">
        <FluentValidationValidator />

        <MudTextField @bind-Value="_model.Email"
                      Label="@L["Common.Email"]"
                      InputType="InputType.Email"
                      Variant="Variant.Outlined"
                      Class="mb-3"
                      For="@(() => _model.Email)" />

        <MudTextField @bind-Value="_model.Password"
                      Label="@L["Common.Password"]"
                      InputType="@(_showPassword ? InputType.Text : InputType.Password)"
                      Variant="Variant.Outlined"
                      Class="mb-3"
                      Adornment="Adornment.End"
                      AdornmentIcon="@(_showPassword ? Icons.Material.Filled.Visibility : Icons.Material.Filled.VisibilityOff)"
                      OnAdornmentClick="@(() => _showPassword = !_showPassword)"
                      For="@(() => _model.Password)" />

        <MudCheckBox @bind-Value="_model.RememberMe" Label="@L["Auth.RememberMe"]" Class="mb-3" />

        <MudButton ButtonType="ButtonType.Submit"
                   Variant="Variant.Filled"
                   Color="Color.Primary"
                   FullWidth="true"
                   Disabled="_loading">
            @(_loading ? L["Auth.SigningIn"] : L["Auth.SignIn"])
        </MudButton>
    </EditForm>

    <MudDivider Class="my-4" />
    <MudLink Href="/forgot-password">@L["Auth.ForgotPassword"]</MudLink>
    @if (_registerEnabled)
    {
        <MudLink Href="/register" Class="mt-2 d-block">@L["Auth.NoAccount"]</MudLink>
    }
</MudPaper>

<form id="perform-login-form" method="post" action="/auth/perform-login" style="display:none">
    <input type="hidden" id="perform-login-token" name="token" />
    <input type="hidden" id="perform-login-returnUrl" name="returnUrl" />
</form>
```

- [ ] **Step 3: Add L injection to Register.razor.cs, ForgotPassword.razor.cs, ResetPassword.razor.cs**

In each code-behind file add:
```csharp
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;

[Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
```

- [ ] **Step 4: Replace hardcoded strings in Register.razor**

```razor
@page "/register"
@rendermode @(new InteractiveServerRenderMode())
@layout AuthLayout

<PageTitle>@L["Auth.CreateAccount"]</PageTitle>
<MudSnackbarProvider />

<MudPaper Class="pa-8 ma-4" Elevation="3" Style="min-width: 380px;">
    <MudText Typo="Typo.h5" Class="mb-4" Align="Align.Center">@L["Auth.CreateAccount"]</MudText>

    <EditForm Model="_model" OnValidSubmit="HandleRegister">
        <FluentValidationValidator />

        <MudGrid>
            <MudItem xs="6">
                <MudTextField @bind-Value="_model.FirstName" Label="@L["Common.FirstName"]"
                              Variant="Variant.Outlined" For="@(() => _model.FirstName)" />
            </MudItem>
            <MudItem xs="6">
                <MudTextField @bind-Value="_model.LastName" Label="@L["Common.LastName"]"
                              Variant="Variant.Outlined" For="@(() => _model.LastName)" />
            </MudItem>
        </MudGrid>

        <MudTextField @bind-Value="_model.Email" Label="@L["Common.Email"]" InputType="InputType.Email"
                      Variant="Variant.Outlined" Class="mt-3" For="@(() => _model.Email)" />

        <MudTextField @bind-Value="_model.Password" Label="@L["Common.Password"]"
                      InputType="InputType.Password" Variant="Variant.Outlined"
                      Class="mt-3" For="@(() => _model.Password)" />

        <MudTextField @bind-Value="_model.ConfirmPassword" Label="@L["Common.ConfirmPassword"]"
                      InputType="InputType.Password" Variant="Variant.Outlined"
                      Class="mt-3" For="@(() => _model.ConfirmPassword)" />

        <MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled"
                   Color="Color.Primary" FullWidth="true" Class="mt-4" Disabled="_loading">
            @(_loading ? L["Auth.Creating"] : L["Auth.CreateAccount"])
        </MudButton>
    </EditForm>

    <MudDivider Class="my-4" />
    <MudLink Href="/login">@L["Auth.HaveAccount"]</MudLink>
</MudPaper>
```

- [ ] **Step 5: Replace hardcoded strings in ForgotPassword.razor**

```razor
@page "/forgot-password"
@rendermode @(new InteractiveServerRenderMode())
@layout AuthLayout

<PageTitle>@L["Auth.ResetPasswordTitle"]</PageTitle>

<MudPaper Class="pa-8 ma-4" Elevation="3" Style="min-width: 360px;">
    <MudText Typo="Typo.h5" Class="mb-2" Align="Align.Center">@L["Auth.ResetPasswordTitle"]</MudText>
    <MudText Typo="Typo.body2" Class="mb-4" Align="Align.Center">@L["Auth.ResetPasswordInstruction"]</MudText>

    @if (!_submitted)
    {
        <EditForm Model="_model" OnValidSubmit="HandleSubmit">
            <FluentValidationValidator />
            <MudTextField @bind-Value="_model.Email" Label="@L["Common.Email"]" InputType="InputType.Email"
                          Variant="Variant.Outlined" Class="mb-4" For="@(() => _model.Email)" />
            <MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled"
                       Color="Color.Primary" FullWidth="true" Disabled="_loading">
                @(_loading ? L["Auth.Sending"] : L["Auth.SendResetLink"])
            </MudButton>
        </EditForm>
    }
    else
    {
        <MudAlert Severity="Severity.Success">@L["Auth.ResetLinkSent"]</MudAlert>
    }

    <MudDivider Class="my-4" />
    <MudLink Href="/login">@L["Auth.BackToSignIn"]</MudLink>
</MudPaper>
```

- [ ] **Step 6: Replace hardcoded strings in ResetPassword.razor**

```razor
@page "/reset-password"
@rendermode @(new InteractiveServerRenderMode())
@layout AuthLayout

<PageTitle>@L["Auth.SetNewPasswordTitle"]</PageTitle>
<MudSnackbarProvider />

<MudPaper Class="pa-8 ma-4" Elevation="3" Style="min-width: 360px;">
    <MudText Typo="Typo.h5" Class="mb-4" Align="Align.Center">@L["Auth.SetNewPasswordTitle"]</MudText>

    <EditForm Model="_model" OnValidSubmit="HandleReset">
        <FluentValidationValidator />
        <MudTextField @bind-Value="_model.NewPassword" Label="@L["Auth.NewPassword"]"
                      InputType="InputType.Password" Variant="Variant.Outlined"
                      Class="mb-3" For="@(() => _model.NewPassword)" />
        <MudTextField @bind-Value="_model.ConfirmPassword" Label="@L["Common.ConfirmPassword"]"
                      InputType="InputType.Password" Variant="Variant.Outlined"
                      Class="mb-4" For="@(() => _model.ConfirmPassword)" />
        <MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled"
                   Color="Color.Primary" FullWidth="true" Disabled="_loading">
            @(_loading ? L["Auth.Resetting"] : L["Auth.ResetPasswordButton"])
        </MudButton>
    </EditForm>
</MudPaper>
```

- [ ] **Step 7: Build and test**

```
dotnet build MSG.BlazorApp.slnx
dotnet test MSG.BlazorApp.slnx
```

Expected: Build succeeded, all tests pass.

- [ ] **Step 8: Commit**

```
git add src/MSG.BlazorApp.Web/Components/Pages/Auth/
git commit -m "feat(localization): localize auth page components"
```

---

## Task 6: Admin components + NavMenu

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Dashboard.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Dashboard.razor.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserList.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserList.razor.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserCreateDialog.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserCreateDialog.razor.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserEditDialog.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserEditDialog.razor.cs`

- [ ] **Step 1: NavMenu.razor — add L injection via code-behind**

Create `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor.cs` (new file — NavMenu currently has no code-behind):
```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Web.Components.Layout;

public partial class NavMenu
{
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
}
```

Replace NavMenu.razor:
```razor
<MudNavMenu>
    <MudNavLink Href="/dashboard" Icon="@Icons.Material.Filled.Dashboard" Match="NavLinkMatch.Prefix">
        @L["Nav.Dashboard"]
    </MudNavLink>
    <MudNavLink Href="/users" Icon="@Icons.Material.Filled.People" Match="NavLinkMatch.Prefix">
        @L["Nav.Users"]
    </MudNavLink>
</MudNavMenu>
```

- [ ] **Step 2: Add L injection to Dashboard.razor.cs**

Add to existing inject properties:
```csharp
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;

[Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
```

Replace Dashboard.razor:
```razor
@page "/dashboard"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize]

<PageTitle>@L["Dashboard.Title"]</PageTitle>

<MudText Typo="Typo.h4" Class="mb-4">@L["Dashboard.Title"]</MudText>

<MudGrid>
    <MudItem xs="12" sm="6" md="3">
        <MudPaper Class="pa-4" Elevation="2">
            <MudText Typo="Typo.subtitle2" Color="Color.Secondary">@L["Dashboard.TotalUsers"]</MudText>
            <MudText Typo="Typo.h4">@_totalUsers</MudText>
        </MudPaper>
    </MudItem>
    <MudItem xs="12" sm="6" md="3">
        <MudPaper Class="pa-4" Elevation="2">
            <MudText Typo="Typo.subtitle2" Color="Color.Secondary">@L["Dashboard.ActiveUsers"]</MudText>
            <MudText Typo="Typo.h4">@_activeUsers</MudText>
        </MudPaper>
    </MudItem>
    <MudItem xs="12" sm="6" md="3">
        <MudPaper Class="pa-4" Elevation="2">
            <MudText Typo="Typo.subtitle2" Color="Color.Secondary">@L["Dashboard.Admins"]</MudText>
            <MudText Typo="Typo.h4">@_adminCount</MudText>
        </MudPaper>
    </MudItem>
    <MudItem xs="12" sm="6" md="3">
        <MudPaper Class="pa-4" Elevation="2">
            <MudText Typo="Typo.subtitle2" Color="Color.Secondary">@L["Dashboard.Inactive"]</MudText>
            <MudText Typo="Typo.h4">@_inactiveUsers</MudText>
        </MudPaper>
    </MudItem>
</MudGrid>
```

- [ ] **Step 3: Add L injection to UserList.razor.cs**

Add:
```csharp
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;

[Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
```

Update `OpenCreateDialog` and `OpenEditDialog` and `DeleteUser` to use L:
```csharp
private async Task OpenCreateDialog()
{
    var dialog = await DialogService.ShowAsync<UserCreateDialog>(L["Users.CreateTitle"]);
    var result = await dialog.Result;
    if (result is { Canceled: false }) await LoadUsers();
}

private async Task OpenEditDialog(UserDto user)
{
    var parameters = new DialogParameters<UserEditDialog> { { x => x.UserId, user.Id } };
    var dialog = await DialogService.ShowAsync<UserEditDialog>(L["Users.EditTitle"], parameters);
    var result = await dialog.Result;
    if (result is { Canceled: false }) await LoadUsers();
}

private async Task DeleteUser(UserDto user)
{
    if (user.Id == _currentUserId) return;

    var confirmed = await DialogService.ShowMessageBoxAsync(
        L["Users.DeleteConfirmTitle"],
        string.Format(L["Users.DeleteConfirmMessage"], user.FullName),
        yesText: L["Common.Delete"], cancelText: L["Common.Cancel"]);

    if (confirmed == true)
    {
        var result = await UserService.DeleteUserAsync(user.Id);
        if (result.Success)
        {
            Notification.ShowSuccess(result.Message ?? "User deleted.");
            await LoadUsers();
        }
        else
        {
            Notification.ShowError(result.Message ?? "Failed.");
        }
    }
}
```

Replace UserList.razor:
```razor
@page "/users"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize(Roles = "Admin,Manager")]

<PageTitle>@L["Users.Title"]</PageTitle>

<MudText Typo="Typo.h4" Class="mb-4">@L["Users.Title"]</MudText>

<MudPaper Elevation="2" Class="pa-4">
    <MudToolBar Gutters="false" Class="mb-3">
        <MudTextField @bind-Value="_searchString"
                      Placeholder="@L["Users.SearchPlaceholder"]"
                      Adornment="Adornment.Start"
                      AdornmentIcon="@Icons.Material.Filled.Search"
                      Immediate="true"
                      Variant="Variant.Outlined"
                      Margin="Margin.Dense"
                      Style="max-width:320px" />
        <MudSpacer />
        <MudButton Variant="Variant.Filled" Color="Color.Primary"
                   StartIcon="@Icons.Material.Filled.Add"
                   OnClick="OpenCreateDialog">
            @L["Users.NewUser"]
        </MudButton>
    </MudToolBar>

    <MudTable Items="_users" Filter="FilterFunc" Dense="true" Hover="true" Loading="_loading"
              FixedHeader="true" FixedFooter="true" Height="500px">
        <HeaderContent>
            <MudTh><MudTableSortLabel SortBy="new Func<UserDto, object>(x => x.FullName)">@L["Users.ColumnName"]</MudTableSortLabel></MudTh>
            <MudTh><MudTableSortLabel SortBy="new Func<UserDto, object>(x => x.Email)">@L["Users.ColumnEmail"]</MudTableSortLabel></MudTh>
            <MudTh><MudTableSortLabel SortBy="new Func<UserDto, object>(x => string.Join(string.Empty, x.Roles))">@L["Users.ColumnRole"]</MudTableSortLabel></MudTh>
            <MudTh><MudTableSortLabel SortBy="new Func<UserDto, object>(x => x.IsActive)">@L["Users.ColumnStatus"]</MudTableSortLabel></MudTh>
            <MudTh>@L["Users.ColumnActions"]</MudTh>
        </HeaderContent>
        <RowTemplate>
            <MudTd>
                <MudAvatar Size="Size.Small" Class="mr-2" Color="Color.Primary">
                    @if (!string.IsNullOrEmpty(context.Avatar))
                    {
                        <MudImage Src="@context.Avatar" Alt="@context.FullName" ObjectFit="ObjectFit.Cover" />
                    }
                    else
                    {
                        @(context.FullName.Length > 0 ? context.FullName[..1].ToUpper() : "?")
                    }
                </MudAvatar>
                @context.FullName
            </MudTd>
            <MudTd>@context.Email</MudTd>
            <MudTd>@string.Join(", ", context.Roles)</MudTd>
            <MudTd>
                <MudChip T="string" Size="Size.Small"
                         Color="@(context.IsActive ? Color.Success : Color.Error)">
                    @(context.IsActive ? L["Users.Active"] : L["Users.Inactive"])
                </MudChip>
            </MudTd>
            <MudTd>
                <MudIconButton Icon="@Icons.Material.Filled.Edit" Size="Size.Small"
                               OnClick="@(() => OpenEditDialog(context))" />
                <MudIconButton Icon="@(context.IsActive ? Icons.Material.Filled.Block : Icons.Material.Filled.CheckCircle)"
                               Size="Size.Small"
                               Disabled="@(context.Id == _currentUserId)"
                               OnClick="@(() => ToggleActive(context))" />
                <MudIconButton Icon="@Icons.Material.Filled.Delete" Size="Size.Small"
                               Color="Color.Error"
                               Disabled="@(context.Id == _currentUserId)"
                               OnClick="@(() => DeleteUser(context))" />
            </MudTd>
        </RowTemplate>
        <FooterContent>
            <MudTd colspan="5" Class="mud-table-footer-cell">
                <MudText Typo="Typo.caption">@L["Users.CountFooter", _users.Count]</MudText>
            </MudTd>
        </FooterContent>
    </MudTable>
</MudPaper>
```

- [ ] **Step 4: Add L injection to UserCreateDialog.razor.cs**

Add:
```csharp
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;

[Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
```

Replace UserCreateDialog.razor:
```razor
<MudDialog>
    <TitleContent>@L["Users.CreateTitle"]</TitleContent>
    <DialogContent>
        <EditForm Model="_model" OnValidSubmit="HandleCreate">
            <FluentValidationValidator />
            <MudGrid>
                <MudItem xs="6">
                    <MudTextField @bind-Value="_model.FirstName" Label="@L["Common.FirstName"]"
                                  Variant="Variant.Outlined" For="@(() => _model.FirstName)" />
                </MudItem>
                <MudItem xs="6">
                    <MudTextField @bind-Value="_model.LastName" Label="@L["Common.LastName"]"
                                  Variant="Variant.Outlined" For="@(() => _model.LastName)" />
                </MudItem>
                <MudItem xs="12">
                    <MudTextField @bind-Value="_model.Email" Label="@L["Common.Email"]"
                                  InputType="InputType.Email" Variant="Variant.Outlined"
                                  For="@(() => _model.Email)" />
                </MudItem>
                <MudItem xs="6">
                    <MudTextField @bind-Value="_model.Password" Label="@L["Common.Password"]"
                                  InputType="InputType.Password" Variant="Variant.Outlined"
                                  For="@(() => _model.Password)" />
                </MudItem>
                <MudItem xs="6">
                    <MudTextField @bind-Value="_model.ConfirmPassword" Label="@L["Common.ConfirmPassword"]"
                                  InputType="InputType.Password" Variant="Variant.Outlined"
                                  For="@(() => _model.ConfirmPassword)" />
                </MudItem>
                <MudItem xs="12">
                    <MudSelect @bind-Value="_model.Role" Label="@L["Common.Role"]" Variant="Variant.Outlined">
                        @foreach (var role in _roles)
                        {
                            <MudSelectItem Value="@role">@role</MudSelectItem>
                        }
                    </MudSelect>
                </MudItem>
            </MudGrid>
            <MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled"
                       Color="Color.Primary" Class="mt-3" Disabled="_loading">
                @(_loading ? L["Common.Creating"] : L["Users.CreateButton"])
            </MudButton>
        </EditForm>
    </DialogContent>
    <DialogActions>
        <MudButton OnClick="Cancel">@L["Common.Cancel"]</MudButton>
    </DialogActions>
</MudDialog>
```

- [ ] **Step 5: Add L injection to UserEditDialog.razor.cs**

Add:
```csharp
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;

[Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
```

Replace UserEditDialog.razor:
```razor
<MudDialog>
    <TitleContent>@L["Users.EditTitle"]</TitleContent>
    <DialogContent>
        @if (_loading)
        {
            <MudProgressCircular Indeterminate="true" />
        }
        else if (_loadError)
        {
            <MudAlert Severity="Severity.Error">@L["Users.LoadError"]</MudAlert>
        }
        else
        {
            <EditForm Model="_model" OnValidSubmit="HandleUpdate">
                <FluentValidationValidator />
                <MudGrid>
                    <MudItem xs="6">
                        <MudTextField @bind-Value="_model.FirstName" Label="@L["Common.FirstName"]"
                                      Variant="Variant.Outlined" For="@(() => _model.FirstName)" />
                    </MudItem>
                    <MudItem xs="6">
                        <MudTextField @bind-Value="_model.LastName" Label="@L["Common.LastName"]"
                                      Variant="Variant.Outlined" For="@(() => _model.LastName)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudTextField @bind-Value="_model.Email" Label="@L["Common.Email"]"
                                      InputType="InputType.Email" Variant="Variant.Outlined"
                                      For="@(() => _model.Email)" />
                    </MudItem>
                    <MudItem xs="6">
                        <MudTextField @bind-Value="_model.Address" Label="@L["Common.Address"]"
                                      Variant="Variant.Outlined" For="@(() => _model.Address)" />
                    </MudItem>
                    <MudItem xs="3">
                        <MudTextField @bind-Value="_model.ZipCode" Label="@L["Common.ZipCode"]"
                                      Variant="Variant.Outlined" For="@(() => _model.ZipCode)" />
                    </MudItem>
                    <MudItem xs="3">
                        <MudTextField @bind-Value="_model.Country" Label="@L["Common.Country"]"
                                      Variant="Variant.Outlined" For="@(() => _model.Country)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudSelect @bind-Value="_model.Role" Label="@L["Common.Role"]" Variant="Variant.Outlined">
                            @foreach (var role in _roles)
                            {
                                <MudSelectItem Value="@role">@role</MudSelectItem>
                            }
                        </MudSelect>
                    </MudItem>
                    <MudItem xs="12">
                        <MudCheckBox @bind-Value="_model.IsActive" Label="Active" Disabled="_isSelf" />
                        @if (_isSelf)
                        {
                            <MudText Typo="Typo.caption" Color="Color.Warning">
                                @L["Users.SelfActiveWarning"]
                            </MudText>
                        }
                    </MudItem>
                </MudGrid>
                <MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled"
                           Color="Color.Primary" Class="mt-3" Disabled="_saving">
                    @(_saving ? L["Common.Saving"] : L["Common.SaveChanges"])
                </MudButton>
            </EditForm>
        }
    </DialogContent>
    <DialogActions>
        <MudButton OnClick="Cancel">@L["Common.Cancel"]</MudButton>
    </DialogActions>
</MudDialog>
```

- [ ] **Step 6: Build and test**

```
dotnet build MSG.BlazorApp.slnx
dotnet test MSG.BlazorApp.slnx
```

Expected: Build succeeded, all tests pass.

- [ ] **Step 7: Commit**

```
git add src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor.cs src/MSG.BlazorApp.Web/Components/Pages/Admin/
git commit -m "feat(localization): localize admin and navigation components"
```

---

## Task 7: UserProfile — language picker + settings save flow

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor.cs`

**Interfaces:**
- Consumes: `IStringLocalizer<SharedResource>`, `IJSRuntime`, `UpdateSettingsRequest.CultureCode`, `blazorCulture.set(value)` JS function
- Produces: Language setting persisted to DB; culture cookie written; page reloads with new culture

- [ ] **Step 1: Update UserProfile.razor.cs — add L, JS, CultureCode handling**

Replace entire file:
```csharp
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
```

- [ ] **Step 2: Replace UserProfile.razor — add language picker and localize all strings**

```razor
@page "/profile"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize]

<PageTitle>@L["Profile.Title"]</PageTitle>

<MudText Typo="Typo.h4" Class="mb-4">@L["Profile.Title"]</MudText>

@if (_loadError)
{
    <MudAlert Severity="Severity.Error" Class="mb-4">@L["Profile.LoadError"]</MudAlert>
}
else if (_profile is null)
{
    <MudProgressCircular Indeterminate="true" />
}
else
{
    <MudPaper Elevation="2" Class="pa-6 mb-4">
        <MudGrid>
            <MudItem xs="12" sm="3" Class="d-flex justify-center">
                <AvatarUpload AvatarUrl="@_profile.Avatar"
                              UserInitials="@(_profile.FullName.Length > 0 ? _profile.FullName[..1].ToUpper() : "?")"
                              FileSelected="OnAvatarFileSelected" />
            </MudItem>
            <MudItem xs="12" sm="9">
                <MudText Typo="Typo.h5">@_profile.FullName</MudText>
                <MudText Typo="Typo.body2" Color="Color.Secondary" Class="mb-2">@_profile.Email</MudText>
                @foreach (var role in _profile.Roles)
                {
                    <MudChip T="string" Size="Size.Small" Color="Color.Primary" Class="mr-1">@role</MudChip>
                }
            </MudItem>
        </MudGrid>
    </MudPaper>

    <MudTabs Elevation="2" Rounded="true" TabPanelsClass="pt-6">
        <MudTabPanel Text="@L["Profile.PersonalInfoTab"]" Icon="@Icons.Material.Filled.Person" Class="pa-4">
            <EditForm Model="_profileModel" OnValidSubmit="HandleUpdateProfile">
                <FluentValidationValidator />
                <MudGrid>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_profileModel.FirstName"
                                      Label="@L["Common.FirstName"]" Variant="Variant.Outlined"
                                      For="@(() => _profileModel.FirstName)" />
                    </MudItem>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_profileModel.LastName"
                                      Label="@L["Common.LastName"]" Variant="Variant.Outlined"
                                      For="@(() => _profileModel.LastName)" />
                    </MudItem>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_profileModel.PhoneNumber"
                                      Label="@L["Profile.PhoneNumber"]" Variant="Variant.Outlined"
                                      For="@(() => _profileModel.PhoneNumber)" />
                    </MudItem>
                    <MudItem xs="12" sm="6">
                        <MudDatePicker @bind-Date="_birthDate"
                                       Label="@L["Profile.BirthDate"]" Variant="Variant.Outlined"
                                       DateFormat="yyyy-MM-dd"
                                       MaxDate="@DateTime.Today.AddDays(-1)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudTextField @bind-Value="_profileModel.Address"
                                      Label="@L["Common.Address"]" Variant="Variant.Outlined"
                                      For="@(() => _profileModel.Address)" />
                    </MudItem>
                    <MudItem xs="12" sm="4">
                        <MudTextField @bind-Value="_profileModel.ZipCode"
                                      Label="@L["Common.ZipCode"]" Variant="Variant.Outlined"
                                      For="@(() => _profileModel.ZipCode)" />
                    </MudItem>
                    <MudItem xs="12" sm="8">
                        <MudTextField @bind-Value="_profileModel.Country"
                                      Label="@L["Common.Country"]" Variant="Variant.Outlined"
                                      For="@(() => _profileModel.Country)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudButton ButtonType="ButtonType.Submit"
                                   Variant="Variant.Filled" Color="Color.Primary"
                                   Disabled="_savingProfile">
                            @(_savingProfile ? L["Common.Saving"] : L["Common.SaveChanges"])
                        </MudButton>
                    </MudItem>
                </MudGrid>
            </EditForm>
        </MudTabPanel>

        <MudTabPanel Text="@L["Profile.ChangePasswordTab"]" Icon="@Icons.Material.Filled.Lock" Class="pa-4">
            <EditForm Model="_passwordModel" OnValidSubmit="HandleChangePassword">
                <FluentValidationValidator />
                <MudGrid>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_passwordModel.CurrentPassword"
                                      Label="@L["Profile.CurrentPassword"]" InputType="InputType.Password"
                                      Variant="Variant.Outlined"
                                      For="@(() => _passwordModel.CurrentPassword)" />
                    </MudItem>
                    <MudItem xs="12" />
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_passwordModel.NewPassword"
                                      Label="@L["Profile.NewPassword"]" InputType="InputType.Password"
                                      Variant="Variant.Outlined"
                                      For="@(() => _passwordModel.NewPassword)" />
                    </MudItem>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_passwordModel.ConfirmNewPassword"
                                      Label="@L["Profile.ConfirmNewPassword"]" InputType="InputType.Password"
                                      Variant="Variant.Outlined"
                                      For="@(() => _passwordModel.ConfirmNewPassword)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudButton ButtonType="ButtonType.Submit"
                                   Variant="Variant.Filled" Color="Color.Primary"
                                   Disabled="_savingPassword">
                            @(_savingPassword ? L["Profile.Changing"] : L["Profile.ChangePasswordButton"])
                        </MudButton>
                    </MudItem>
                </MudGrid>
            </EditForm>
        </MudTabPanel>

        <MudTabPanel Text="@L["Profile.SettingsTab"]" Icon="@Icons.Material.Filled.Settings" Class="pa-4">
            <MudGrid>
                <MudItem xs="12" sm="6">
                    <MudSelect @bind-Value="_settingsModel.Theme"
                               Label="@L["Settings.Theme"]" Variant="Variant.Outlined">
                        @foreach (var theme in Enum.GetValues<ThemePreference>())
                        {
                            <MudSelectItem Value="@theme">@theme.ToString()</MudSelectItem>
                        }
                    </MudSelect>
                </MudItem>
                <MudItem xs="12" sm="6">
                    <MudSelect @bind-Value="_settingsModel.SnackbarPosition"
                               Label="@L["Settings.NotificationPosition"]" Variant="Variant.Outlined">
                        @foreach (var pos in Enum.GetValues<SnackbarPosition>())
                        {
                            <MudSelectItem Value="@pos">@pos.ToString()</MudSelectItem>
                        }
                    </MudSelect>
                </MudItem>
                <MudItem xs="12" sm="6">
                    <MudSelect @bind-Value="_settingsModel.FontFamily"
                               Label="@L["Settings.Typography"]" Variant="Variant.Outlined">
                        <MudSelectItem Value="@FontFamily.Roboto">Roboto</MudSelectItem>
                        <MudSelectItem Value="@FontFamily.Inter">Inter</MudSelectItem>
                        <MudSelectItem Value="@FontFamily.Poppins">Poppins</MudSelectItem>
                        <MudSelectItem Value="@FontFamily.Montserrat">Montserrat</MudSelectItem>
                        <MudSelectItem Value="@FontFamily.SourceSansPro">Source Sans Pro</MudSelectItem>
                    </MudSelect>
                </MudItem>
                <MudItem xs="12" sm="6">
                    <MudSelect @bind-Value="_settingsModel.CultureCode"
                               Label="@L["Settings.Language"]" Variant="Variant.Outlined">
                        <MudSelectItem Value="@("es")">Español</MudSelectItem>
                        <MudSelectItem Value="@("en-US")">English</MudSelectItem>
                    </MudSelect>
                </MudItem>
                <MudItem xs="12">
                    <MudSwitch @bind-Value="_settingsModel.IsDarkMode"
                               Label="@L["Settings.DarkMode"]" Color="Color.Primary" />
                </MudItem>
                <MudItem xs="12">
                    <MudButton Variant="Variant.Filled" Color="Color.Primary"
                               OnClick="HandleSaveSettings"
                               Disabled="_savingSettings">
                        @(_savingSettings ? L["Common.Saving"] : L["Settings.SaveSettings"])
                    </MudButton>
                </MudItem>
            </MudGrid>
        </MudTabPanel>
    </MudTabs>
}
```

- [ ] **Step 3: Build and test**

```
dotnet build MSG.BlazorApp.slnx
dotnet test MSG.BlazorApp.slnx
```

Expected: Build succeeded, all tests pass.

- [ ] **Step 4: Commit**

```
git add src/MSG.BlazorApp.Web/Components/Pages/Profile/
git commit -m "feat(localization): add language picker to profile settings and wire culture cookie reload"
```

---

## Self-Review

**Spec coverage check:**
- ✅ Approach A (Cookie + Middleware) — Task 2
- ✅ `SupportedCultures` constant — Task 1
- ✅ `CultureCode` on `UserSettingsDto` + `UpdateSettingsRequest` — Task 1
- ✅ `SharedResource` marker + `.resx` files in Contracts — Task 1
- ✅ `AddLocalization()` without `ResourcesPath` — Task 2
- ✅ `UseRequestLocalization` with `CookieRequestCultureProvider` only — Task 2
- ✅ `blazorCulture.set(value)` JS — Task 3
- ✅ AdminLayout syncs cookie on login — Task 3
- ✅ FluentValidation built-in messages: remove overrides — Task 4
- ✅ FluentValidation custom messages via `IStringLocalizer` — Task 4
- ✅ `UpdateSettingsRequestValidator` — Task 4
- ✅ Auth pages localized — Task 5
- ✅ Admin + NavMenu localized — Task 6
- ✅ UserProfile language picker + JS reload — Task 7
- ✅ Tests: `SupportedCulturesTests`, serializer round-trip, `UpdateSettingsRequestValidatorTests` — Task 1 + 4

**Type consistency:**
- `L["Key"]` used in markup — ✅ consistent across all tasks
- `MockHelpers.CreateLocalizer()` used in all validator tests that need it — ✅
- `_settingsModel.CultureCode` populated in `OnInitializedAsync` — ✅ mirrors all other settings fields
- `blazorCulture.set` called in both AdminLayout (Task 3) and UserProfile (Task 7) — ✅ same JS function name
