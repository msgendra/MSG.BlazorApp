# Soft Delete Feature Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add opt-in soft delete to the stack — entities extend `SoftDeletableEntity`, `Remove()` is auto-intercepted to set `IsDeleted`/`DeletedAt`/`DeletedBy`, a global query filter hides deleted rows, and `AuditAction.SoftDelete` appears in the audit trail. `ItemCategory` validates the full stack end-to-end.

**Architecture:** `ISoftDeletableEntity` / `SoftDeletableEntity` live in Domain; all interception and query filter wiring lives in `AppDbContext`. Convention-based `HasQueryFilter` in `OnModelCreating` auto-applies to every entity implementing `ISoftDeletableEntity` — no per-entity config needed. `BuildAuditLog` detects soft delete by checking `IsDeleted` flipped to `true` on a `Modified` entry and overrides `Update` → `SoftDelete`.

**Tech Stack:** .NET 10, EF Core 10, PostgreSQL/Npgsql (production), InMemory EF (tests), xUnit, FluentAssertions, Moq

## Global Constraints

- Clean Architecture: Domain ← Contracts ← Application ← Infrastructure ← Web; Tests → all layers
- Tests use InMemory EF Core (`Microsoft.EntityFrameworkCore.InMemory`) — no live DB in test project
- Never chain shell commands with `&&`, `;`, `|` — use separate steps per CLAUDE.md terminal rules
- New branch required before any code changes: `git -C "G:\Development\Personal\Projects\MSG.BlazorApp" checkout -b feature/soft-delete`
- After every task: `dotnet build MSG.BlazorApp.slnx` must succeed
- After final task: `dotnet test MSG.BlazorApp.slnx` must pass

## File Map

| Action | Path | Responsibility |
|--------|------|----------------|
| Create | `src/MSG.BlazorApp.Domain/Interfaces/ISoftDeletableEntity.cs` | Opt-in contract: `IsDeleted`, `DeletedAt`, `DeletedBy` |
| Create | `src/MSG.BlazorApp.Domain/Common/SoftDeletableEntity.cs` | Abstract base implementing the interface + `AuditableEntity` |
| Modify | `src/MSG.BlazorApp.Domain/Entities/AuditLog.cs` | Add `SoftDelete` to `AuditAction` enum |
| Create | `src/MSG.BlazorApp.Domain/Entities/ItemCategory.cs` | Test entity: Name, Description, ImageUrl |
| Create | `tests/MSG.BlazorApp.Tests/Persistence/SoftDeleteTests.cs` | 5 behavior tests for soft delete + audit log |
| Modify | `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs` | Intercept, query filter, audit detection, DbSet, ToTable |
| Generate | `src/MSG.BlazorApp.Infrastructure/Migrations/*_AddSoftDeleteAndItemCategories.cs` | EF Core migration for `ItemCategories` table |

---

### Task 1: Domain Additions

**Files:**
- Create: `src/MSG.BlazorApp.Domain/Interfaces/ISoftDeletableEntity.cs`
- Create: `src/MSG.BlazorApp.Domain/Common/SoftDeletableEntity.cs`
- Modify: `src/MSG.BlazorApp.Domain/Entities/AuditLog.cs`
- Create: `src/MSG.BlazorApp.Domain/Entities/ItemCategory.cs`

**Interfaces:**
- Produces: `ISoftDeletableEntity` with `bool IsDeleted`, `DateTime? DeletedAt`, `string? DeletedBy`
- Produces: `SoftDeletableEntity` abstract base class
- Produces: `AuditAction.SoftDelete` enum value
- Produces: `ItemCategory` entity

- [ ] **Step 1: Create feature branch**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" checkout -b feature/soft-delete
```

Expected: `Switched to a new branch 'feature/soft-delete'`

- [ ] **Step 2: Create `ISoftDeletableEntity`**

Create `src/MSG.BlazorApp.Domain/Interfaces/ISoftDeletableEntity.cs`:

```csharp
namespace MSG.BlazorApp.Domain.Interfaces;

