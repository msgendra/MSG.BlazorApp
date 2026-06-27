# Item Categories Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add full CRUD management for `ItemCategory` — list page with server-side pagination, Create/Edit dialogs, Delete confirmation, thumbnail display, and a new Catalog nav section.

**Architecture:** Clean Architecture — Contracts → Application → Infrastructure → Web. The `ItemCategory` entity and its EF migration already exist; this plan covers only the Application, Infrastructure, and Web layers. Soft-delete and audit-trail are fully automatic via the existing EF interceptors.

**Tech Stack:** .NET 10, Blazor Server (InteractiveServerRenderMode), MudBlazor 9.x, EF Core + PostgreSQL (IDbContextFactory), FluentValidation via Blazored.FluentValidation, IStringLocalizer shared-resource pattern.

## Global Constraints

- All services inject `IDbContextFactory<AppDbContext>`, never `AppDbContext` directly
- All list queries use `.AsNoTracking()`
- `OperationCanceledException` is always rethrown — never wrapped in `ServiceResult.Fail`
- All services return `ServiceResult` or `ServiceResult<T>` — no exceptions propagate to UI
- All request properties carry `[Display(Name = "ItemCategories.FieldKey")]` for FluentValidation display names
- Per-page `@rendermode @(new InteractiveServerRenderMode())` — never global; shorthand may not resolve
- Dialog components have NO `@rendermode` — they inherit from the hosting page
- Razor files: markup only, no `@inject`, no `@code`. All logic in `.razor.cs` partial classes
- `[Inject]` properties always use `= default!` sentinel
- All user-facing strings in `.resx` — never hardcoded
- `ShowMessageBoxAsync` (not `ShowMessageBox`)
- `IMudDialogInstance` (not `MudDialogInstance`) for dialog cascading parameter
- Use `INotificationService` (never `ISnackbar` directly)
- All list pages use server-side pagination (`MudTable.ServerData`) — never `Items=`

---

## File Map

**Create:**
- `src/MSG.BlazorApp.Contracts/ItemCategories/ItemCategoryDto.cs`
- `src/MSG.BlazorApp.Contracts/ItemCategories/CreateItemCategoryRequest.cs`
- `src/MSG.BlazorApp.Contracts/ItemCategories/UpdateItemCategoryRequest.cs`
- `src/MSG.BlazorApp.Contracts/ItemCategories/PagedItemCategoryRequest.cs`
- `src/MSG.BlazorApp.Application/Interfaces/IItemCategoryService.cs`
- `src/MSG.BlazorApp.Application/Validators/CreateItemCategoryRequestValidator.cs`
- `src/MSG.BlazorApp.Application/Validators/UpdateItemCategoryRequestValidator.cs`
- `src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs`
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryList.razor`
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryList.razor.cs`
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor`
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor.cs`
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryEditDialog.razor`
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryEditDialog.razor.cs`
- `tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs`

**Modify:**
- `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs` — register `IItemCategoryService`
- `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx` — add ItemCategories + Nav.Catalog keys (ES)
- `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx` — same keys (EN)
- `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor` — add Catalog nav group

---

## Task 1: Contracts layer — DTOs and request types

**Files:**
- Create: `src/MSG.BlazorApp.Contracts/ItemCategories/ItemCategoryDto.cs`
- Create: `src/MSG.BlazorApp.Contracts/ItemCategories/CreateItemCategoryRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/ItemCategories/UpdateItemCategoryRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/ItemCategories/PagedItemCategoryRequest.cs`

**Interfaces:**
- Produces: `ItemCategoryDto`, `CreateItemCategoryRequest`, `UpdateItemCategoryRequest`, `PagedItemCategoryRequest` — used by all subsequent tasks

- [ ] **Step 1: Create `ItemCategoryDto.cs`**

```csharp
namespace MSG.BlazorApp.Contracts.ItemCategories;

public class ItemCategoryDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string? ImageUrl { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
```

- [ ] **Step 2: Create `CreateItemCategoryRequest.cs`**

```csharp
using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.ItemCategories;

public class CreateItemCategoryRequest
{
    [Display(Name = "ItemCategories.Name")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "ItemCategories.Description")]
    public string? Description { get; set; }

    [Display(Name = "ItemCategories.ImageUrl")]
    public string? ImageUrl { get; set; }
}
```

- [ ] **Step 3: Create `UpdateItemCategoryRequest.cs`**

```csharp
using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.ItemCategories;

public class UpdateItemCategoryRequest
{
    public int Id { get; set; }

    [Display(Name = "ItemCategories.Name")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "ItemCategories.Description")]
    public string? Description { get; set; }

    [Display(Name = "ItemCategories.ImageUrl")]
    public string? ImageUrl { get; set; }
}
```

- [ ] **Step 4: Create `PagedItemCategoryRequest.cs`**

