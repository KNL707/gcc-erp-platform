using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

internal static class CallListValueConverters
{
    public static readonly ValueConverter<CallListId, Guid> CallListIdConverter =
        new(id => id.Value, v => new CallListId(v));

    public static readonly ValueConverter<CallListParticipantId, Guid> CallListParticipantIdConverter =
        new(id => id.Value, v => new CallListParticipantId(v));

    public static readonly ValueConverter<CallListStatus, string> CallListStatusConverter =
        new(v => v.ToString(), v => Enum.Parse<CallListStatus>(v));

    public static readonly ValueConverter<CallListParticipantStatus, string> CallListParticipantStatusConverter =
        new(v => v.ToString(), v => Enum.Parse<CallListParticipantStatus>(v));

    public static readonly ValueConverter<CallListRelatedEntityType, string> CallListRelatedEntityTypeConverter =
        new(v => v.ToString(), v => Enum.Parse<CallListRelatedEntityType>(v));
}

internal sealed class CallListConfiguration : IEntityTypeConfiguration<CallList>
{
    public void Configure(EntityTypeBuilder<CallList> builder)
    {
        builder.ToTable("CallLists");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(CallListValueConverters.CallListIdConverter)
            .HasColumnName("CallListId");

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(SalesValueConverters.TenantIdConverter);
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);

        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion(CallListValueConverters.CallListStatusConverter)
            .HasMaxLength(20);

        builder.Property(x => x.CreatedByUserId).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ClosedAt);

        builder.OwnsMany(x => x.Participants, p =>
        {
            p.ToTable("CallListParticipants");
            p.WithOwner().HasForeignKey("CallListId");

            p.HasKey(x => x.Id);
            p.Property(x => x.Id)
                .HasConversion(CallListValueConverters.CallListParticipantIdConverter)
                .HasColumnName("CallListParticipantId");

            p.Property(x => x.RelatedEntityId).IsRequired();
            p.Property(x => x.RelatedEntityType)
                .IsRequired()
                .HasConversion(CallListValueConverters.CallListRelatedEntityTypeConverter)
                .HasMaxLength(30);

            p.Property(x => x.DisplayName).HasMaxLength(300);
            p.Property(x => x.SortOrder).IsRequired();

            p.Property(x => x.Status)
                .IsRequired()
                .HasConversion(CallListValueConverters.CallListParticipantStatusConverter)
                .HasMaxLength(20);

            p.Property(x => x.LeaseOwnerUserId);
            p.Property(x => x.LeaseExpiresAt);
            p.Property(x => x.ClaimedAt);
            p.Property(x => x.CompletedAt);

            p.Property(x => x.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();

            p.HasIndex("CallListId", nameof(CallListParticipant.Status), nameof(CallListParticipant.SortOrder))
                .HasDatabaseName("IX_CallListParticipants_List_Status_Sort");
        });

        builder.Metadata.FindNavigation(nameof(CallList.Participants))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
    }
}
