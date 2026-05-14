using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core mapping for the Tenant aggregate.
/// Table: platform.Tenants
/// </summary>
internal sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    // Shared separator — avoids allocation on every read
    internal static readonly char[] Separator = [','];

    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("Tenants");

        // ── Primary key ───────────────────────────────────────────────────────
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id)
            .HasConversion(
                id => id.Value,
                value => new TenantId(value))
            .HasColumnName("TenantId")
            .IsRequired();

        // ── Slug — unique, immutable ──────────────────────────────────────────
        builder.Property(t => t.Slug)
            .HasConversion(
                slug => slug.Value,
                value => new TenantSlug(value))
            .HasColumnName("Slug")
            .HasMaxLength(63)
            .IsRequired();

        builder.HasIndex(t => t.Slug)
            .IsUnique()
            .HasDatabaseName("UX_Tenants_Slug");

        // ── Scalar properties ─────────────────────────────────────────────────
        builder.Property(t => t.CompanyName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(t => t.OwnerEmail)
            .HasMaxLength(256)
            .IsRequired();

        // TenantTier enum — stored as its string name ("Silo", "Isolated", "Pool")
        builder.Property(t => t.Tier)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        // TenantStatus enum — stored as its string name
        builder.Property(t => t.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(t => t.DedicatedConnectionString)
            .HasMaxLength(1000)
            .IsRequired(false);

        builder.Property(t => t.ProvisionedAt)
            .IsRequired();

        builder.Property(t => t.LastModifiedAt)
            .IsRequired();

        // ── TenantTemplate — shadow property, stored as Code string ──────────
        // TenantTemplate is a rich sealed record. EF cannot construct it from
        // column values so we store only its Code as a plain string column.
        // PlatformDbContext.OnEntityTracked rehydrates Template after load.
        // PlatformDbContext.SyncTemplateCodeShadowProperty writes it before save.
        builder.Property<string>("TemplateCode")
            .HasColumnName("TemplateCode")
            .HasMaxLength(50)
            .IsRequired();

        // Explicitly ignore the Template property — handled via shadow property above.
        // Without this EF attempts to map Template directly and fails because
        // TenantTemplate has no parameterless constructor EF can use.
        builder.Ignore(t => t.Template);

        // ── EnabledModules — comma-separated list ─────────────────────────────
        // Domain type: IReadOnlyList<string> with private setter.
        // Stored as a comma-separated string: "CRM,Sales,FinancialLedger"
        //
        // A ValueComparer is required alongside the converter: without it EF
        // cannot detect whether a collection-typed property has changed between
        // snapshots (it would only do reference equality, always treating the
        // collection as modified). The comparer below does deep element equality.
        builder.Property(t => t.EnabledModules)
            .HasColumnName("EnabledModules")
            .HasMaxLength(2000)
            .IsRequired()
            .HasConversion(
                // Domain → SQL
                modules => modules == null
                    ? string.Empty
                    : string.Join(',', modules),
                // SQL → Domain: List<string> satisfies IReadOnlyList<string>
                raw => (IReadOnlyList<string>)(raw ?? string.Empty)
                    .Split(Separator, StringSplitOptions.RemoveEmptyEntries)
                    .ToList(),
                // ValueComparer — required to suppress EF warning and enable
                // correct change detection for collection-valued converted properties
                new ValueComparer<IReadOnlyList<string>>(
                    // Equality: same count and same elements in same order
                    (a, b) => a != null && b != null
                              && a.Count == b.Count
                              && a.SequenceEqual(b),
                    // Hash: combine element hashes (order-sensitive)
                    list => list == null
                        ? 0
                        : list.Aggregate(0, (h, s) =>
                            HashCode.Combine(h, s.GetHashCode(StringComparison.Ordinal))),
                    // Snapshot: create a new list so EF has an independent copy
                    // for the original-values snapshot used in change detection
                    list => list == null
                        ? new List<string>()
                        : (IReadOnlyList<string>)list.ToList()));

        // ── Indexes ───────────────────────────────────────────────────────────
        builder.HasIndex(t => t.Status)
            .HasDatabaseName("IX_Tenants_Status");

        builder.HasIndex(t => t.Tier)
            .HasDatabaseName("IX_Tenants_Tier");
    }
}