```csharp
namespace MSG.BlazorApp.Contracts.ItemCategories;

public class PagedItemCategoryRequest
{
    public int Page { get; set; }
    public int PageSize { get; set; } = 25;
    public string? SortLabel { get; set; }
    public bool SortAscending { get; set; } = true;
    public string? Search { get; set; }
}
```

- [ ] **Step 5: Build to verify contracts compile**

```powershell
dotnet build src/MSG.BlazorApp.Contracts/MSG.BlazorApp.Contracts.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 6: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Contracts/ItemCategories/
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(contracts): add ItemCategory DTOs and request types"
```

---

## Task 2: Application layer — interface and validators

**Files:**
- Create: `src/MSG.BlazorApp.Application/Interfaces/IItemCategoryService.cs`
- Create: `src/MSG.BlazorApp.Application/Validators/CreateItemCategoryRequestValidator.cs`
- Create: `src/MSG.BlazorApp.Application/Validators/UpdateItemCategoryRequestValidator.cs`

**Interfaces:**
- Consumes: `ItemCategoryDto`, `CreateItemCategoryRequest`, `UpdateItemCategoryRequest`, `PagedItemCategoryRequest`, `ServiceResult<T>`, `PagedResult<T>` (all exist)
- Produces: `IItemCategoryService` interface — consumed by Task 3 (implementation), Task 6-8 (web pages)

- [ ] **Step 1: Create `IItemCategoryService.cs`**

```csharp
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.ItemCategories;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IItemCategoryService
{
    Task<ServiceResult<PagedResult<ItemCategoryDto>>> GetPagedAsync(PagedItemCategoryRequest request, CancellationToken ct = default);
    Task<ServiceResult<ItemCategoryDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult> CreateAsync(CreateItemCategoryRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdateItemCategoryRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
}
```

- [ ] **Step 2: Create `CreateItemCategoryRequestValidator.cs`**

```csharp
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class CreateItemCategoryRequestValidator : AbstractValidator<CreateItemCategoryRequest>
{
    public CreateItemCategoryRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(1000)
            .When(x => !string.IsNullOrEmpty(x.Description));

        RuleFor(x => x.ImageUrl)
            .Must(url => Uri.TryCreate(url, UriKind.Absolute, out _))
            .When(x => !string.IsNullOrEmpty(x.ImageUrl))
            .WithMessage(_ => localizer["Validation.InvalidUrl"]);
    }
}
```

- [ ] **Step 3: Create `UpdateItemCategoryRequestValidator.cs`**

```csharp
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateItemCategoryRequestValidator : AbstractValidator<UpdateItemCategoryRequest>
{
    public UpdateItemCategoryRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.Id)
            .GreaterThan(0);

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(1000)
            .When(x => !string.IsNullOrEmpty(x.Description));

        RuleFor(x => x.ImageUrl)
            .Must(url => Uri.TryCreate(url, UriKind.Absolute, out _))
            .When(x => !string.IsNullOrEmpty(x.ImageUrl))
            .WithMessage(_ => localizer["Validation.InvalidUrl"]);
    }
}
```

- [ ] **Step 4: Build Application layer**

```powershell
dotnet build src/MSG.BlazorApp.Application/MSG.BlazorApp.Application.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 5: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Application/Interfaces/IItemCategoryService.cs src/MSG.BlazorApp.Application/Validators/CreateItemCategoryRequestValidator.cs src/MSG.BlazorApp.Application/Validators/UpdateItemCategoryRequestValidator.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(application): add IItemCategoryService interface and validators"
```

---

