using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Configurations
{
    public sealed class AccessRequestConfiguration : IEntityTypeConfiguration<AccessRequest>
    {
        public void Configure(EntityTypeBuilder<AccessRequest> builder)
        {
            builder.ToTable("AccessRequests");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id)
                .HasConversion(id => id.Value, v => new AccessRequestId(v))
                .HasColumnName("AccessRequestId");
            builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            builder.Property(x => x.Email).HasMaxLength(256).IsRequired();
            builder.Property(x => x.CompanyName).HasMaxLength(200).IsRequired();
            builder.Property(x => x.Message).HasMaxLength(2000);
            builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(x => x.SubmittedAt).IsRequired();
            builder.Property(x => x.ReviewedAt);
            builder.Property(x => x.ReviewedByOperatorId);

            builder.HasIndex(x => x.Status);
            builder.HasIndex(x => x.Email);
        }
    }
}
