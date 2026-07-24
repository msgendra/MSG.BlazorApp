# LinkedIn Split Composer/Posts Pages Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Split the combined LinkedIn Composer page into two independent pages — a `Posts.razor` list page (post history + "New Post" button) and a trimmed `Composer.razor` create-only form page — matching the existing `ItemList.razor`/`ItemForm.razor` list+new pattern, with the nav menu updated to link to the list page.

**Architecture:** Pure Web-layer reorganization. No Application/Infrastructure/Domain changes. `Posts.razor` gets the history table, delete logic, and `ILinkedInPostService.GetPagedAsync`/`DeleteAsync` calls moved verbatim from `Composer.razor`. `Composer.razor` keeps the publish form and `ILinkedInPostService.PublishAsync`, and on success navigates to `/admin/linkedin/posts` instead of resetting in place. `NavMenu.razor`'s LinkedIn composer link is repointed to `/admin/linkedin/posts`.

**Tech Stack:** Blazor Server (.NET 10), MudBlazor 9.x, `IStringLocalizer<SharedResource>`.

## Global Constraints

- `@rendermode @(new InteractiveServerRenderMode())` on every page (per project convention) — full shorthand form, not `@rendermode InteractiveServer`.
- `[Inject] private IServiceProvider ServiceProvider` + `ServiceProvider.GetService<T>()` for feature-flagged services (never a direct `[Inject]` of a possibly-unregistered service) — this project's established pattern for removable-feature pages, since `[Inject]` resolves before `OnInitializedAsync` and would throw before the flag check can run.
- New button on a list page: `AuthorizeView Policy="Permission:{Feature}.Add"` wrapping a `MudButton Variant="Variant.Filled" Color="Color.Primary" StartIcon="@Icons.Material.Filled.Add"`, placed in a right-aligned `MudItem` inside the header `MudGrid` — copy `ItemList.razor`'s exact layout (`src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemList.razor:26-35`).
- All user-facing strings go through `.resx` keys in both `SharedResource.resx` (es, default) and `SharedResource.en-US.resx` — never inline strings.
- No Blazor component tests exist in this codebase (no bUnit) — verification is build success + manual click-through, per `.claude/memory/project_linkedin_integration.md`.
- Existing `LinkedIn.Composer.*` resx keys for history/delete/table text are reused as-is on `Posts.razor` (not renamed) — only `Nav.LinkedInComposer` is replaced (by `Nav.LinkedInPosts`), and two new keys are added (`LinkedIn.Posts.Title`, `LinkedIn.Posts.NewPost`).

---

### Task 1: Add new localization keys and replace the old nav key

**Files:**
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`

**Interfaces:**
- Produces: resx keys `Nav.LinkedInPosts`, `LinkedIn.Posts.Title`, `LinkedIn.Posts.NewPost` (consumed by Task 2's `Posts.razor` and Task 4's `NavMenu.razor`). Removes key `Nav.LinkedInComposer` from both files (no longer referenced anywhere after Task 4).

- [ ] **Step 1: Replace `Nav.LinkedInComposer` with `Nav.LinkedInPosts` in the default (es) resx**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, find (around line 1470):

```xml
  <data name="Nav.LinkedInComposer" xml:space="preserve">
    <value>Publicar</value>
  </data>
```

Replace with:

```xml
  <data name="Nav.LinkedInPosts" xml:space="preserve">
    <value>Publicaciones</value>
  </data>
```

- [ ] **Step 2: Add `LinkedIn.Posts.Title` and `LinkedIn.Posts.NewPost` to the default (es) resx**

In the same file, immediately before the closing `</root>` tag (after the `Nav.LinkedInPosts` entry from Step 1), add:

```xml
  <data name="LinkedIn.Posts.Title" xml:space="preserve">
    <value>Publicaciones de LinkedIn</value>
  </data>
  <data name="LinkedIn.Posts.NewPost" xml:space="preserve">
    <value>Nueva Publicación</value>
  </data>
```

- [ ] **Step 3: Replace `Nav.LinkedInComposer` with `Nav.LinkedInPosts` in the en-US resx**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`, find (around line 1470):

```xml
  <data name="Nav.LinkedInComposer" xml:space="preserve">
    <value>Composer</value>
  </data>
```

Replace with:

```xml
  <data name="Nav.LinkedInPosts" xml:space="preserve">
    <value>Posts</value>
  </data>
```

- [ ] **Step 4: Add `LinkedIn.Posts.Title` and `LinkedIn.Posts.NewPost` to the en-US resx**

In the same file, immediately before the closing `</root>` tag (after the `Nav.LinkedInPosts` entry from Step 3), add:

```xml
  <data name="LinkedIn.Posts.Title" xml:space="preserve">
    <value>LinkedIn Posts</value>
  </data>
  <data name="LinkedIn.Posts.NewPost" xml:space="preserve">
    <value>New Post</value>
  </data>
```

- [ ] **Step 5: Build to confirm the resx files are well-formed**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds (resx compiles as an embedded resource; no XML errors). Note: `NavMenu.razor` and `Composer.razor` still reference the now-removed `Nav.LinkedInComposer` key at this point — that's fine, `IStringLocalizer` indexer lookups are not compile-time checked, so the build will still succeed. Task 4 fixes the actual usage.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git commit -m "feat: add LinkedIn Posts page localization keys"
```

---

### Task 2: Create the Posts.razor list page

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Posts.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Posts.razor.cs`

**Interfaces:**
- Consumes: `ILinkedInPostService.GetPagedAsync(PagedLinkedInPostRequest, CancellationToken)` returning `ServiceResult<PagedResult<LinkedInPostDto>>` (via `result.Data.Items` / `result.Data.TotalCount`), `ILinkedInPostService.DeleteAsync(int, CancellationToken)` returning `ServiceResult` — both already exist in `MSG.BlazorApp.Application.Features.LinkedIn.ILinkedInPostService` (unchanged).
- Consumes: resx keys `LinkedIn.Posts.Title`, `LinkedIn.Posts.NewPost` (Task 1), and the existing `LinkedIn.Composer.HistoryTitle`, `LinkedIn.Composer.Column*`, `LinkedIn.Composer.ViewOnLinkedIn`, `LinkedIn.Composer.NoRecords`, `LinkedIn.Composer.DeleteConfirm*`, `LinkedIn.Composer.DeleteSuccess`, `LinkedIn.Composer.DeleteError`, `LinkedIn.FeatureDisabled`, `Common.Delete`, `Common.Cancel`.
- Produces: route `/admin/linkedin/posts` (consumed by Task 4's `NavMenu.razor` and Task 3's `Composer.razor` post-publish redirect).

- [ ] **Step 1: Create `Posts.razor`**

```razor
@page "/admin/linkedin/posts"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize(Policy = "Permission:LinkedIn.View")]
@using MSG.BlazorApp.Contracts.LinkedIn

<AppPageTitle Title="@L["LinkedIn.Posts.Title"]" />

@if (_featureDisabled)
{
    <MudAlert Severity="Severity.Info" Class="mt-4">@L["LinkedIn.FeatureDisabled"]</MudAlert>
}
else
{
    <MudGrid Class="mb-4" Spacing="2">
        <MudItem xs="12" sm="6">
            <MudText Typo="Typo.h4">@L["LinkedIn.Posts.Title"]</MudText>
        </MudItem>
        <MudItem xs="12" sm="6" Class="d-flex justify-end align-center">
            <AuthorizeView Policy="Permission:LinkedIn.Add">
                <MudButton Variant="Variant.Filled"
                           Color="Color.Primary"
                           StartIcon="@Icons.Material.Filled.Add"
                           OnClick="@(() => Navigation.NavigateTo("/admin/linkedin/composer"))">
                    @L["LinkedIn.Posts.NewPost"]
                </MudButton>
            </AuthorizeView>
        </MudItem>
    </MudGrid>

    <MudText Typo="Typo.h5" Class="mb-2">@L["LinkedIn.Composer.HistoryTitle"]</MudText>
    <MudTable @ref="_table" T="LinkedInPostDto" ServerData="ServerReload" Dense="true" Hover="true">
        <HeaderContent>
            <MudTh>@L["LinkedIn.Composer.ColumnConnection"]</MudTh>
            <MudTh>@L["LinkedIn.Composer.ColumnCommentary"]</MudTh>
            <MudTh>@L["LinkedIn.Composer.ColumnStatus"]</MudTh>
            <MudTh>@L["LinkedIn.Composer.ColumnPublishedAt"]</MudTh>
            <MudTh></MudTh>
        </HeaderContent>
        <RowTemplate>
            <MudTd>@context.ConnectionDisplayName</MudTd>
            <MudTd Style="max-width:400px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">@context.Commentary</MudTd>
            <MudTd>
                <MudChip T="string" Color="@(context.Status == "Published" ? Color.Success : Color.Error)" Size="Size.Small">
                    @context.Status
                </MudChip>
            </MudTd>
            <MudTd>@context.PublishedAt.ToString("yyyy-MM-dd HH:mm")</MudTd>
            <MudTd>
                @if (!string.IsNullOrEmpty(context.LinkedInPostUrl))
                {
                    <MudLink Href="@context.LinkedInPostUrl" Target="_blank">@L["LinkedIn.Composer.ViewOnLinkedIn"]</MudLink>
                }
                <AuthorizeView Policy="Permission:LinkedIn.Delete" Context="deleteCtx">
                    <MudIconButton Icon="@Icons.Material.Filled.Delete"
                                   Color="Color.Error"
                                   Size="Size.Small"
                                   OnClick="@(() => DeletePost(context))" />
                </AuthorizeView>
            </MudTd>
        </RowTemplate>
        <NoRecordsContent>
            <MudText Class="pa-4">@L["LinkedIn.Composer.NoRecords"]</MudText>
        </NoRecordsContent>
        <PagerContent>
            <MudTablePager PageSizeOptions="new int[] { 25, 50, 100 }" />
        </PagerContent>
    </MudTable>
}
```

