# Georeferences Feature Design

## Overview

A new "Georeferences" section under Settings to manage Countries, Provinces, and Cities. Hard-delete entities, 3 separate list pages, seeded with all countries (ISO 3166-1) and Argentina's provinces/cities.

## Architecture

Follows existing Clean Architecture patterns exactly:

```
Domain (entities) → Contracts (DTOs) → Application (interfaces + validators) → Infrastructure (services + DbContext) → Web (Blazor pages)
```

## Domain Entities

### Country

```csharp
namespace MSG.BlazorApp.Domain.Entities;

public class Country : AuditableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ISO2 { get; set; } = string.Empty;       // ISO 3166-1 alpha-2 (e.g., "AR")
    public string ISO3 { get; set; } = string.Empty;       // ISO 3166-1 alpha-3 (e.g., "ARG")
    public string ISONumeric { get; set; } = string.Empty; // ISO 3166-1 numeric (e.g., "032")
    public string? PhonePrefix { get; set; }                // e.g., "+54"
    public bool IsEnabled { get; set; } = true;
}
```

### Province

```csharp
namespace MSG.BlazorApp.Domain.Entities;

public class Province : AuditableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int CountryId { get; set; }
    public Country Country { get; set; } = default!;
}
```

### City

```csharp
namespace MSG.BlazorApp.Domain.Entities;

public class City : AuditableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int ProvinceId { get; set; }
    public Province Province { get; set; } = default!;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? PostalCodePattern { get; set; }
}
```

### Design Decisions

- **Hard delete only** (like Currency) — no soft-delete, no query filters needed
- **`AuditableEntity` base** — audit trail for created/updated timestamps
- **`DeleteBehavior.Restrict`** — prevents deleting a country if provinces reference it, etc.
- **No `[AuditIgnore]`** — all properties tracked in audit log
- **Latitude/Longitude** as `decimal?` — PostgreSQL `numeric` type, 2 decimal places sufficient for admin display

## Contracts / DTOs

### DTOs

`CountryDto`:
```csharp
public sealed class CountryDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string ISO2 { get; init; } = string.Empty;
    public string ISO3 { get; init; } = string.Empty;
    public string ISONumeric { get; init; } = string.Empty;
    public string? PhonePrefix { get; init; }
    public bool IsEnabled { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
```

`ProvinceDto`:
```csharp
public sealed class ProvinceDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public int CountryId { get; init; }
    public string CountryName { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
```

`CityDto`:
```csharp
public sealed class CityDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public int ProvinceId { get; init; }
    public string ProvinceName { get; init; } = string.Empty;
    public int CountryId { get; init; }
    public string CountryName { get; init; } = string.Empty;
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    public string? PostalCodePattern { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
```

### Request Classes

`CreateCountryRequest`:
```csharp
public sealed class CreateCountryRequest
{
    [Display(Name = "Georeferences.CountryName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Georeferences.CountryISO2")]
    public string ISO2 { get; set; } = string.Empty;

    [Display(Name = "Georeferences.CountryISO3")]
    public string ISO3 { get; set; } = string.Empty;

    [Display(Name = "Georeferences.CountryISONumeric")]
    public string ISONumeric { get; set; } = string.Empty;

    [Display(Name = "Georeferences.PhonePrefix")]
    public string? PhonePrefix { get; set; }

    [Display(Name = "Georeferences.IsEnabled")]
    public bool IsEnabled { get; set; } = true;
}
```

`UpdateCountryRequest`: same as `CreateCountryRequest` + `public int Id { get; set; }`

`CreateProvinceRequest`:
```csharp
public sealed class CreateProvinceRequest
{
    [Display(Name = "Georeferences.ProvinceName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Georeferences.CountryId")]
    public int CountryId { get; set; }
}
```

`UpdateProvinceRequest`: same + `Id`