public interface ISoftDeletableEntity
{
    bool IsDeleted { get; set; }
    DateTime? DeletedAt { get; set; }
    string? DeletedBy { get; set; }
}
```

- [ ] **Step 3: Create `SoftDeletableEntity`**

Create `src/MSG.BlazorApp.Domain/Common/SoftDeletableEntity.cs`:

```csharp
using MSG.BlazorApp.Domain.Interfaces;

namespace MSG.BlazorApp.Domain.Common;

public abstract class SoftDeletableEntity : AuditableEntity, ISoftDeletableEntity
{
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
}
```

- [ ] **Step 4: Add `SoftDelete` to `AuditAction` enum**

In `src/MSG.BlazorApp.Domain/Entities/AuditLog.cs`, change the last line from:

```csharp
public enum AuditAction { Insert, Update, Delete }
```

to:

```csharp
public enum AuditAction { Insert, Update, Delete, SoftDelete }
```

- [ ] **Step 5: Create `ItemCategory`**

Create `src/MSG.BlazorApp.Domain/Entities/ItemCategory.cs`:

```csharp
using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities;

public class ItemCategory : SoftDeletableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
}
```

- [ ] **Step 6: Register `DbSet<ItemCategory>` in `AppDbContext`**

In `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`, add the following line immediately after `public DbSet<AuditLog> AuditLogs => Set<AuditLog>();`:

```csharp
public DbSet<ItemCategory> ItemCategories => Set<ItemCategory>();
```

This is needed now so the tests in Task 2 can compile. The `ToTable` config and query filter for `ItemCategory` are wired up in Task 3.

- [ ] **Step 7: Build to verify everything compiles**

```powershell
dotnet build MSG.BlazorApp.slnx
```

Expected: `Build succeeded.` with 0 errors.

- [ ] **Step 8: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Domain/Interfaces/ISoftDeletableEntity.cs src/MSG.BlazorApp.Domain/Common/SoftDeletableEntity.cs src/MSG.BlazorApp.Domain/Entities/AuditLog.cs src/MSG.BlazorApp.Domain/Entities/ItemCategory.cs src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs
```

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(domain): add ISoftDeletableEntity, SoftDeletableEntity, ItemCategory, AuditAction.SoftDelete, register DbSet"
```

---

### Task 2: Write Failing Tests

**Files:**
- Create: `tests/MSG.BlazorApp.Tests/Persistence/SoftDeleteTests.cs`

**Interfaces:**
- Consumes: `ISoftDeletableEntity`, `ItemCategory`, `AuditAction.SoftDelete` (from Task 1)
- Consumes: `AppDbContext`, `ICurrentUserService` (existing)

- [ ] **Step 1: Create `SoftDeleteTests.cs`**

Create `tests/MSG.BlazorApp.Tests/Persistence/SoftDeleteTests.cs`:

```csharp
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Tests.Persistence;

public class SoftDeleteTests : IDisposable
{
    private readonly AppDbContext _db;

    public SoftDeleteTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task Remove_SetsIsDeletedInsteadOfHardDelete()
    {
        var category = new ItemCategory { Name = "Electronics" };
        _db.ItemCategories.Add(category);
        await _db.SaveChangesAsync();

        _db.ItemCategories.Remove(category);
        await _db.SaveChangesAsync();

        var found = await _db.ItemCategories
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == category.Id);

