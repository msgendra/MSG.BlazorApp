# LinkedIn Posts External View Links Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** On `Posts.razor`, add an explanatory note plus up to two links (one per active connection type) that open the real LinkedIn post history for that account in a new browser tab — because the LinkedIn API cannot read existing posts back for this self-serve app.

**Architecture:** Expose `AuthorUrn` (a non-secret identifier already stored on the entity) through `LinkedInConnectionDto`. `Posts.razor.cs` fetches active connections via the existing `ILinkedInConnectionService`, derives a Personal-active flag and an Organization posts URL (parsed from `AuthorUrn`), and renders conditional `MudLink`s with `Target="_blank"`.

**Tech Stack:** Blazor Server (.NET 10), MudBlazor 9.x, `IStringLocalizer<SharedResource>`, EF Core.

## Global Constraints

- All user-facing strings go through `.resx` keys in both `SharedResource.resx` (es, default) and `SharedResource.en-US.resx` — never inline strings.
- `[Inject] private IServiceProvider ServiceProvider` + `ServiceProvider.GetService<T>()` for feature-flagged services (never a direct `[Inject]` of a possibly-unregistered service).
- `Target="_blank"` on `MudLink` is this codebase's existing convention for "open in a new tab" (already used for `LinkedIn.Composer.ViewOnLinkedIn` in the history table) — no JS interop needed.
- No Blazor component tests exist in this codebase (no bUnit) — verification is build success + manual click-through.
- `LinkedInConnection.AuthorUrn` format is fixed and already in production: `urn:li:person:{sub}` for Personal, `urn:li:organization:{numericPageId}` for Organization (`LinkedInConnectionService.cs:93,98`). The numeric Organization ID is always the substring after the final `:`.

---

### Task 1: Expose AuthorUrn on LinkedInConnectionDto

**Files:**
- Modify: `src/MSG.BlazorApp.Contracts/LinkedIn/LinkedInConnectionDto.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInConnectionService.cs:141-148`

**Interfaces:**
- Produces: `LinkedInConnectionDto.AuthorUrn` (string, non-nullable, defaults to `string.Empty`) — consumed by Task 2's `Posts.razor.cs`.

- [ ] **Step 1: Add the `AuthorUrn` property to the DTO**

In `src/MSG.BlazorApp.Contracts/LinkedIn/LinkedInConnectionDto.cs`, the full file becomes:

```csharp
namespace MSG.BlazorApp.Contracts.LinkedIn;

public class LinkedInConnectionDto
{
    public int Id { get; init; }
    public string ConnectionType { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public DateTimeOffset AccessTokenExpiresAt { get; init; }
    public string AuthorUrn { get; init; } = string.Empty;
}
```

- [ ] **Step 2: Include it in the `GetConnectionsAsync` projection**

In `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInConnectionService.cs`, find (around line 141):

```csharp
                .Select(c => new LinkedInConnectionDto
                {
                    Id = c.Id,
                    ConnectionType = c.ConnectionType.ToString(),
                    DisplayName = c.DisplayName,
                    IsActive = c.IsActive,
                    AccessTokenExpiresAt = c.AccessTokenExpiresAt
                })
```

Replace with:

```csharp
                .Select(c => new LinkedInConnectionDto
                {
                    Id = c.Id,
                    ConnectionType = c.ConnectionType.ToString(),
                    DisplayName = c.DisplayName,
                    IsActive = c.IsActive,
                    AccessTokenExpiresAt = c.AccessTokenExpiresAt,
                    AuthorUrn = c.AuthorUrn
                })
```

- [ ] **Step 3: Build to confirm the projection compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with no new errors.

- [ ] **Step 4: Run the full test suite**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: All tests pass (355/355 baseline — this is a plain scalar addition to an existing projection, no existing test asserts the exact shape of `LinkedInConnectionDto`, so no test should break).

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/LinkedIn/LinkedInConnectionDto.cs src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInConnectionService.cs
git commit -m "feat: expose AuthorUrn on LinkedInConnectionDto"
```

---

### Task 2: Add localization keys for the new notice and links

**Files:**
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`

**Interfaces:**
- Produces: resx keys `LinkedIn.Posts.ReadLimitationNotice`, `LinkedIn.Posts.ViewPersonalPostsLink`, `LinkedIn.Posts.ViewOrganizationPostsLink` — consumed by Task 3's `Posts.razor`.