## Task 3: Infrastructure — service implementation, DI registration, and tests

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`
- Create: `tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs`

**Interfaces:**
- Consumes: `IItemCategoryService`, `ItemCategoryDto`, `CreateItemCategoryRequest`, `UpdateItemCategoryRequest`, `PagedItemCategoryRequest`, `PagedResult<T>`, `ServiceResult<T>`, `AppDbContext`, `IDbContextFactory<AppDbContext>`, `ItemCategory` entity
- Produces: `ItemCategoryService` — registered as `IItemCategoryService`

- [ ] **Step 1: Write failing tests**

```csharp
// tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class ItemCategoryServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly ItemCategoryService _sut;

    public ItemCategoryServiceTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);
        _sut = new ItemCategoryService(new TestDbContextFactory(options, currentUser.Object));
    }

    public void Dispose() => _db.Dispose();

    private sealed class TestDbContextFactory(
        DbContextOptions<AppDbContext> options,
        ICurrentUserService currentUser) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options, currentUser);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default)
            => Task.FromResult(CreateDbContext());
    }

    private async Task SeedAsync(params ItemCategory[] categories)
    {
        _db.ItemCategories.AddRange(categories);
        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task GetPagedAsync_ReturnsCorrectPage()
    {
        await SeedAsync(
            new ItemCategory { Name = "A" },
            new ItemCategory { Name = "B" },
            new ItemCategory { Name = "C" },
            new ItemCategory { Name = "D" },
            new ItemCategory { Name = "E" });

        var result = await _sut.GetPagedAsync(new PagedItemCategoryRequest { Page = 0, PageSize = 2 });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(2);
        result.Data.TotalCount.Should().Be(5);
    }

    [Fact]
    public async Task GetPagedAsync_FiltersByName()
    {
        await SeedAsync(
            new ItemCategory { Name = "FooBar" },
            new ItemCategory { Name = "Baz" });

        var result = await _sut.GetPagedAsync(new PagedItemCategoryRequest { Page = 0, PageSize = 25, Search = "foo" });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(1);
        result.Data.Items[0].Name.Should().Be("FooBar");
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsDto()
    {
        var cat = new ItemCategory { Name = "Electronics", Description = "Desc", ImageUrl = "https://img.test/e.png" };
        await SeedAsync(cat);

        var result = await _sut.GetByIdAsync(cat.Id);

        result.Success.Should().BeTrue();
        result.Data!.Name.Should().Be("Electronics");
        result.Data.Description.Should().Be("Desc");
        result.Data.ImageUrl.Should().Be("https://img.test/e.png");
    }

    [Fact]
    public async Task GetByIdAsync_NotFound_ReturnsFail()
    {
        var result = await _sut.GetByIdAsync(9999);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task CreateAsync_PersistsEntity()
    {
        var request = new CreateItemCategoryRequest { Name = "Books", Description = "All books" };

        var result = await _sut.CreateAsync(request);

        result.Success.Should().BeTrue();
        var saved = await _db.ItemCategories.FirstOrDefaultAsync(x => x.Name == "Books");
        saved.Should().NotBeNull();
        saved!.Description.Should().Be("All books");
    }

    [Fact]
    public async Task UpdateAsync_MutatesEntity()
    {
        var cat = new ItemCategory { Name = "Old Name" };
        await SeedAsync(cat);

        var result = await _sut.UpdateAsync(new UpdateItemCategoryRequest
        {
            Id = cat.Id,
            Name = "New Name",
            Description = "Updated"
        });

        result.Success.Should().BeTrue();
        var updated = await _db.ItemCategories.FindAsync(cat.Id);
        updated!.Name.Should().Be("New Name");
        updated.Description.Should().Be("Updated");
    }

    [Fact]
    public async Task UpdateAsync_NotFound_ReturnsFail()
    {
        var result = await _sut.UpdateAsync(new UpdateItemCategoryRequest { Id = 9999, Name = "X" });

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task DeleteAsync_SoftDeletes()
    {
        var cat = new ItemCategory { Name = "ToDelete" };
        await SeedAsync(cat);
        var id = cat.Id;

        var result = await _sut.DeleteAsync(id);

        result.Success.Should().BeTrue();
        var deleted = await _db.ItemCategories
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == id);
        deleted.Should().NotBeNull();
        deleted!.IsDeleted.Should().BeTrue();
    }

    [Fact]
    public async Task DeleteAsync_NotFound_ReturnsFail()
    {
        var result = await _sut.DeleteAsync(9999);

        result.Success.Should().BeFalse();
    }
}
```

- [ ] **Step 2: Run tests — expect compile failure (service not yet implemented)**

```powershell
dotnet test tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj --filter "FullyQualifiedName~ItemCategoryServiceTests"
```

Expected: Build error — `ItemCategoryService` not found.

- [ ] **Step 3: Create `ItemCategoryService.cs`**

```csharp
using Microsoft.EntityFrameworkCore;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ItemCategoryService : IItemCategoryService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;

    public ItemCategoryService(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<ServiceResult<PagedResult<ItemCategoryDto>>> GetPagedAsync(
        PagedItemCategoryRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var query = db.ItemCategories.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(request.Search))
                query = query.Where(x => x.Name.Contains(request.Search));

            query = request.SortLabel switch
            {
                "Name" => request.SortAscending
                    ? query.OrderBy(x => x.Name)
                    : query.OrderByDescending(x => x.Name),
                "CreatedAt" => request.SortAscending
                    ? query.OrderBy(x => x.CreatedAt)
                    : query.OrderByDescending(x => x.CreatedAt),
                _ => query.OrderBy(x => x.Name)
            };

            var totalCount = await query.CountAsync(ct);
            var items = await query
                .Skip(request.Page * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToDto(x))
                .ToListAsync(ct);

            return ServiceResult<PagedResult<ItemCategoryDto>>.Ok(new PagedResult<ItemCategoryDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult<PagedResult<ItemCategoryDto>>.Fail(ex.Message); }
    }

    public async Task<ServiceResult<ItemCategoryDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var cat = await db.ItemCategories.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id, ct);
            if (cat is null)
                return ServiceResult<ItemCategoryDto>.Fail("Category not found.");

            return ServiceResult<ItemCategoryDto>.Ok(MapToDto(cat));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult<ItemCategoryDto>.Fail(ex.Message); }
    }

    public async Task<ServiceResult> CreateAsync(CreateItemCategoryRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            db.ItemCategories.Add(new ItemCategory
            {
                Name = request.Name,
                Description = request.Description,
                ImageUrl = request.ImageUrl
            });
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult.Fail(ex.Message); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdateItemCategoryRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var cat = await db.ItemCategories.FirstOrDefaultAsync(x => x.Id == request.Id, ct);
            if (cat is null)
                return ServiceResult.Fail("Category not found.");

            cat.Name = request.Name;
            cat.Description = request.Description;
            cat.ImageUrl = request.ImageUrl;
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult.Fail(ex.Message); }
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var cat = await db.ItemCategories.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (cat is null)
                return ServiceResult.Fail("Category not found.");

            db.ItemCategories.Remove(cat);
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult.Fail(ex.Message); }
    }

    private static ItemCategoryDto MapToDto(ItemCategory x) => new()
    {
        Id = x.Id,
        Name = x.Name,
        Description = x.Description,
        ImageUrl = x.ImageUrl,
        CreatedAt = x.CreatedAt,
        CreatedBy = x.CreatedBy
    };
}
```

- [ ] **Step 4: Register the service in `InfrastructureServiceExtensions.cs`**

Add this line alongside the other `AddScoped` registrations (after `IAuditLogService`):

```csharp
services.AddScoped<IItemCategoryService, ItemCategoryService>();
```

- [ ] **Step 5: Run tests — expect all green**

```powershell
dotnet test tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj --filter "FullyQualifiedName~ItemCategoryServiceTests"
```

Expected: 9 tests passed, 0 failed.

- [ ] **Step 6: Run full test suite**

```powershell
dotnet test MSG.BlazorApp.slnx
```

Expected: All tests pass.

- [ ] **Step 7: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(infrastructure): add ItemCategoryService with soft-delete and tests"
```

