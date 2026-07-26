using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Domain.Attributes;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Domain.Entities.Posts;
using MSG.BlazorApp.Domain.Interfaces;

namespace MSG.BlazorApp.Infrastructure.Persistence;

public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, string>
{
    private readonly ICurrentUserService _currentUserService;

    public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUserService currentUserService)
        : base(options)
    {
        _currentUserService = currentUserService;
    }

    public bool AuditingEnabled { get; set; } = true;

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ItemCategory> ItemCategories => Set<ItemCategory>();
    public DbSet<Currency> Currencies => Set<Currency>();
    public DbSet<Language> Languages => Set<Language>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<ItemMultimedia> ItemMultimedia => Set<ItemMultimedia>();
    public DbSet<FeaturePermission> FeaturePermissions => Set<FeaturePermission>();
    public DbSet<Country> Countries => Set<Country>();
    public DbSet<Province> Provinces => Set<Province>();
    public DbSet<City> Cities => Set<City>();
    public DbSet<Parameter> Parameters => Set<Parameter>();
    public DbSet<LinkedInConnection> LinkedInConnections => Set<LinkedInConnection>();
    public DbSet<LinkedInPost> LinkedInPosts => Set<LinkedInPost>();
    public DbSet<LinkedInCredential> LinkedInCredentials => Set<LinkedInCredential>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<PostMultimedia> PostMultimedia => Set<PostMultimedia>();

    private static readonly HashSet<Type> _skippedEntityTypes =
    [
        typeof(AuditLog),
        typeof(IdentityUserClaim<string>),
        typeof(IdentityUserLogin<string>),
        typeof(IdentityUserToken<string>),
        typeof(IdentityRoleClaim<string>),
    ];

    private static readonly HashSet<string> _skippedProperties =
    [
        "PasswordHash", "SecurityStamp", "ConcurrencyStamp",
        "NormalizedEmail", "NormalizedUserName",
        "CreatedAt", "CreatedBy", "UpdatedAt", "UpdatedBy",
        "IsDeleted", "DeletedAt", "DeletedBy"
    ];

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

            // Removing the owner cascades any owned-type (OwnsOne) navigation's tracked
            // state to Deleted too. Owned types don't implement ISoftDeletableEntity, so
            // this loop never sees them directly — left as Deleted while the owner flips
            // to Modified, EF treats the owned columns as having no current value to
            // write, producing NULL/default instead of the real data (breaks NOT NULL
            // owned columns, e.g. Post.Seo.MetaTitle). Reset them to Modified too so their
            // current in-memory values are written alongside the owner's soft-delete flags.
            foreach (var reference in entry.References)
            {
                if (reference.TargetEntry is { State: EntityState.Deleted } ownedEntry)
                    ownedEntry.State = EntityState.Modified;
            }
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

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>().ToTable("Users");
        builder.Entity<ApplicationRole>().ToTable("Roles");
        builder.Entity<IdentityUserRole<string>>().ToTable("UserRoles");
        builder.Entity<IdentityUserClaim<string>>().ToTable("UserClaims");
        builder.Entity<IdentityUserLogin<string>>().ToTable("UserLogins");
        builder.Entity<IdentityUserToken<string>>().ToTable("UserTokens");
        builder.Entity<IdentityRoleClaim<string>>().ToTable("RoleClaims");

        builder.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLogs");
            e.HasKey(a => a.Id);
            e.Property(a => a.Action).HasConversion<string>();
            e.Property(a => a.OldValues).HasColumnType("jsonb");
            e.Property(a => a.NewValues).HasColumnType("jsonb");
            e.HasIndex(a => a.TableName);
            e.HasIndex(a => a.Timestamp);
            e.HasIndex(a => a.UserId);
        });

        builder.Entity<ItemCategory>(e =>
        {
            e.ToTable("ItemCategories");
            e.Property(c => c.IsActive).HasDefaultValue(true);
        });

        builder.Entity<Currency>(e =>
        {
            e.ToTable("Currencies");
            e.Property(c => c.Name).HasMaxLength(100).IsRequired();
            e.Property(c => c.ISO).HasMaxLength(3).IsRequired();
            e.HasIndex(c => c.ISO).IsUnique();
        });

        builder.Entity<Language>(e =>
        {
            e.ToTable("Languages");
            e.Property(l => l.Name).HasMaxLength(100).IsRequired();
            e.Property(l => l.Code).HasMaxLength(10).IsRequired();
            e.HasIndex(l => l.Name).IsUnique();
            e.HasIndex(l => l.Code).IsUnique();
        });

        builder.Entity<Item>(e =>
        {
            e.ToTable("Items");
            e.Property(i => i.Name).HasMaxLength(200).IsRequired();
            e.HasOne(i => i.Currency)
                .WithMany()
                .HasForeignKey(i => i.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(i => i.Category)
                .WithMany()
                .HasForeignKey(i => i.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(i => i.IsActive).HasDefaultValue(true);
            e.HasQueryFilter(i => !i.IsDeleted && !i.Category.IsDeleted);
        });

        builder.Entity<ItemMultimedia>(e =>
        {
            e.ToTable("ItemMultimedia");
            e.Property(m => m.Name).HasMaxLength(200).IsRequired();
            e.Property(m => m.FileUrl).HasMaxLength(500).IsRequired();
            e.Property(m => m.MediaType).HasConversion<string>();
            e.HasOne(m => m.Item)
                .WithMany(i => i.Multimedia)
                .HasForeignKey(m => m.ItemId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(m => !m.Item.IsDeleted);
        });

        builder.Entity<FeaturePermission>(e =>
        {
            e.ToTable("FeaturePermissions");
            e.HasKey(fp => fp.Id);
            e.HasIndex(fp => new { fp.RoleId, fp.Feature }).IsUnique();
            e.Property(fp => fp.Feature).HasMaxLength(100).IsRequired();
            e.Property(fp => fp.RoleId).HasMaxLength(450).IsRequired();
            e.HasOne(fp => fp.Role)
                .WithMany(r => r.FeaturePermissions)
                .HasForeignKey(fp => fp.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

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

        builder.Entity<Parameter>(e =>
        {
            e.ToTable("Parameters");
            e.Property(p => p.GroupKey).HasMaxLength(100).IsRequired();
            e.Property(p => p.JsonValue).HasColumnType("jsonb").IsRequired();
            e.HasIndex(p => p.GroupKey).IsUnique();
        });

        builder.Entity<LinkedInConnection>(e =>
        {
            e.ToTable("LinkedInConnections");
            e.Property(c => c.ConnectionType).HasConversion<string>();
            e.Property(c => c.AuthorUrn).HasMaxLength(200).IsRequired();
            e.Property(c => c.DisplayName).HasMaxLength(200).IsRequired();
            e.Property(c => c.AccessTokenProtected).HasMaxLength(4000).IsRequired();
            e.Property(c => c.RefreshTokenProtected).HasMaxLength(4000);
            e.Property(c => c.Scopes).HasMaxLength(500).IsRequired();
            e.HasIndex(c => c.ConnectionType).IsUnique();
        });

        builder.Entity<LinkedInPost>(e =>
        {
            e.ToTable("LinkedInPosts");
            e.Property(p => p.Commentary).HasMaxLength(3000).IsRequired();
            e.Property(p => p.ArticleUrl).HasMaxLength(500);
            e.Property(p => p.ImagePath).HasMaxLength(500);
            e.Property(p => p.LinkedInPostUrn).HasMaxLength(200);
            e.Property(p => p.Status).HasConversion<string>();
            e.HasOne(p => p.LinkedInConnection)
                .WithMany()
                .HasForeignKey(p => p.LinkedInConnectionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<LinkedInCredential>(e =>
        {
            e.ToTable("LinkedInCredentials");
            e.Property(c => c.ConnectionType).HasConversion<string>();
            e.Property(c => c.ClientId).HasMaxLength(200).IsRequired();
            e.Property(c => c.ClientSecretProtected).HasMaxLength(4000);
            e.HasIndex(c => c.ConnectionType).IsUnique();
        });

        builder.Entity<Post>(e =>
        {
            e.ToTable("Posts");
            e.Property(p => p.Title).HasMaxLength(300).IsRequired();
            e.Property(p => p.SeoUrl).HasMaxLength(300).IsRequired();
            e.Property(p => p.ShortDescription).HasMaxLength(1000);
            e.Property(p => p.Author).HasMaxLength(200);
            e.Property(p => p.Language).HasMaxLength(10).IsRequired();
            e.Property(p => p.Status).HasConversion<string>();
            // Partial index: uniqueness only enforced among active (non-deleted) posts,
            // so a deleted post's slug can be reused -- matches SeoUrlExistsAsync, which
            // only checks active rows via the default soft-delete query filter.
            e.HasIndex(p => p.SeoUrl).IsUnique().HasFilter("\"IsDeleted\" = false");
            e.OwnsOne(p => p.Seo, seo =>
            {
                seo.Property(s => s.MetaTitle).HasMaxLength(300);
                seo.Property(s => s.MetaDescription).HasMaxLength(500);
                seo.Property(s => s.MetaKeywords).HasMaxLength(500);
                seo.Property(s => s.CanonicalUrl).HasMaxLength(500);
                seo.Property(s => s.OgImageUrl).HasMaxLength(500);
            });
        });

        builder.Entity<PostMultimedia>(e =>
        {
            e.ToTable("PostMultimedia");
            e.Property(m => m.Name).HasMaxLength(200).IsRequired();
            e.Property(m => m.FileUrl).HasMaxLength(500).IsRequired();
            e.Property(m => m.MediaType).HasConversion<string>();
            e.HasOne(m => m.Post)
                .WithMany(p => p.Multimedia)
                .HasForeignKey(m => m.PostId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(m => !m.Post.IsDeleted);
        });

        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            if (typeof(ISoftDeletableEntity).IsAssignableFrom(entityType.ClrType) && entityType.GetQueryFilter() is null)
            {
                var param = Expression.Parameter(entityType.ClrType, "e");
                var filter = Expression.Lambda(
                    Expression.Not(Expression.Property(param, nameof(ISoftDeletableEntity.IsDeleted))),
                    param);
                builder.Entity(entityType.ClrType).HasQueryFilter(filter);
            }
        }
    }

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

    private static Dictionary<string, object?> ExtractValues(
        Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry,
        bool useOriginal,
        bool modifiedOnly)
    {
        var values = new Dictionary<string, object?>();

        foreach (var prop in entry.Properties)
        {
            var name = prop.Metadata.Name;

            if (_skippedProperties.Contains(name)) continue;

            if (prop.Metadata.PropertyInfo?
                    .GetCustomAttributes(typeof(AuditIgnoreAttribute), false).Length > 0) continue;

            if (modifiedOnly && !prop.IsModified && !prop.Metadata.IsPrimaryKey()) continue;

            values[name] = useOriginal ? prop.OriginalValue : prop.CurrentValue;
        }

        return values;
    }

    private static string? GetEntityId(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry)
    {
        var keyProperties = entry.Metadata.FindPrimaryKey()?.Properties;
        if (keyProperties is null || keyProperties.Count == 0) return null;

        var keyValues = keyProperties
            .Select(p => entry.State == EntityState.Deleted
                ? entry.OriginalValues[p]?.ToString()
                : entry.CurrentValues[p]?.ToString())
            .ToArray();

        return keyValues.Length == 1 ? keyValues[0] : string.Join(",", keyValues);
    }
}