- [ ] **Step 1: Add the three keys to the default (es) resx**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, immediately after the existing `LinkedIn.Posts.NewPost` entry (around line 1478):

```xml
  <data name="LinkedIn.Posts.NewPost" xml:space="preserve">
    <value>Nueva Publicación</value>
  </data>
```

Add directly after it:

```xml
  <data name="LinkedIn.Posts.ReadLimitationNotice" xml:space="preserve">
    <value>La API de LinkedIn no permite leer publicaciones existentes. Usá estos enlaces para verlas directamente en LinkedIn.</value>
  </data>
  <data name="LinkedIn.Posts.ViewPersonalPostsLink" xml:space="preserve">
    <value>Ver publicaciones personales en LinkedIn</value>
  </data>
  <data name="LinkedIn.Posts.ViewOrganizationPostsLink" xml:space="preserve">
    <value>Ver publicaciones de la organización en LinkedIn</value>
  </data>
```

- [ ] **Step 2: Add the three keys to the en-US resx**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`, immediately after the existing `LinkedIn.Posts.NewPost` entry (around line 1478):

```xml
  <data name="LinkedIn.Posts.NewPost" xml:space="preserve">
    <value>New Post</value>
  </data>
```

Add directly after it:

```xml
  <data name="LinkedIn.Posts.ReadLimitationNotice" xml:space="preserve">
    <value>LinkedIn's API does not allow reading existing posts back. Use these links to view them directly on LinkedIn.</value>
  </data>
  <data name="LinkedIn.Posts.ViewPersonalPostsLink" xml:space="preserve">
    <value>View Personal posts on LinkedIn</value>
  </data>
  <data name="LinkedIn.Posts.ViewOrganizationPostsLink" xml:space="preserve">
    <value>View Organization posts on LinkedIn</value>
  </data>
```

- [ ] **Step 3: Build to confirm the resx files are well-formed**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git commit -m "feat: add localization keys for LinkedIn Posts external view links"
```

---

### Task 3: Fetch connections and derive link data in Posts.razor.cs

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Posts.razor.cs`

**Interfaces:**
- Consumes: `ILinkedInConnectionService.GetConnectionsAsync(CancellationToken ct = default)` returning `ServiceResult<IReadOnlyList<LinkedInConnectionDto>>` (already exists, unchanged signature), `LinkedInConnectionDto.AuthorUrn` (Task 1).
- Produces: `_personalConnectionActive` (bool), `_organizationPostsUrl` (string?) — consumed by Task 4's `Posts.razor` markup.

- [ ] **Step 1: Replace the full contents of `Posts.razor.cs`**

```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Features.LinkedIn;

public partial class Posts
{
    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private ILinkedInPostService? _postService;
    private ILinkedInConnectionService? _connectionService;
    private bool _featureDisabled;

    private MudTable<LinkedInPostDto> _table = default!;
    private bool _personalConnectionActive;
    private string? _organizationPostsUrl;

    protected override async Task OnInitializedAsync()
    {
        _postService = ServiceProvider.GetService<ILinkedInPostService>();
        _connectionService = ServiceProvider.GetService<ILinkedInConnectionService>();
        if (_postService is null || _connectionService is null)
        {
            _featureDisabled = true;
            return;
        }

        var result = await _connectionService.GetConnectionsAsync();
        if (!result.Success) return;

        _personalConnectionActive = result.Data!.Any(c =>
            c.ConnectionType == nameof(LinkedInConnectionType.Personal) && c.IsActive);

        var organizationConnection = result.Data!.FirstOrDefault(c =>
            c.ConnectionType == nameof(LinkedInConnectionType.Organization) && c.IsActive);
        if (organizationConnection is not null)
        {
            var organizationId = organizationConnection.AuthorUrn[(organizationConnection.AuthorUrn.LastIndexOf(':') + 1)..];
            _organizationPostsUrl = $"https://www.linkedin.com/company/{organizationId}/posts/";
        }
    }