---

## Task 4: Localization keys

**Files:**
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`

**Interfaces:**
- Produces: resx keys used by Tasks 5–7 (`ItemCategories.*`, `Nav.Catalog`, `Nav.ItemCategories`)

- [ ] **Step 1: Add keys to `SharedResource.resx` (Spanish)**

Insert before the closing `</root>` tag:

```xml
  <!-- ItemCategories -->
  <data name="Nav.Catalog" xml:space="preserve"><value>Catálogo</value></data>
  <data name="Nav.ItemCategories" xml:space="preserve"><value>Categorías</value></data>
  <data name="ItemCategories.Title" xml:space="preserve"><value>Categorías de Ítems</value></data>
  <data name="ItemCategories.NewCategory" xml:space="preserve"><value>Nueva Categoría</value></data>
  <data name="ItemCategories.CreateTitle" xml:space="preserve"><value>Crear Categoría</value></data>
  <data name="ItemCategories.EditTitle" xml:space="preserve"><value>Editar Categoría</value></data>
  <data name="ItemCategories.ColumnThumbnail" xml:space="preserve"><value>Imagen</value></data>
  <data name="ItemCategories.ColumnName" xml:space="preserve"><value>Nombre</value></data>
  <data name="ItemCategories.ColumnDescription" xml:space="preserve"><value>Descripción</value></data>
  <data name="ItemCategories.ColumnCreatedAt" xml:space="preserve"><value>Creado</value></data>
  <data name="ItemCategories.ColumnActions" xml:space="preserve"><value>Acciones</value></data>
  <data name="ItemCategories.SearchPlaceholder" xml:space="preserve"><value>Buscar por nombre...</value></data>
  <data name="ItemCategories.Name" xml:space="preserve"><value>Nombre</value></data>
  <data name="ItemCategories.Description" xml:space="preserve"><value>Descripción</value></data>
  <data name="ItemCategories.ImageUrl" xml:space="preserve"><value>URL de Imagen</value></data>
  <data name="ItemCategories.DeleteConfirmTitle" xml:space="preserve"><value>Eliminar Categoría</value></data>
  <data name="ItemCategories.DeleteConfirmMessage" xml:space="preserve"><value>¿Eliminar "{0}"? Esta acción no se puede deshacer.</value></data>
  <data name="ItemCategories.LoadError" xml:space="preserve"><value>No se pudo cargar la categoría.</value></data>
  <data name="Msg.CategoryCreated" xml:space="preserve"><value>Categoría creada correctamente.</value></data>
  <data name="Msg.CategoryUpdated" xml:space="preserve"><value>Categoría actualizada correctamente.</value></data>
  <data name="Msg.CategoryDeleted" xml:space="preserve"><value>Categoría eliminada correctamente.</value></data>