        found.Should().NotBeNull();
        found!.IsDeleted.Should().BeTrue();
        found.DeletedAt.Should().NotBeNull();
        found.DeletedBy.Should().Be("test-user");
    }

    [Fact]
    public async Task QueryFilter_ExcludesSoftDeletedRows()
    {
        var active = new ItemCategory { Name = "Active" };
        var toDelete = new ItemCategory { Name = "Gone" };
        _db.ItemCategories.AddRange(active, toDelete);
        await _db.SaveChangesAsync();

        _db.ItemCategories.Remove(toDelete);
        await _db.SaveChangesAsync();

        var results = await _db.ItemCategories.AsNoTracking().ToListAsync();

        results.Should().HaveCount(1);
        results[0].Name.Should().Be("Active");
    }

    [Fact]
    public async Task IgnoreQueryFilters_IncludesSoftDeletedRows()
    {
        var active = new ItemCategory { Name = "Active" };
        var toDelete = new ItemCategory { Name = "Gone" };
        _db.ItemCategories.AddRange(active, toDelete);
        await _db.SaveChangesAsync();

        _db.ItemCategories.Remove(toDelete);
        await _db.SaveChangesAsync();

        var all = await _db.ItemCategories.IgnoreQueryFilters().AsNoTracking().ToListAsync();

        all.Should().HaveCount(2);
    }

    [Fact]
    public async Task SoftDelete_CreatesAuditLogWithSoftDeleteAction()
    {
        var category = new ItemCategory { Name = "ToAudit" };
        _db.ItemCategories.Add(category);
        await _db.SaveChangesAsync();

        _db.ItemCategories.Remove(category);
        await _db.SaveChangesAsync();

        var softDeleteLog = await _db.AuditLogs
            .Where(a => a.Action == AuditAction.SoftDelete)
            .FirstOrDefaultAsync();

        softDeleteLog.Should().NotBeNull();
        softDeleteLog!.TableName.Should().Be("ItemCategories");
        softDeleteLog.EntityId.Should().Be(category.Id.ToString());
        softDeleteLog.NewValues.Should().BeNull();
    }

    [Fact]
    public async Task SoftDelete_AuditLogOldValues_ContainsEntityData_NotSoftDeleteFields()
    {
        var category = new ItemCategory { Name = "Doomed", Description = "Will be deleted" };
        _db.ItemCategories.Add(category);
        await _db.SaveChangesAsync();

        _db.ItemCategories.Remove(category);
        await _db.SaveChangesAsync();

        var softDeleteLog = await _db.AuditLogs
            .Where(a => a.Action == AuditAction.SoftDelete)
            .FirstOrDefaultAsync();

        softDeleteLog.Should().NotBeNull();
        softDeleteLog!.OldValues.Should().Contain("Name");
        softDeleteLog.OldValues.Should().NotContain("IsDeleted");
        softDeleteLog.OldValues.Should().NotContain("DeletedAt");
        softDeleteLog.OldValues.Should().NotContain("DeletedBy");
        softDeleteLog.NewValues.Should().BeNull();
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

```powershell
dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~SoftDeleteTests"
```

Expected: Tests FAIL. The first two tests fail because hard delete still occurs (no intercept yet). Tests 4 and 5 fail because no `SoftDelete` audit log is created. Test 3 may fail because the deleted row is physically gone. Compilation must succeed — if it does not, re-check Domain types from Task 1.

---

### Task 3: Implement AppDbContext Changes

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`

**Interfaces:**
- Consumes: `ISoftDeletableEntity`, `ItemCategory` (Task 1)
- Produces: Soft delete intercept in `SaveChangesAsync`, convention query filter in `OnModelCreating`, `SoftDelete` detection in `BuildAuditLog`, `DbSet<ItemCategory>`

- [ ] **Step 1: Add `using System.Linq.Expressions;` to `AppDbContext.cs`**

At the top of `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`, add after `using System.Text.Json;`:

```csharp
using System.Linq.Expressions;
```

- [ ] **Step 2: Update `_skippedProperties`**

Replace the existing `_skippedProperties` field (`DbSet<ItemCategory>` was already added in Task 1 Step 6):

```csharp
private static readonly HashSet<string> _skippedProperties =
[
    "PasswordHash", "SecurityStamp", "ConcurrencyStamp",
    "NormalizedEmail", "NormalizedUserName",
    "CreatedAt", "CreatedBy", "UpdatedAt", "UpdatedBy",
    "IsDeleted", "DeletedAt", "DeletedBy"
];
```

- [ ] **Step 3: Add soft delete intercept at the top of `SaveChangesAsync`**

Inside `SaveChangesAsync`, insert the following block immediately after `var userId = _currentUserService.UserId;` and BEFORE the existing `foreach (var entry in ChangeTracker.Entries<IAuditableEntity>())` loop:

```csharp
foreach (var entry in ChangeTracker.Entries<ISoftDeletableEntity>()
    .Where(e => e.State == EntityState.Deleted).ToList())
{
    entry.State = EntityState.Modified;
    entry.Entity.IsDeleted = true;
    entry.Entity.DeletedAt = now.UtcDateTime;
    entry.Entity.DeletedBy = userId;
}
```

After this addition, `SaveChangesAsync` should look like:

```csharp
public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
{
    var now = DateTimeOffset.UtcNow;
    var userId = _currentUserService.UserId;

    foreach (var entry in ChangeTracker.Entries<ISoftDeletableEntity>()
        .Where(e => e.State == EntityState.Deleted).ToList())
    {
        entry.State = EntityState.Modified;
        entry.Entity.IsDeleted = true;
        entry.Entity.DeletedAt = now.UtcDateTime;
        entry.Entity.DeletedBy = userId;
    }

    foreach (var entry in ChangeTracker.Entries<IAuditableEntity>())
    {
        switch (entry.State)
        {
            case EntityState.Added:
                entry.Entity.CreatedAt = now.UtcDateTime;
                entry.Entity.CreatedBy = userId;
                entry.Entity.UpdatedAt = now.UtcDateTime;
                entry.Entity.UpdatedBy = userId;
                break;
            case EntityState.Modified:
                entry.Entity.UpdatedAt = now.UtcDateTime;
                entry.Entity.UpdatedBy = userId;
                break;
        }
    }

    if (AuditingEnabled)
    {
        ChangeTracker.DetectChanges();

        var auditEntries = ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(e => !_skippedEntityTypes.Contains(e.Entity.GetType()))
            .Select(e => BuildAuditLog(e, now, userId))
            .Where(a => a is not null)
            .ToList();

        if (auditEntries.Count > 0)
            AuditLogs.AddRange(auditEntries!);
    }

    return await base.SaveChangesAsync(cancellationToken);
}
```

- [ ] **Step 4: Add `ItemCategory` config and convention query filter to `OnModelCreating`**

Inside `OnModelCreating`, after the existing `builder.Entity<AuditLog>(e => { ... });` block, add:

```csharp
builder.Entity<ItemCategory>().ToTable("ItemCategories");

foreach (var entityType in builder.Model.GetEntityTypes())
{
    if (typeof(ISoftDeletableEntity).IsAssignableFrom(entityType.ClrType))
    {
        var param = Expression.Parameter(entityType.ClrType, "e");
        var filter = Expression.Lambda(
            Expression.Not(Expression.Property(param, nameof(ISoftDeletableEntity.IsDeleted))),
            param);
        builder.Entity(entityType.ClrType).HasQueryFilter(filter);
    }
}
```

- [ ] **Step 5: Update `BuildAuditLog` to detect `SoftDelete`**

Replace the entire `BuildAuditLog` static method with:

```csharp
private static AuditLog? BuildAuditLog(
    Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry,
    DateTimeOffset timestamp,
    string? userId)
{
    var tableName = entry.Metadata.GetTableName() ?? entry.Entity.GetType().Name;

    var action = entry.State switch
    {
        EntityState.Added => AuditAction.Insert,
        EntityState.Modified => AuditAction.Update,
        EntityState.Deleted => AuditAction.Delete,
        _ => (AuditAction?)null
    };

    if (action == AuditAction.Update
        && entry.Entity is ISoftDeletableEntity
        && entry.Property(nameof(ISoftDeletableEntity.IsDeleted)).CurrentValue is true
        && entry.Property(nameof(ISoftDeletableEntity.IsDeleted)).IsModified)
    {
        action = AuditAction.SoftDelete;
    }

    if (action is null) return null;

    var entityId = GetEntityId(entry);

    string? oldValuesJson = null;
    string? newValuesJson = null;

    if (action == AuditAction.Insert)
    {
        var values = ExtractValues(entry, useOriginal: false, modifiedOnly: false);
        newValuesJson = JsonSerializer.Serialize(values);
    }
    else if (action == AuditAction.Update)
    {
        var oldValues = ExtractValues(entry, useOriginal: true, modifiedOnly: true);
        var newValues = ExtractValues(entry, useOriginal: false, modifiedOnly: true);

        if (oldValues.Count == 0) return null;

        oldValuesJson = JsonSerializer.Serialize(oldValues);
        newValuesJson = JsonSerializer.Serialize(newValues);
    }
    else // Delete or SoftDelete — full pre-delete snapshot in OldValues
    {
        var values = ExtractValues(entry, useOriginal: true, modifiedOnly: false);
        oldValuesJson = JsonSerializer.Serialize(values);
    }

    return new AuditLog
    {
        TableName = tableName,
        Action = action.Value,
        Timestamp = timestamp,
        UserId = userId,
        EntityId = entityId,
        OldValues = oldValuesJson,
        NewValues = newValuesJson
    };
}
```

- [ ] **Step 6: Build to verify all changes compile**

```powershell
dotnet build MSG.BlazorApp.slnx
```

Expected: `Build succeeded.` with 0 errors.

- [ ] **Step 7: Run soft delete tests to verify they pass**

```powershell
dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~SoftDeleteTests"
```

Expected: All 5 tests PASS.

- [ ] **Step 8: Run full test suite to verify no regressions**

```powershell
dotnet test MSG.BlazorApp.slnx
```

Expected: All tests PASS.

- [ ] **Step 9: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add tests/MSG.BlazorApp.Tests/Persistence/SoftDeleteTests.cs src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs
```

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(infrastructure): soft delete intercept, global query filter, SoftDelete audit action"
```

---

### Task 4: EF Core Migration

**Files:**
- Generate: `src/MSG.BlazorApp.Infrastructure/Migrations/*_AddSoftDeleteAndItemCategories.cs` (EF tooling creates this)

**Interfaces:**
- Consumes: `AppDbContext` with `ItemCategories` DbSet and `ToTable("ItemCategories")` (Task 3)

- [ ] **Step 1: Add migration**

```powershell
dotnet ef migrations add AddSoftDeleteAndItemCategories --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
```

Expected: Output ending with `Done.` and two new files generated under `src/MSG.BlazorApp.Infrastructure/Migrations/`.

- [ ] **Step 2: Verify migration content**

Open the generated `*_AddSoftDeleteAndItemCategories.cs` file and confirm the `Up` method contains a `CreateTable` call for `ItemCategories` with these columns: `Id` (int, identity), `Name` (text), `Description` (text, nullable), `ImageUrl` (text, nullable), `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `IsDeleted` (bool, default `false`), `DeletedAt` (nullable timestamp), `DeletedBy` (text, nullable).

If `IsDeleted` does not have `defaultValue: false`, this is still correct — EF Core's bool default is `false` by convention.

- [ ] **Step 3: Apply migration (optional — only if local PostgreSQL DB is running)**

```powershell
dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
```

Skip this step if no local DB is configured. The migration file is the deliverable; the apply step is operational.

- [ ] **Step 4: Final build and test**

```powershell
dotnet build MSG.BlazorApp.slnx
```

```powershell
dotnet test MSG.BlazorApp.slnx
```

Expected: Build succeeded, all tests pass.

- [ ] **Step 5: Commit migration**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Infrastructure/Migrations/
```

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(migration): add ItemCategories table with soft delete columns"
```