`CreateCityRequest`:
```csharp
public sealed class CreateCityRequest
{
    [Display(Name = "Georeferences.CityName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Georeferences.ProvinceId")]
    public int ProvinceId { get; set; }

    [Display(Name = "Georeferences.Latitude")]
    public decimal? Latitude { get; set; }

    [Display(Name = "Georeferences.Longitude")]
    public decimal? Longitude { get; set; }

    [Display(Name = "Georeferences.PostalCodePattern")]
    public string? PostalCodePattern { get; set; }
}
```

`UpdateCityRequest`: same + `Id`

### Paged Requests

```csharp
public sealed class PagedCountryRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? SortLabel { get; set; }
    public bool SortAscending { get; set; } = true;
    public string? Search { get; set; }
}

public sealed class PagedProvinceRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? SortLabel { get; set; }
    public bool SortAscending { get; set; } = true;
    public string? Search { get; set; }
    public int? CountryId { get; set; } // Optional filter
}

public sealed class PagedCityRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? SortLabel { get; set; }
    public bool SortAscending { get; set; } = true;
    public string? Search { get; set; }
    public int? ProvinceId { get; set; } // Optional filter
    public int? CountryId { get; set; }  // Optional filter (filters provinces in country)
}
```

### AppFeatures

```csharp
// Add to AppFeatures
public const string Countries = "Countries";
public const string Provinces = "Provinces";
public const string Cities = "Cities";

// New group
["Georeferences"] = [Countries, Provinces, Cities]
```

### Localization Keys

```
Georeferences.Title, Georeferences.Countries, Georeferences.Provinces, Georeferences.Cities
Georeferences.CountryName, Georeferences.CountryISO2, Georeferences.CountryISO3, Georeferences.CountryISONumeric
Georeferences.PhonePrefix, Georeferences.IsEnabled
Georeferences.ProvinceName, Georeferences.CountryId
Georeferences.CityName, Georeferences.ProvinceId, Georeferences.Latitude, Georeferences.Longitude, Georeferences.PostalCodePattern
Validation.CountryISO2AlreadyExists, Validation.CountryISO3AlreadyExists
Validation.ProvinceNameAlreadyExists (per country)
Validation.CityNameAlreadyExists (per province)
```

## Application Layer

### Service Interfaces

```csharp
public interface ICountryService
{
    Task<ServiceResult<PagedResult<CountryDto>>> GetPagedAsync(PagedCountryRequest request, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<CountryDto>>> GetAllAsync(CancellationToken ct = default);
    Task<ServiceResult<CountryDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult> CreateAsync(CreateCountryRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdateCountryRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<bool> Iso2ExistsAsync(string iso2, int? excludeId = null, CancellationToken ct = default);
    Task<bool> Iso3ExistsAsync(string iso3, int? excludeId = null, CancellationToken ct = default);
}

public interface IProvinceService
{
    Task<ServiceResult<PagedResult<ProvinceDto>>> GetPagedAsync(PagedProvinceRequest request, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<ProvinceDto>>> GetAllAsync(int? countryId = null, CancellationToken ct = default);
    Task<ServiceResult<ProvinceDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult> CreateAsync(CreateProvinceRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdateProvinceRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<bool> NameExistsAsync(string name, int countryId, int? excludeId = null, CancellationToken ct = default);
}

public interface ICityService
{
    Task<ServiceResult<PagedResult<CityDto>>> GetPagedAsync(PagedCityRequest request, CancellationToken ct = default);
    Task<ServiceResult<CityDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult> CreateAsync(CreateCityRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdateCityRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<bool> NameExistsAsync(string name, int provinceId, int? excludeId = null, CancellationToken ct = default);
}
```

### FluentValidation Validators

**CreateCountryRequestValidator**:
- `Name`: NotEmpty, MaxLength(200)
- `ISO2`: NotEmpty, MaxLength(2), MustAsync uniqueness check (separate chain)
- `ISO3`: NotEmpty, MaxLength(3), MustAsync uniqueness check (separate chain)
- `ISONumeric`: NotEmpty, MaxLength(3)
- `PhonePrefix`: MaxLength(10), optional