```

- [ ] **Step 2: Add keys to `SharedResource.en-US.resx` (English)**

Insert before the closing `</root>` tag:

```xml
  <!-- ItemCategories -->
  <data name="Nav.Catalog" xml:space="preserve"><value>Catalog</value></data>
  <data name="Nav.ItemCategories" xml:space="preserve"><value>Item Categories</value></data>
  <data name="ItemCategories.Title" xml:space="preserve"><value>Item Categories</value></data>
  <data name="ItemCategories.NewCategory" xml:space="preserve"><value>New Category</value></data>
  <data name="ItemCategories.CreateTitle" xml:space="preserve"><value>Create Category</value></data>
  <data name="ItemCategories.EditTitle" xml:space="preserve"><value>Edit Category</value></data>
  <data name="ItemCategories.ColumnThumbnail" xml:space="preserve"><value>Image</value></data>
  <data name="ItemCategories.ColumnName" xml:space="preserve"><value>Name</value></data>
  <data name="ItemCategories.ColumnDescription" xml:space="preserve"><value>Description</value></data>
  <data name="ItemCategories.ColumnCreatedAt" xml:space="preserve"><value>Created</value></data>
  <data name="ItemCategories.ColumnActions" xml:space="preserve"><value>Actions</value></data>
  <data name="ItemCategories.SearchPlaceholder" xml:space="preserve"><value>Search by name...</value></data>
  <data name="ItemCategories.Name" xml:space="preserve"><value>Name</value></data>
  <data name="ItemCategories.Description" xml:space="preserve"><value>Description</value></data>
  <data name="ItemCategories.ImageUrl" xml:space="preserve"><value>Image URL</value></data>
  <data name="ItemCategories.DeleteConfirmTitle" xml:space="preserve"><value>Delete Category</value></data>
  <data name="ItemCategories.DeleteConfirmMessage" xml:space="preserve"><value>Delete "{0}"? This action cannot be undone.</value></data>
  <data name="ItemCategories.LoadError" xml:space="preserve"><value>Could not load the category.</value></data>
  <data name="Msg.CategoryCreated" xml:space="preserve"><value>Category created successfully.</value></data>
  <data name="Msg.CategoryUpdated" xml:space="preserve"><value>Category updated successfully.</value></data>
  <data name="Msg.CategoryDeleted" xml:space="preserve"><value>Category deleted successfully.</value></data>
```

- [ ] **Step 3: Build Contracts to verify resx is valid**

```powershell
dotnet build src/MSG.BlazorApp.Contracts/MSG.BlazorApp.Contracts.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Contracts/Localization/
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(localization): add ItemCategories and Nav.Catalog resx keys"
```

---

## Task 5: List page

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryList.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryList.razor.cs`

**Interfaces:**
- Consumes: `IItemCategoryService.GetPagedAsync`, `IItemCategoryService.DeleteAsync`, `ItemCategoryDto`, `PagedItemCategoryRequest`, `IMudDialogInstance`, `IDialogService`, `INotificationService`, `IStringLocalizer<SharedResource>`
- Produces: `/catalog/item-categories` route; opens `ItemCategoryCreateDialog` and `ItemCategoryEditDialog`

- [ ] **Step 1: Create `ItemCategoryList.razor`**

