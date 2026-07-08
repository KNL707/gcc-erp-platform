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

        // ProvisioningStatus enum — stored as its string name (Session 2/3)
        builder.Property(t => t.ProvisioningStatus)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.HasIndex(t => t.ProvisioningStatus)
            .HasDatabaseName("IX_Tenants_ProvisioningStatus");

        builder.Property(t => t.RejectionReason)
            .HasMaxLength(1000)
            .IsRequired(false);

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

        // ═══════════════════════════════════════════════════════════════════
        // ── Governance additions (Session 1) ────────────────────────────────
        // All new columns nullable — zero impact on existing rows/inserts.
        //
        // Multi-field VOs (TenantQuotas, ExternalIdentityProvider, BillingInfo)
        // are flattened to individual scalar columns rather than OwnsOne —
        // deliberate choice to avoid the EF Core 10 owned-type/relationship
        // pitfalls already documented in this codebase (rule 5.19 history:
        // duplicate HasConversion causing IConvertible crashes, phantom FK
        // columns from declaring relationships on both sides).
        //
        // The backing properties (MaxUsers, IdentityProviderType, etc.) are
        // PRIVATE properties on Tenant — not EF shadow properties. They have
        // real CLR backing, so builder.Property(t => t.X) would fail to
        // compile from this external configuration class (CS0122). Instead
        // we use builder.Property(t => EF.Property<T>(t, "Name")) — EF's
        // documented pattern for mapping non-public properties by name via
        // reflection at model-build time, without exposing them publicly or
        // duplicating them as true shadow properties.
        // ═══════════════════════════════════════════════════════════════════

        // CustomDomain — public property, single-column VO conversion
        builder.Property(t => t.CustomDomain)
            .HasConversion(
                domain => domain == null ? null : domain.Value,
                value => value == null ? null : new CustomDomain(value))
            .HasColumnName("CustomDomain")
            .HasMaxLength(253)
            .IsRequired(false);

        builder.HasIndex(t => t.CustomDomain)
            .IsUnique()
            .HasFilter("[CustomDomain] IS NOT NULL")
            .HasDatabaseName("UX_Tenants_CustomDomain");

        // HostingRegion — public property, nullable enum stored as string
        builder.Property(t => t.HostingRegion)
            .HasConversion(
                region => region == null ? null : region.Value.ToString(),
                value => value == null ? (HostingRegion?)null : Enum.Parse<HostingRegion>(value))
            .HasColumnName("HostingRegion")
            .HasMaxLength(20)
            .IsRequired(false);

        // ── TenantQuotas — flattened to three nullable private-property columns ──
        // Reconstructed via the read-only Tenant.Quotas computed property.
        //
        // FIXED: Property<T>(string) is the correct API for mapping a private/shadow
        // property by name at design time. Property(t => EF.Property<T>(t, "Name"))
        // is invalid here — EF.Property<T>() is a query-translation construct for use
        // inside LINQ predicates, not inside a model-building lambda, which EF Core
        // parses as a literal expression tree and rejects with "not a valid member
        // access expression." This matches the TemplateCode pattern above.
        builder.Property<int?>("MaxUsers")
            .HasColumnName("Quota_MaxUsers")
            .IsRequired(false);

        builder.Property<int?>("ApiRateLimitPerMinute")
            .HasColumnName("Quota_ApiRateLimitPerMinute")
            .IsRequired(false);

        builder.Property<int?>("StorageLimitGB")
            .HasColumnName("Quota_StorageLimitGB")
            .IsRequired(false);

        // ── ExternalIdentityProvider (SSO) — flattened to four nullable
        // private-property columns. OIDC only in Phase 1 (Session 5 decision).
        builder.Property<ExternalIdentityProviderType?>("IdentityProviderType")
            .HasConversion(
                type => type == null ? null : type.Value.ToString(),
                value => value == null
                    ? (ExternalIdentityProviderType?)null
                    : Enum.Parse<ExternalIdentityProviderType>(value))
            .HasColumnName("Sso_ProviderType")
            .HasMaxLength(20)
            .IsRequired(false);

        builder.Property<string?>("IdentityProviderMetadataUrl")
            .HasColumnName("Sso_MetadataUrl")
            .HasMaxLength(500)
            .IsRequired(false);

        builder.Property<string?>("IdentityProviderClientId")
            .HasColumnName("Sso_ClientId")
            .HasMaxLength(200)
            .IsRequired(false);

        builder.Property<string?>("IdentityProviderClientSecretRef")
            .HasColumnName("Sso_ClientSecretRef")
            .HasMaxLength(500)
            .IsRequired(false);

        // ── BillingInfo — flattened to two nullable private-property columns ──
        builder.Property<string?>("CostCenter")
            .HasColumnName("BillingCostCenter")
            .HasMaxLength(100)
            .IsRequired(false);

        builder.Property<string?>("BillingId")
            .HasColumnName("BillingId")
            .HasMaxLength(100)
            .IsRequired(false);

        // Computed read-only VO accessors — not mapped directly, backed by
        // the private properties configured above via EF.Property.
        builder.Ignore(t => t.Quotas);
        builder.Ignore(t => t.ExternalIdentityProvider);
        builder.Ignore(t => t.Billing);

        // ═══════════════════════════════════════════════════════════════════
        // ── ComplianceChecks — owned collection (Session 3) ─────────────────
        // Same idiom as EnterpriseStructure's Department/DepartmentAssignment.
        // ComplianceChecks is a get-only property backed by the private field
        // _complianceChecks — UsePropertyAccessMode(Field) is required since
        // there's no public setter for EF to materialize through.
        //
        // RISK FLAG: ComplianceCheckResult is a `sealed record` (immutable,
        // constructor-bound properties), not the mutable-class-with-private-
        // setters idiom used by every other owned entity in this codebase
        // (DepartmentAssignment, WorkflowStep, StepTransition). EF Core 10 can
        // materialize records via constructor binding, but this codebase has a
        // documented history of subtle EF Core 10 owned-type pitfalls (rule
        // 5.19 — duplicate HasConversion, phantom FK columns). If migration
        // generation or querying misbehaves here, converting ComplianceCheckResult
        // to a plain class with a private constructor + private setters
        // (matching DepartmentAssignment exactly) is the safe fallback.
        // ═══════════════════════════════════════════════════════════════════
        builder.OwnsMany(t => t.ComplianceChecks, cc =>
        {
            cc.ToTable("TenantComplianceChecks", "platform");
            cc.WithOwner().HasForeignKey("TenantId");
            cc.HasKey(x => x.Id);

            cc.Property(x => x.CheckType)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            cc.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();

            cc.Property(x => x.Details)
                .HasMaxLength(1000)
                .IsRequired(false);

            cc.Property(x => x.CheckedAt)
                .IsRequired();
        });

        builder.Navigation(t => t.ComplianceChecks)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}