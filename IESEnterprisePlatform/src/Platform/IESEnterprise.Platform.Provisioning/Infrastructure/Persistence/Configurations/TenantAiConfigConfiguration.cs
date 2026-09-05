using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Configurations;

/// <summary>
/// Session F2 — configures the two AI-provider-config columns added to
/// Tenant in this session.
///
/// Deliberately a SEPARATE IEntityTypeConfiguration&lt;Tenant&gt; from the
/// existing TenantConfiguration, rather than an edit to that file. EF Core
/// fully supports multiple ApplyConfiguration() calls against the same
/// entity type — both are applied to the same EntityTypeBuilder&lt;Tenant&gt;
/// as long as they configure disjoint properties (rule 5.19: never declare
/// the same property/relationship twice). This session's own file was not
/// available when this configuration was written, so this split avoids
/// guessing at its current contents while still being fully additive at
/// the DbContext level — see the corresponding one-line addition in
/// PlatformDbContext.cs (modelBuilder.ApplyConfiguration(new
/// TenantAiConfigConfiguration())).
/// </summary>
public sealed class TenantAiConfigConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.Property(x => x.PreferredAiProvider)
            .HasMaxLength(50)
            .IsRequired(false);

        builder.Property(x => x.AiEnabled)
            .IsRequired()
            .HasDefaultValue(true);
    }
}