```razor
@page "/catalog/item-categories"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize(Roles = "Admin,Manager")]
@using MSG.BlazorApp.Contracts.ItemCategories

<AppPageTitle Title="@L["ItemCategories.Title"]" />

<div class="d-flex flex-column" style="height: calc(100dvh - 96px);">
    <MudText Typo="Typo.h4" Class="mb-4">@L["ItemCategories.Title"]</MudText>

    <MudPaper Elevation="2" Class="pa-4 d-flex flex-column" Style="flex: 1; min-height: 0; overflow: hidden;">
        <MudGrid Class="mb-3" Spacing="2">
            <MudItem xs="12" sm="6" md="4">
                <MudTextField T="string"
                              @bind-Value="_searchString"
                              Immediate="true"
                              DebounceInterval="400"
                              OnDebounceIntervalElapsed="@(() => _table.ReloadServerData())"
                              Placeholder="@L["ItemCategories.SearchPlaceholder"]"
                              Adornment="Adornment.Start"
                              AdornmentIcon="@Icons.Material.Filled.Search"
                              Variant="Variant.Outlined"
                              Margin="Margin.Dense"
                              FullWidth="true" />
            </MudItem>
            <MudItem xs="12" sm="6" md="8" Class="d-flex justify-end align-center">
                <MudButton Variant="Variant.Filled"
                           Color="Color.Primary"
                           StartIcon="@Icons.Material.Filled.Add"
                           OnClick="OpenCreateDialog">
                    @L["ItemCategories.NewCategory"]
                </MudButton>
            </MudItem>
        </MudGrid>

        <div style="flex: 1; min-height: 0;">
            <MudTable @ref="_table"
                      T="ItemCategoryDto"
                      ServerData="ServerReload"
                      Dense="true"
                      Hover="true"
                      FixedHeader="true"
                      FixedFooter="true"
                      Style="height: 100%;"
                      Height="calc(100% - 52px)">
                <HeaderContent>
                    <MudTh>@L["ItemCategories.ColumnThumbnail"]</MudTh>
                    <MudTh><MudTableSortLabel T="ItemCategoryDto" SortLabel="Name" InitialDirection="SortDirection.Ascending">@L["ItemCategories.ColumnName"]</MudTableSortLabel></MudTh>
                    <MudTh>@L["ItemCategories.ColumnDescription"]</MudTh>
                    <MudTh><MudTableSortLabel T="ItemCategoryDto" SortLabel="CreatedAt">@L["ItemCategories.ColumnCreatedAt"]</MudTableSortLabel></MudTh>
                    <MudTh>@L["ItemCategories.ColumnActions"]</MudTh>
                </HeaderContent>
                <RowTemplate>
                    <MudTd>
                        @if (!string.IsNullOrEmpty(context.ImageUrl))
                        {
                            <img src="@context.ImageUrl" alt="@context.Name"
                                 style="width:48px;height:48px;object-fit:cover;border-radius:4px;" />
                        }
                        else
                        {
                            <MudIcon Icon="@Icons.Material.Filled.Category"
                                     Style="width:48px;height:48px;" Color="Color.Default" />
                        }
                    </MudTd>
                    <MudTd>@context.Name</MudTd>
                    <MudTd Style="max-width:280px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">
                        @context.Description
                    </MudTd>
                    <MudTd>@context.CreatedAt.ToString("yyyy-MM-dd HH:mm")</MudTd>
                    <MudTd>
                        <MudIconButton Icon="@Icons.Material.Filled.Edit"
                                       Size="Size.Small"
                                       OnClick="@(() => OpenEditDialog(context))" />
                        <MudIconButton Icon="@Icons.Material.Filled.Delete"
                                       Size="Size.Small"
                                       Color="Color.Error"
                                       OnClick="@(() => DeleteCategory(context))" />
                    </MudTd>
                </RowTemplate>
                <NoRecordsContent>
                    <MudText Class="pa-4">@L["AuditLog.NoEntries"]</MudText>
                </NoRecordsContent>
                <PagerContent>
                    <MudTablePager PageSizeOptions="new int[] { 25, 50, 100 }" />
                </PagerContent>
            </MudTable>
        </div>
    </MudPaper>
</div>
```

- [ ] **Step 2: Create `ItemCategoryList.razor.cs`**

```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.ItemCategories;

public partial class ItemCategoryList
{
    [Inject] private IItemCategoryService ItemCategoryService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private MudTable<ItemCategoryDto> _table = default!;
    private string _searchString = string.Empty;

    private async Task<TableData<ItemCategoryDto>> ServerReload(TableState state, CancellationToken ct)
    {
        var request = new PagedItemCategoryRequest
        {
            Page = state.Page,
            PageSize = state.PageSize,
            SortLabel = state.SortLabel ?? "Name",
            SortAscending = state.SortDirection != SortDirection.Descending,
            Search = _searchString
        };

        var result = await ItemCategoryService.GetPagedAsync(request, ct);
        if (!result.Success)
            return new TableData<ItemCategoryDto> { Items = [], TotalItems = 0 };

        return new TableData<ItemCategoryDto>
        {
            Items = result.Data?.Items ?? [],
            TotalItems = result.Data?.TotalCount ?? 0
        };
    }

    private async Task OpenCreateDialog()
    {
        var dialog = await DialogService.ShowAsync<ItemCategoryCreateDialog>(L["ItemCategories.CreateTitle"]);
        var result = await dialog.Result;
        if (result is { Canceled: false })
            await _table.ReloadServerData();
    }

    private async Task OpenEditDialog(ItemCategoryDto category)
    {
        var parameters = new DialogParameters<ItemCategoryEditDialog>
        {
            { x => x.CategoryId, category.Id }
        };
        var dialog = await DialogService.ShowAsync<ItemCategoryEditDialog>(L["ItemCategories.EditTitle"], parameters);
        var result = await dialog.Result;
        if (result is { Canceled: false })
            await _table.ReloadServerData();
    }

    private async Task DeleteCategory(ItemCategoryDto category)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["ItemCategories.DeleteConfirmTitle"],
            string.Format(L["ItemCategories.DeleteConfirmMessage"], category.Name),
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed == true)
        {
            var result = await ItemCategoryService.DeleteAsync(category.Id);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CategoryDeleted"]);
                await _table.ReloadServerData();
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
    }
}
```

- [ ] **Step 3: Build the Web project**

```powershell
dotnet build src/MSG.BlazorApp.Web/MSG.BlazorApp.Web.csproj
```

