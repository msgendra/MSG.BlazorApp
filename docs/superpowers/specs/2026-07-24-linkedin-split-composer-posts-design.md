# LinkedIn: Split Composer and Post History into Independent Pages

## 1. Problem

`Components/Pages/Features/LinkedIn/Composer.razor` currently bundles two
distinct concerns on one route (`/admin/linkedin/composer`): the publish
form (create a new post) and the post history table (list + delete). Every
other list-oriented feature in this app (e.g. `ItemList.razor` /
`ItemForm.razor` at `/catalog/items` and `/catalog/items/new`) keeps these
as two independent pages: a list page reached from the nav menu, with a
"New" button that navigates to a separate create page. The LinkedIn feature
should follow the same pattern.

## 2. Routes and Files

| Concern | File | Route | Permission |
|---|---|---|---|
| Post history (list) | `Posts.razor` / `Posts.razor.cs` (new) | `/admin/linkedin/posts` | `Permission:LinkedIn.View` |
| Publish form (create) | `Composer.razor` / `Composer.razor.cs` (existing, trimmed) | `/admin/linkedin/composer` (unchanged) | `Permission:LinkedIn.View` |

`Posts.razor` becomes the page the nav menu links to. `Composer.razor` is
reached only via the "New Post" button on `Posts.razor` — it is no longer
directly linked from the nav, matching how `/catalog/items/new` isn't
linked from the nav either.

## 3. Posts.razor (new)

Moves verbatim from the current `Composer.razor`/`.razor.cs`:
- The history `MudTable` (`_table`, `ServerReload`, columns, `NoRecordsContent`, `PagerContent`)
- `DeletePost` (confirm dialog + `_postService.DeleteAsync` + reload)
- The `_postService` resolution (`ServiceProvider.GetService<ILinkedInPostService>()`) and `_featureDisabled` gate

Adds, following `ItemList.razor`'s exact layout (`MudGrid` header row, right-aligned button cell):

```razor
<AuthorizeView Policy="Permission:LinkedIn.Add">
    <MudButton Variant="Variant.Filled" Color="Color.Primary"
               StartIcon="@Icons.Material.Filled.Add"
               OnClick="@(() => Navigation.NavigateTo("/admin/linkedin/composer"))">
        @L["LinkedIn.Posts.NewPost"]
    </MudButton>
</AuthorizeView>
```

Page title/heading uses a new resx key `LinkedIn.Posts.Title` (e.g. "LinkedIn Posts").

## 4. Composer.razor (trimmed)

Keeps: the publish form, `_connectionService` resolution, `_connections`
list, `ToggleConnection`, `OnImageSelected`/`OnImageCleared`, `_request`,
`_imageUploadKey`, `Publish`. `ILinkedInPostService` stays as a dependency
here too — `Publish` calls `_postService!.PublishAsync(_request)`, which is
unrelated to the history table. The `_featureDisabled` gate (`_postService
is null || _connectionService is null`) is unchanged.

Removes: `_table`, `ServerReload`, `DeletePost`, and the history table
markup — only the history-table-specific members (`GetPagedAsync` via
`ServerReload`, `DeleteAsync` via `DeletePost`) move to `Posts.razor`.

Behavior change on success: `Publish` currently resets `_request`,
increments `_imageUploadKey`, and reloads `_table` in place. Since the table
no longer lives on this page, on success `Publish` instead navigates to
`/admin/linkedin/posts` (`Navigation.NavigateTo("/admin/linkedin/posts")`)
so the user immediately sees the new row in history. On failure, the form
stays as-is (no navigation), same as today.

## 5. NavMenu.razor

Current:
```razor
<MudNavLink Href="/admin/linkedin/composer" Icon="@Icons.Material.Filled.PostAdd" Match="NavLinkMatch.Prefix">
    @L["Nav.LinkedInComposer"]
</MudNavLink>
```

Becomes:
```razor
<MudNavLink Href="/admin/linkedin/posts" Icon="@Icons.Material.Filled.PostAdd" Match="NavLinkMatch.Prefix">
    @L["Nav.LinkedInPosts"]
</MudNavLink>
```

`Nav.LinkedInComposer` resx key is replaced by a new `Nav.LinkedInPosts` key
(not kept as an alias — nothing else references the old key). The
Connections nav entry is unaffected.

## 6. Localization

New resx keys (both `SharedResource.resx` and `SharedResource.en-US.resx`,
default culture is `es`):
- `Nav.LinkedInPosts` — replaces `Nav.LinkedInComposer` (old key removed from both resx files)
- `LinkedIn.Posts.Title` — page heading for the list page
- `LinkedIn.Posts.NewPost` — New Post button text

All other existing `LinkedIn.Composer.*` keys (history table columns,
delete dialog text, no-records text) are reused as-is on `Posts.razor` —
not renamed, since renaming every key would be pure churn with no
behavioral or clarity benefit.

## 7. Out of Scope

- No changes to `ILinkedInPostService`, `ILinkedInConnectionService`, or
  any Application/Infrastructure/Domain code — this is a Web-layer-only
  page split.
- No new permission is introduced. `Permission:LinkedIn.Add` already exists
  and is reused for the New Post button (consistent with `ItemList.razor`
  gating its New button on `Permission:Items.Add`).
- No changes to the Connections page.
- No route redirect/alias from the old `/admin/linkedin/composer` list
  behavior — anyone with the composer URL bookmarked now lands directly on
  the create form, which is the intended new meaning of that route.

## 8. Testing

This is a Blazor page/markup reorganization with no new business logic —
consistent with the rest of this codebase's convention (documented in
`.claude/memory/project_linkedin_integration.md`: "No Blazor component
tests exist anywhere in this codebase"), verification is build success +
manual click-through: navigate to Posts via the nav menu, click New Post,
publish, confirm redirect back to Posts with the new row visible, delete a
row from Posts.