- [ ] **Step 2: Create `Posts.razor.cs`**

```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Contracts.Localization;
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
    private bool _featureDisabled;

    private MudTable<LinkedInPostDto> _table = default!;

    protected override void OnInitialized()
    {
        _postService = ServiceProvider.GetService<ILinkedInPostService>();
        if (_postService is null)
        {
            _featureDisabled = true;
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

- [ ] **Step 3: Build to confirm the new page compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with no new errors.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Posts.razor src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Posts.razor.cs
git commit -m "feat: add LinkedIn Posts list page with history table and New Post button"
```

---

### Task 3: Trim Composer.razor to a create-only form and redirect to Posts on publish

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Composer.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Composer.razor.cs`

**Interfaces:**
- Consumes: route `/admin/linkedin/posts` (Task 2) for the post-publish redirect.
- Produces: `Composer.razor` route `/admin/linkedin/composer` is unchanged; still the target of `Posts.razor`'s New Post button (Task 2).

- [ ] **Step 1: Replace `Composer.razor` with the trimmed form-only markup**

Replace the entire contents of `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Composer.razor` with:

```razor
@page "/admin/linkedin/composer"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize(Policy = "Permission:LinkedIn.View")]
@using MSG.BlazorApp.Contracts.LinkedIn

<AppPageTitle Title="@L["LinkedIn.Composer.Title"]" />

@if (_featureDisabled)
{
    <MudAlert Severity="Severity.Info" Class="mt-4">@L["LinkedIn.FeatureDisabled"]</MudAlert>
}
else
{
    <MudText Typo="Typo.h4" Class="mb-4">@L["LinkedIn.Composer.Title"]</MudText>

    <MudPaper Elevation="2" Class="pa-4 mb-4">
        <EditForm Model="_request" OnValidSubmit="Publish">
            <FluentValidationValidator />

            <MudTextField T="string" @bind-Value="_request.Commentary" Label="@L["LinkedIn.Composer.CommentaryLabel"]"
                          Lines="6" Counter="3000" MaxLength="3000" Immediate="true" />
            <ValidationMessage For="@(() => _request.Commentary)" />

            <MudTextField T="string?" @bind-Value="_request.ArticleUrl" Label="@L["LinkedIn.Composer.ArticleUrlLabel"]" Class="mt-3" />
            <ValidationMessage For="@(() => _request.ArticleUrl)" />

            <div class="mt-3">
                <MultimediaUpload @key="_imageUploadKey"
                                  Mode="UploadMode.Button"
                                  MaxFileSize="MaxImageSizeBytes"
                                  FileSelected="OnImageSelected"
                                  FileCleared="OnImageCleared" />
            </div>

            <MudText Typo="Typo.subtitle2" Class="mt-3">@L["LinkedIn.Composer.TargetsLabel"]</MudText>
            @foreach (var connection in _connections)
            {
                <MudCheckBox T="bool" Value="_request.ConnectionIds.Contains(connection.Id)"
                             ValueChanged="@((bool v) => ToggleConnection(connection.Id, v))"
                             Label="@connection.DisplayName" />
            }
            <ValidationMessage For="@(() => _request.ConnectionIds)" />

            <MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled" Color="Color.Primary" Class="mt-3">
                @L["LinkedIn.Composer.PublishButton"]
            </MudButton>
        </EditForm>
    </MudPaper>
}
```

- [ ] **Step 2: Replace `Composer.razor.cs` with the trimmed code-behind**

Replace the entire contents of `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Composer.razor.cs` with:

```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Features.LinkedIn;

public partial class Composer
{
    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private ILinkedInPostService? _postService;
    private ILinkedInConnectionService? _connectionService;
    private bool _featureDisabled;

    private const long MaxImageSizeBytes = 10 * 1024 * 1024;