Expected: Build succeeded, 0 errors. (Dialogs referenced don't exist yet — that's OK if the build still passes; if it errors on the dialog type references, add placeholder empty classes for now or proceed to Tasks 6-7 first then re-build.)

- [ ] **Step 4: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryList.razor src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryList.razor.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(web): add ItemCategory list page with server-side pagination"
```

---

## Task 6: Create dialog

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor.cs`

**Interfaces:**
- Consumes: `IItemCategoryService.CreateAsync`, `CreateItemCategoryRequest`, `IMudDialogInstance`, `INotificationService`, `IStringLocalizer<SharedResource>`
- Produces: `ItemCategoryCreateDialog` component — opened by `ItemCategoryList`

- [ ] **Step 1: Create `ItemCategoryCreateDialog.razor`**

```razor
@using MSG.BlazorApp.Contracts.ItemCategories

<MudDialog>
    <TitleContent>@L["ItemCategories.CreateTitle"]</TitleContent>
    <DialogContent>
        <EditForm Model="_model" OnValidSubmit="HandleCreate">
            <FluentValidationValidator />
            <MudGrid>
                <MudItem xs="12">
                    <MudTextField @bind-Value="_model.Name"
                                  Label="@L["ItemCategories.Name"]"
                                  Variant="Variant.Outlined"
                                  For="@(() => _model.Name)" />
                </MudItem>
                <MudItem xs="12">
                    <MudTextField @bind-Value="_model.Description"
                                  Label="@L["ItemCategories.Description"]"
                                  Variant="Variant.Outlined"
                                  Lines="3"
                                  For="@(() => _model.Description)" />
                </MudItem>
                <MudItem xs="12">
                    <MudTextField @bind-Value="_model.ImageUrl"
                                  Label="@L["ItemCategories.ImageUrl"]"
                                  Variant="Variant.Outlined"
                                  For="@(() => _model.ImageUrl)" />
                </MudItem>
            </MudGrid>
            <MudButton ButtonType="ButtonType.Submit"
                       Variant="Variant.Filled"
                       Color="Color.Primary"
                       Class="mt-3"
                       Disabled="_loading">
                @(_loading ? L["Common.Creating"] : L["ItemCategories.CreateTitle"])
            </MudButton>
        </EditForm>
    </DialogContent>
    <DialogActions>
        <MudButton OnClick="Cancel">@L["Common.Cancel"]</MudButton>
    </DialogActions>
</MudDialog>
```

- [ ] **Step 2: Create `ItemCategoryCreateDialog.razor.cs`**

```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.ItemCategories;

public partial class ItemCategoryCreateDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Inject] private IItemCategoryService ItemCategoryService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly CreateItemCategoryRequest _model = new();
    private bool _loading;

    private async Task HandleCreate()
    {
        _loading = true;
        try
        {
            var result = await ItemCategoryService.CreateAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CategoryCreated"]);
                MudDialog.Close(DialogResult.Ok(true));
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
        finally
        {
            _loading = false;
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
```

- [ ] **Step 3: Build**

```powershell
dotnet build src/MSG.BlazorApp.Web/MSG.BlazorApp.Web.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(web): add ItemCategory create dialog"
```

---

## Task 7: Edit dialog

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryEditDialog.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryEditDialog.razor.cs`

**Interfaces:**
- Consumes: `IItemCategoryService.GetByIdAsync`, `IItemCategoryService.UpdateAsync`, `UpdateItemCategoryRequest`, `ItemCategoryDto`, `IMudDialogInstance`, `INotificationService`, `IStringLocalizer<SharedResource>`
- Produces: `ItemCategoryEditDialog` component — opened by `ItemCategoryList` with `[Parameter] int CategoryId`

- [ ] **Step 1: Create `ItemCategoryEditDialog.razor`**

```razor
@using MSG.BlazorApp.Contracts.ItemCategories