**CreateProvinceRequestValidator**:
- `Name`: NotEmpty, MaxLength(200)
- `CountryId`: NotEqual(0)
- `Name` + `CountryId`: MustAsync uniqueness check (separate chain)

**CreateCityRequestValidator**:
- `Name`: NotEmpty, MaxLength(200)
- `ProvinceId`: NotEqual(0)
- `Name` + `ProvinceId`: MustAsync uniqueness check (separate chain)
- `PostalCodePattern`: MaxLength(20), optional

### DI Registration

```csharp
// Add to InfrastructureServiceExtensions
services.AddScoped<ICountryService, CountryService>();
services.AddScoped<IProvinceService, ProvinceService>();
services.AddScoped<ICityService, CityService>();
```

## Infrastructure Layer

### EF Core Configuration (in `AppDbContext.OnModelCreating`)

```csharp
builder.Entity<Country>(e =>
{
    e.ToTable("Countries");
    e.Property(c => c.Name).HasMaxLength(200).IsRequired();
    e.Property(c => c.ISO2).HasMaxLength(2).IsRequired();
    e.Property(c => c.ISO3).HasMaxLength(3).IsRequired();
    e.Property(c => c.ISONumeric).HasMaxLength(3).IsRequired();
    e.Property(c => c.PhonePrefix).HasMaxLength(10);
    e.HasIndex(c => c.ISO2).IsUnique();
    e.HasIndex(c => c.ISO3).IsUnique();
});

builder.Entity<Province>(e =>
{
    e.ToTable("Provinces");
    e.Property(p => p.Name).HasMaxLength(200).IsRequired();
    e.HasOne(p => p.Country)
        .WithMany()
        .HasForeignKey(p => p.CountryId)
        .OnDelete(DeleteBehavior.Restrict);
    e.HasIndex(p => new { p.CountryId, p.Name }).IsUnique();
});

builder.Entity<City>(e =>
{
    e.ToTable("Cities");
    e.Property(c => c.Name).HasMaxLength(200).IsRequired();
    e.Property(c => c.PostalCodePattern).HasMaxLength(20);
    e.HasOne(c => c.Province)
        .WithMany()
        .HasForeignKey(c => c.ProvinceId)
        .OnDelete(DeleteBehavior.Restrict);
    e.HasIndex(c => new { c.ProvinceId, c.Name }).IsUnique();
});
```

### DbSets

```csharp
// Add to AppDbContext
public DbSet<Country> Countries => Set<Country>();
public DbSet<Province> Provinces => Set<Province>();
public DbSet<City> Cities => Set<City>();
```

### Seed Data

Extending `SeedDataService` with 3 new methods called in `SeedAsync()`:

```csharp
// In SeedAsync()
await SeedCountriesAsync();
await SeedProvincesAsync();
await SeedCitiesAsync();
```

**SeedCountriesAsync**: ~200 countries with ISO 3166-1 codes stored as static data in the class. Idempotent via `AnyAsync(c => c.ISO2 == iso2)`.

**SeedProvincesAsync**: Argentina's 23 provinces + CABA (Ciudad Autónoma de Buenos Aires). Idempotent via `AnyAsync(p => p.Name == name && p.CountryId == countryId)`.

**SeedCitiesAsync**: ~50 major Argentine cities (1-3 per province). La Plata, Córdoba, Rosario, Mendoza, Tucumán, Salta, Santa Fe, San Juan, Resistencia, Corrientes, Neuquén, Bahía Blanca, Posadas, San Salvador de Jujuy, Paraná, Formosa, San Luis, Catamarca, La Rioja, Rawson, Viedma, San Carlos de Bariloche, Ushuaia. Idempotent via `AnyAsync(c => c.Name == name && c.ProvinceId == provinceId)`.

## UI Layer

### Navigation

