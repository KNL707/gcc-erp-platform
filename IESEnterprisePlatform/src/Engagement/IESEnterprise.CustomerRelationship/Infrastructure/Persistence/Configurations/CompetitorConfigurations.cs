using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Configurations;

internal sealed class CompetitorConfiguration : IEntityTypeConfiguration<Competitor>
{
    public void Configure(EntityTypeBuilder<Competitor> builder)
    {
        builder.ToTable("Competitors");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId, x.Name });

        builder.Property(x => x.Website).HasMaxLength(300);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
    }
}

internal sealed class OpportunityCompetitorConfiguration : IEntityTypeConfiguration<OpportunityCompetitor>
{
    private static readonly ValueConverter<CompetitorStrength, string> StrengthConverter =
        new(v => v.ToString(), v => Enum.Parse<CompetitorStrength>(v));
    private static readonly ValueConverter<CompetitorOutcome, string> OutcomeConverter =
        new(v => v.ToString(), v => Enum.Parse<CompetitorOutcome>(v));

    public void Configure(EntityTypeBuilder<OpportunityCompetitor> builder)
    {
        builder.ToTable("OpportunityCompetitors");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.OpportunityId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new OpportunityId(v));
        builder.HasIndex(x => new { x.TenantId, x.OpportunityId });

        builder.Property(x => x.CompetitorId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.OpportunityId, x.CompetitorId }).IsUnique();

        builder.Property(x => x.Strength)
            .IsRequired()
            .HasConversion(StrengthConverter)
            .HasMaxLength(20);
        builder.Property(x => x.Outcome)
            .IsRequired()
            .HasConversion(OutcomeConverter)
            .HasMaxLength(20);
        builder.Property(x => x.Notes).HasMaxLength(500);
    }
}