<MudDialog>
    <TitleContent>@L["ItemCategories.EditTitle"]</TitleContent>
    <DialogContent>
        @if (_loading)
        {
            <MudProgressCircular Indeterminate="true" />
        }
        else if (_loadError)
        {
            <MudAlert Severity="Severity.Error">@L["ItemCategories.LoadError"]</MudAlert>
        }
        else
        {
            <EditForm Model="_model" OnValidSubmit="HandleUpdate">
                <FluentValidationValidator />
                <MudGrid>
                    <MudItem xs="12">
                        <MudTextField @bind-Value="_model.Name"
                                      Label="@L["ItemCategories.Name"]"
                                      Variant="Variant.Outlined"
                                      For="@(() => _model.Name)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudTextField @bind-Value="_model.Description"
                                      Label="@L["ItemCategories.Description"]"
                                      Variant="Variant.Outlined"
                                      Lines="3"
                                      For="@(() => _model.Description)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudTextField @bind-Value="_model.ImageUrl"
                                      Label="@L["ItemCategories.ImageUrl"]"
                                      Variant="Variant.Outlined"
                                      For="@(() => _model.ImageUrl)" />
                    </MudItem>
                </MudGrid>
                <MudButton ButtonType="ButtonType.Submit"
                           Variant="Variant.Filled"
                           Color="Color.Primary"
                           Class="mt-3"
                           Disabled="_saving">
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

- [ ] **Step 2: Create `ItemCategoryEditDialog.razor.cs`**

```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.ItemCategories;

public partial class ItemCategoryEditDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
    [Parameter] public int CategoryId { get; set; }

    [Inject] private IItemCategoryService ItemCategoryService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly UpdateItemCategoryRequest _model = new();
    private bool _loading = true;
    private bool _loadError;
    private bool _saving;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var result = await ItemCategoryService.GetByIdAsync(CategoryId);
            if (result.Success && result.Data is not null)
            {
                _model.Id = result.Data.Id;
                _model.Name = result.Data.Name;
                _model.Description = result.Data.Description;
                _model.ImageUrl = result.Data.ImageUrl;
            }
            else
            {
                _loadError = true;
            }
        }
        catch
        {
            _loadError = true;
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task HandleUpdate()
    {
        _saving = true;
        try
        {
            var result = await ItemCategoryService.UpdateAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CategoryUpdated"]);
                MudDialog.Close(DialogResult.Ok(true));
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
        finally
        {
            _saving = false;
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
```

- [ ] **Step 3: Build entire solution**

```powershell
dotnet build MSG.BlazorApp.slnx
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Run full test suite**

```powershell
dotnet test MSG.BlazorApp.slnx
```

Expected: All tests pass.

- [ ] **Step 5: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryEditDialog.razor src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryEditDialog.razor.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(web): add ItemCategory edit dialog"
```

---

## Task 8: Navigation — Catalog section

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`

**Interfaces:**
- Consumes: `Nav.Catalog`, `Nav.ItemCategories` resx keys (Task 4), `/catalog/item-categories` route (Task 5)

- [ ] **Step 1: Add Catalog nav group to `NavMenu.razor`**

After the closing `</AuthorizeView>` of the existing Admin block, add:

```razor
    <AuthorizeView Roles="Admin,Manager">
        <MudNavGroup Title="@L["Nav.Catalog"]" Icon="@Icons.Material.Filled.Storefront" Expanded="false">
            <MudNavLink Href="/catalog/item-categories" Icon="@Icons.Material.Filled.Category" Match="NavLinkMatch.Prefix">
                @L["Nav.ItemCategories"]
            </MudNavLink>
        </MudNavGroup>
    </AuthorizeView>
```

The full `NavMenu.razor` after the edit:

```razor
<MudNavMenu>
    <MudNavLink Href="/dashboard" Icon="@Icons.Material.Filled.Dashboard" Match="NavLinkMatch.Prefix">
        @L["Nav.Dashboard"]
    </MudNavLink>
    <AuthorizeView Roles="Admin">
        <MudNavLink Href="/users" Icon="@Icons.Material.Filled.People" Match="NavLinkMatch.Prefix">
            @L["Nav.Users"]
        </MudNavLink>
        <MudNavGroup Title="@L["Nav.Audit"]" Icon="@Icons.Material.Filled.AdminPanelSettings" Expanded="false">
            <MudNavLink Href="/audit/logs" Icon="@Icons.Material.Filled.Article" Match="NavLinkMatch.Prefix">
                @L["Nav.Logs"]
            </MudNavLink>
            <MudNavLink Href="/audit/entity-log" Icon="@Icons.Material.Filled.ManageSearch" Match="NavLinkMatch.Prefix">
                @L["Nav.EntityLog"]
            </MudNavLink>
            <MudNavLink Href="/jobs" Icon="@Icons.Material.Filled.WorkHistory" Match="NavLinkMatch.Prefix">
                @L["Nav.Jobs"]
            </MudNavLink>
        </MudNavGroup>
    </AuthorizeView>
    <AuthorizeView Roles="Admin,Manager">
        <MudNavGroup Title="@L["Nav.Catalog"]" Icon="@Icons.Material.Filled.Storefront" Expanded="false">
            <MudNavLink Href="/catalog/item-categories" Icon="@Icons.Material.Filled.Category" Match="NavLinkMatch.Prefix">
                @L["Nav.ItemCategories"]
            </MudNavLink>
        </MudNavGroup>
    </AuthorizeView>
</MudNavMenu>
```

- [ ] **Step 2: Build entire solution**

```powershell
dotnet build MSG.BlazorApp.slnx
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 3: Run full test suite**

```powershell
dotnet test MSG.BlazorApp.slnx
```

Expected: All tests pass.

- [ ] **Step 4: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(nav): add Catalog section with Item Categories link"
```