    private CreateLinkedInPostRequest _request = new();
    private IReadOnlyList<Contracts.LinkedIn.LinkedInConnectionDto> _connections = [];
    private int _imageUploadKey;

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
        _connections = result.Success
            ? result.Data!.Where(c => c.IsActive).ToList()
            : [];
    }

    private void ToggleConnection(int connectionId, bool selected)
    {
        if (selected) _request.ConnectionIds.Add(connectionId);
        else _request.ConnectionIds.Remove(connectionId);
    }

    private async Task OnImageSelected(IBrowserFile file)
    {
        using var stream = file.OpenReadStream(maxAllowedSize: MaxImageSizeBytes);
        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream);
        _request.ImageBytes = memoryStream.ToArray();
        _request.ImageFileName = file.Name;
    }

    private void OnImageCleared()
    {
        _request.ImageBytes = null;
        _request.ImageFileName = null;
    }

    private async Task Publish()
    {
        var result = await _postService!.PublishAsync(_request);
        if (!result.Success)
        {
            Notification.ShowError(result.Message ?? L["LinkedIn.Composer.PublishPartialFailure"]);
            return;
        }

        var failedCount = result.Data!.Count(p => p.Status == "Failed");
        if (failedCount == 0)
            Notification.ShowSuccess(L["LinkedIn.Composer.PublishSuccess"]);
        else
            Notification.ShowError(L["LinkedIn.Composer.PublishPartialFailure"]);

        Navigation.NavigateTo("/admin/linkedin/posts");
    }
}
```

Note: `_imageUploadKey` is kept (still bound in the markup via `@key`) even
though nothing increments it anymore — it seeds `MultimediaUpload` with a
stable initial key. Since a successful publish now navigates away instead
of resetting in place, no reset-on-success logic is needed; a fresh
`Composer` instance is created if the user returns via the New Post button.

- [ ] **Step 3: Build to confirm the trimmed page compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with no new errors, no unused-field warnings for `_imageUploadKey` (it's still referenced in the markup).

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Composer.razor src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Composer.razor.cs
git commit -m "refactor: trim LinkedIn Composer to a create-only form, redirect to Posts on publish"
```

---

### Task 4: Repoint the nav menu to the Posts list page

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor:94-96`

**Interfaces:**
- Consumes: route `/admin/linkedin/posts` (Task 2), resx key `Nav.LinkedInPosts` (Task 1).

- [ ] **Step 1: Update the nav link**

In `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`, find:

```razor
                <MudNavLink Href="/admin/linkedin/composer" Icon="@Icons.Material.Filled.PostAdd" Match="NavLinkMatch.Prefix">
                    @L["Nav.LinkedInComposer"]
                </MudNavLink>
```

Replace with:

```razor
                <MudNavLink Href="/admin/linkedin/posts" Icon="@Icons.Material.Filled.PostAdd" Match="NavLinkMatch.Prefix">
                    @L["Nav.LinkedInPosts"]
                </MudNavLink>
```

- [ ] **Step 2: Build to confirm no remaining references to the removed key**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds. Then verify no other file references the removed key:

Run: `grep -rn "Nav.LinkedInComposer" src/`
Expected: No output (confirms the key removal in Task 1 has no dangling references).

- [ ] **Step 3: Run the full test suite**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: All tests pass (355/355 baseline — no test in this suite exercises Blazor pages directly, so this confirms no regression in unrelated layers).

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor
git commit -m "feat: point LinkedIn nav link to the Posts list page"
```

- [ ] **Step 5: Manual click-through verification**

Run: `dotnet run --project src/MSG.BlazorApp.Web`

1. Log in as admin, open the nav menu, confirm the LinkedIn entry now reads "Publicaciones"/"Posts" and links to `/admin/linkedin/posts`.
2. On the Posts page, confirm the history table renders and the "Nueva Publicación"/"New Post" button appears top-right.
3. Click New Post, confirm it navigates to `/admin/linkedin/composer` showing only the publish form (no history table).
4. Publish a test post, confirm it redirects back to `/admin/linkedin/posts` and the new row appears in the table.
5. Delete a row from the Posts page, confirm the confirm dialog and removal still work.

Stop the app after verification (Ctrl+C).

---

## Plan Self-Review Notes

- **Spec coverage:** All 8 spec sections map to tasks — routes/files (Tasks 2-3), Posts.razor content (Task 2), Composer.razor trim (Task 3), NavMenu (Task 4), localization (Task 1), out-of-scope items are simply not touched, testing approach (Task 4 Step 5).
- **Type consistency checked:** `LinkedInPostDto`, `PagedLinkedInPostRequest`, `ILinkedInPostService.GetPagedAsync`/`DeleteAsync`/`PublishAsync`, `CreateLinkedInPostRequest`, `LinkedInConnectionDto` all match their existing definitions verbatim (moved/reused, not re-typed).
- **No placeholders:** every step has complete, runnable code.