```razor
<!-- Under Settings nav group -->
<AuthorizeView Policy="Permission:Countries.View" Context="countriesCtx">
    <MudNavGroup Title="@L["Nav.Georeferences"]" Icon="@Icons.Material.Filled.Public" Expanded="false">
        <MudNavLink Href="/georeferences/countries" Icon="@Icons.Material.Filled.Flag" Match="NavLinkMatch.Prefix">
            @L["Nav.Countries"]
        </MudNavLink>
        <MudNavLink Href="/georeferences/provinces" Icon="@Icons.Material.Filled.Map" Match="NavLinkMatch.Prefix">
            @L["Nav.Provinces"]
        </MudNavLink>
        <MudNavLink Href="/georeferences/cities" Icon="@Icons.Material.Filled.LocationCity" Match="NavLinkMatch.Prefix">
            @L["Nav.Cities"]
        </MudNavLink>
    </MudNavGroup>
</AuthorizeView>
```

### Pages

| Page | Route | Permissions | Key UI |
|------|-------|-------------|--------|
| CountryList | `/georeferences/countries` | Countries.View | MudTable with Search, IsEnabled column, ISO2/ISO3/Phone columns |
| CountryCreateDialog | (dialog) | Countries.Add | Create form with all fields |
| CountryEditDialog | (dialog) | Countries.Edit | Edit form, ISO fields read-only after creation |
| ProvinceList | `/georeferences/provinces` | Provinces.View | MudTable with Search, CountryId dropdown filter, CountryName column |
| ProvinceCreateDialog | (dialog) | Provinces.Add | Create form with Country dropdown |
| ProvinceEditDialog | (dialog) | Provinces.Edit | Edit form |
| CityList | `/georeferences/cities` | Cities.View | MudTable with Search, CountryId + ProvinceId cascading dropdown filters |
| CityCreateDialog | (dialog) | Cities.Add | Create form with Province dropdown (filtered by selected Country) |
| CityEditDialog | (dialog) | Cities.Edit | Edit form |

### CityList Cascading Filter Behavior

When `CountryId` changes on CityList:
1. Clear `ProvinceId` selection
2. Reload province dropdown (filtered by selected country)
3. Reload table data

### File Structure

```
src/MSG.BlazorApp.Web/Components/Pages/Admin/Georeferences/
├── Countries/
│   ├── CountryList.razor + .razor.cs
│   ├── CountryCreateDialog.razor + .razor.cs
│   └── CountryEditDialog.razor + .razor.cs
├── Provinces/
│   ├── ProvinceList.razor + .razor.cs
│   ├── ProvinceCreateDialog.razor + .razor.cs
│   └── ProvinceEditDialog.razor + .razor.cs
└── Cities/
    ├── CityList.razor + .razor.cs
    ├── CityCreateDialog.razor + .razor.cs
    └── CityEditDialog.razor + .razor.cs
```

## Testing

- **Validators**: Unit tests with `TestValidateAsync` for each Create/Update request validator
  - Test uniqueness (ISO2, ISO3, Name+CountryId, Name+ProvinceId)
  - Test required fields (NotEmpty, NotEqual(0))
  - Test max lengths
- **Services**: Unit tests for each service
  - CRUD operations
  - Referential integrity on delete
  - Paged queries with filters
- **Seed data**: Idempotency test (run seed twice, verify no duplicates)

## Files to Create/Modify

### New Files (Domain)
- `src/MSG.BlazorApp.Domain/Entities/Country.cs`
- `src/MSG.BlazorApp.Domain/Entities/Province.cs`
- `src/MSG.BlazorApp.Domain/Entities/City.cs`

