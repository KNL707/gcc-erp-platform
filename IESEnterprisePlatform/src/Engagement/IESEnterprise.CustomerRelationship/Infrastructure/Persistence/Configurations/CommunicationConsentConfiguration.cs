using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Configurations;

internal sealed class CommunicationConsentConfiguration : IEntityTypeConfiguration<CommunicationConsent>
{
    private static readonly ValueConverter<ConsentChannel, string> ChannelConv =
        new(v => v.ToString(), v => Enum.Parse<ConsentChannel>(v));
    private static readonly ValueConverter<ConsentStatus, string> StatusConv =
        new(v => v.ToString(), v => Enum.Parse<ConsentStatus>(v));
    private static readonly ValueConverter<ConsentLegalBasis, string> BasisConv =
        new(v => v.ToString(), v => Enum.Parse<ConsentLegalBasis>(v));
    private static readonly ValueConverter<ConsentSubjectType, string> SubjectConv =
        new(v => v.ToString(), v => Enum.Parse<ConsentSubjectType>(v));

    public void Configure(EntityTypeBuilder<CommunicationConsent> builder)
    {
        builder.ToTable("CommunicationConsents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.SubjectType).HasConversion(SubjectConv).HasMaxLength(30).IsRequired();
        builder.Property(x => x.SubjectId);
        builder.HasIndex(x => new { x.TenantId, x.SubjectType, x.SubjectId });

        builder.Property(x => x.Channel).HasConversion(ChannelConv).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Status).HasConversion(StatusConv).HasMaxLength(20).IsRequired();
        builder.Property(x => x.LegalBasis).HasConversion(BasisConv).HasMaxLength(30).IsRequired();

        builder.Property(x => x.ChannelAddressNormalized).HasMaxLength(320).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.Channel, x.ChannelAddressNormalized })
            .HasDatabaseName("IX_CommunicationConsents_ChannelAddress");

        builder.Property(x => x.Source).HasMaxLength(100);
        builder.Property(x => x.CapturedByUserId);
        builder.Property(x => x.CapturedAt).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(500);
    }
}