    private async Task DeletePost(LinkedInPostDto post)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["LinkedIn.Composer.DeleteConfirmTitle"],
            string.Format(L["LinkedIn.Composer.DeleteConfirmMessage"], post.ConnectionDisplayName),
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed != true) return;

        var result = await _postService!.DeleteAsync(post.Id);
        if (result.Success)
        {
            Notification.ShowSuccess(L["LinkedIn.Composer.DeleteSuccess"]);
            await _table.ReloadServerData();
        }
        else
        {
            Notification.ShowError(result.Message ?? L["LinkedIn.Composer.DeleteError"]);
        }
    }

    private async Task<TableData<LinkedInPostDto>> ServerReload(TableState state, CancellationToken ct)
    {
        try
        {
            var request = new PagedLinkedInPostRequest
            {
                Page = state.Page,
                PageSize = state.PageSize,
                SortLabel = "PublishedAt",
                SortAscending = false
            };

            var result = await _postService!.GetPagedAsync(request, ct);
            if (!result.Success)
                return new TableData<LinkedInPostDto> { Items = [], TotalItems = 0 };

            return new TableData<LinkedInPostDto>
            {
                Items = result.Data?.Items ?? [],
                TotalItems = result.Data?.TotalCount ?? 0
            };
        }
        catch (OperationCanceledException)
        {
            return new TableData<LinkedInPostDto> { Items = [], TotalItems = 0 };
        }
    }
}
```

Note: `nameof(LinkedInConnectionType.Personal)`/`nameof(LinkedInConnectionType.Organization)`
matches the string comparison convention already used elsewhere in this
feature (e.g. `Composer.razor.cs`'s connection filtering), rather than
parsing `ConnectionType` back into the enum.

- [ ] **Step 2: Build to confirm it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with no new errors.

- [ ] **Step 3: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Posts.razor.cs
git commit -m "feat: derive LinkedIn Posts external view links from active connections"
```

---

### Task 4: Render the notice and links in Posts.razor

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Posts.razor`

**Interfaces:**
- Consumes: `_personalConnectionActive` (bool), `_organizationPostsUrl` (string?) from Task 3; resx keys `LinkedIn.Posts.ReadLimitationNotice`, `LinkedIn.Posts.ViewPersonalPostsLink`, `LinkedIn.Posts.ViewOrganizationPostsLink` from Task 2.

- [ ] **Step 1: Insert the notice and links after the header MudGrid**

In `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Posts.razor`, find:

```razor
    </MudGrid>

    <MudText Typo="Typo.h5" Class="mb-2">@L["LinkedIn.Composer.HistoryTitle"]</MudText>
```

Replace with:

```razor
    </MudGrid>

    <MudText Typo="Typo.body2" Class="mb-2">@L["LinkedIn.Posts.ReadLimitationNotice"]</MudText>
    @if (_personalConnectionActive)
    {
        <MudLink Href="https://www.linkedin.com/in/me/recent-activity/all/" Target="_blank" Class="d-block">
            @L["LinkedIn.Posts.ViewPersonalPostsLink"]
        </MudLink>
    }
    @if (_organizationPostsUrl is not null)
    {
        <MudLink Href="@_organizationPostsUrl" Target="_blank" Class="d-block mb-4">
            @L["LinkedIn.Posts.ViewOrganizationPostsLink"]
        </MudLink>
    }

    <MudText Typo="Typo.h5" Class="mb-2">@L["LinkedIn.Composer.HistoryTitle"]</MudText>
```

- [ ] **Step 2: Build to confirm it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with no new errors.

- [ ] **Step 3: Run the full test suite**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: All tests pass (355/355 — no Blazor component tests exist in this codebase, so this confirms no regression in unrelated layers).

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Posts.razor
git commit -m "feat: show LinkedIn Posts external view links for active connections"
```

- [ ] **Step 5: Manual click-through verification**

Run: `dotnet run --project src/MSG.BlazorApp.Web`

1. With no active LinkedIn connections, open `/admin/linkedin/posts`: confirm only the explanatory notice shows, no links.
2. With an active Personal connection, confirm the "View Personal posts on LinkedIn" link appears and opens `linkedin.com/in/me/recent-activity/all/` in a new tab.
3. With an active Organization connection, confirm the "View Organization posts on LinkedIn" link appears with the correct numeric Page ID in the URL and opens in a new tab.
4. With both active, confirm both lines appear stacked.

Stop the app after verification (Ctrl+C).

---

## Plan Self-Review Notes

- **Spec coverage:** All 9 spec sections map to tasks — DTO field (Task 1), resx keys (Task 2), code-behind derivation (Task 3), markup (Task 4), manual verification (Task 4 Step 5). Out-of-scope items are simply not touched.
- **Type consistency checked:** `LinkedInConnectionDto.AuthorUrn`, `ILinkedInConnectionService.GetConnectionsAsync`, `LinkedInConnectionType` enum values all match their existing definitions.
- **No placeholders:** every step has complete, runnable code.