### New Files (Contracts)
- `src/MSG.BlazorApp.Contracts/Georeferences/CountryDto.cs`
- `src/MSG.BlazorApp.Contracts/Georeferences/CreateCountryRequest.cs`
- `src/MSG.BlazorApp.Contracts/Georeferences/UpdateCountryRequest.cs`
- `src/MSG.BlazorApp.Contracts/Georeferences/PagedCountryRequest.cs`
- `src/MSG.BlazorApp.Contracts/Georeferences/ProvinceDto.cs`
- `src/MSG.BlazorApp.Contracts/Georeferences/CreateProvinceRequest.cs`
- `src/MSG.BlazorApp.Contracts/Georeferences/UpdateProvinceRequest.cs`
- `src/MSG.BlazorApp.Contracts/Georeferences/PagedProvinceRequest.cs`
- `src/MSG.BlazorApp.Contracts/Georeferences/CityDto.cs`
- `src/MSG.BlazorApp.Contracts/Georeferences/CreateCityRequest.cs`
- `src/MSG.BlazorApp.Contracts/Georeferences/UpdateCityRequest.cs`
- `src/MSG.BlazorApp.Contracts/Georeferences/PagedCityRequest.cs`

### New Files (Application)
- `src/MSG.BlazorApp.Application/Interfaces/ICountryService.cs`
- `src/MSG.BlazorApp.Application/Interfaces/IProvinceService.cs`
- `src/MSG.BlazorApp.Application/Interfaces/ICityService.cs`
- `src/MSG.BlazorApp.Application/Validators/CreateCountryRequestValidator.cs`
- `src/MSG.BlazorApp.Application/Validators/UpdateCountryRequestValidator.cs`
- `src/MSG.BlazorApp.Application/Validators/CreateProvinceRequestValidator.cs`
- `src/MSG.BlazorApp.Application/Validators/UpdateProvinceRequestValidator.cs`
- `src/MSG.BlazorApp.Application/Validators/CreateCityRequestValidator.cs`
- `src/MSG.BlazorApp.Application/Validators/UpdateCityRequestValidator.cs`

### New Files (Infrastructure)
- `src/MSG.BlazorApp.Infrastructure/Services/CountryService.cs`
- `src/MSG.BlazorApp.Infrastructure/Services/ProvinceService.cs`
- `src/MSG.BlazorApp.Infrastructure/Services/CityService.cs`

### New Files (Web)
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/Georeferences/Countries/CountryList.razor` + `.razor.cs`
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/Georeferences/Countries/CountryCreateDialog.razor` + `.razor.cs`
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/Georeferences/Countries/CountryEditDialog.razor` + `.razor.cs`
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/Georeferences/Provinces/ProvinceList.razor` + `.razor.cs`
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/Georeferences/Provinces/ProvinceCreateDialog.razor` + `.razor.cs`
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/Georeferences/Provinces/ProvinceEditDialog.razor` + `.razor.cs`
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/Georeferences/Cities/CityList.razor` + `.razor.cs`
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/Georeferences/Cities/CityCreateDialog.razor` + `.razor.cs`
- `src/MSG.BlazorApp.Web/Components/Pages/Admin/Georeferences/Cities/CityEditDialog.razor` + `.razor.cs`

### Modified Files
- `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs` — add DbSets, EF config
- `src/MSG.BlazorApp.Infrastructure/Persistence/SeedDataService.cs` — add 3 seed methods
- `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs` — register 3 services
- `src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs` — add Countries, Provinces, Cities
- `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor` — add Georeferences nav group
- `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx` — add localization keys
- `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx` — add English keys

### Test Files
- `tests/MSG.BlazorApp.Tests/Validators/CreateCountryRequestValidatorTests.cs`
- `tests/MSG.BlazorApp.Tests/Validators/UpdateCountryRequestValidatorTests.cs`
- `tests/MSG.BlazorApp.Tests/Validators/CreateProvinceRequestValidatorTests.cs`
- `tests/MSG.BlazorApp.Tests/Validators/UpdateProvinceRequestValidatorTests.cs`
- `tests/MSG.BlazorApp.Tests/Validators/CreateCityRequestValidatorTests.cs`
- `tests/MSG.BlazorApp.Tests/Validators/UpdateCityRequestValidatorTests.cs`
