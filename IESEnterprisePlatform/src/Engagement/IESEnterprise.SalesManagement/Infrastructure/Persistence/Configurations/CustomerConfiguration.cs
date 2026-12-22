using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

internal static class CustomerValueConverters
{
    public static readonly ValueConverter<CustomerStatus, string> CustomerStatusConverter =
        new(v => v.ToString(), v => Enum.Parse<CustomerStatus>(v));

    public static readonly ValueConverter<CustomerAddressType, string> CustomerAddressTypeConverter =
        new(v => v.ToString(), v => Enum.Parse<CustomerAddressType>(v));

    public static readonly ValueConverter<CustomerId, Guid> CustomerIdConverter =
        new(id => id.Value, v => new CustomerId(v));

    public static readonly ValueConverter<CustomerContactId, Guid> CustomerContactIdConverter =
        new(id => id.Value, v => new CustomerContactId(v));

    public static readonly ValueConverter<CustomerAddressId, Guid> CustomerAddressIdConverter =
        new(id => id.Value, v => new CustomerAddressId(v));
}

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(CustomerValueConverters.CustomerIdConverter);

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(SalesValueConverters.TenantIdConverter);
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });

        builder.Property(x => x.CustomerNumber).IsRequired().HasMaxLength(64);
        builder.HasIndex(x => new { x.TenantId, x.CustomerNumber }).IsUnique();

        builder.Property(x => x.LegalName).IsRequired().HasMaxLength(300);
        builder.Property(x => x.TradingName).HasMaxLength(300);

        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion(CustomerValueConverters.CustomerStatusConverter)
            .HasMaxLength(30);

        builder.Property(x => x.SourceCrmAccountId);
        builder.HasIndex(x => new { x.TenantId, x.SourceCrmAccountId })
            .IsUnique()
            .HasFilter("[SourceCrmAccountId] IS NOT NULL")
            .HasDatabaseName("UX_Customers_TenantId_SourceCrmAccountId");

        builder.Property(x => x.CreditLimit).HasPrecision(18, 4);
        builder.Property(x => x.PaymentTerms).HasMaxLength(100);
        builder.Property(x => x.TaxRegistrationNumber).HasMaxLength(64);
        builder.Property(x => x.DefaultCurrencyCode).HasMaxLength(3);

        // SLS-16b hierarchy + commercial blocks
        builder.Property(x => x.ParentCustomerId);
        builder.HasIndex(x => x.ParentCustomerId).HasDatabaseName("IX_Customers_ParentCustomerId");

        builder.Property(x => x.OrderBlock).IsRequired().HasDefaultValue(false);
        builder.Property(x => x.DeliveryBlock).IsRequired().HasDefaultValue(false);
        builder.Property(x => x.BillingBlock).IsRequired().HasDefaultValue(false);
        builder.Property(x => x.CommercialBlockReason).HasMaxLength(500);

        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.OwnsMany(x => x.Contacts, contact =>
        {
            contact.ToTable("CustomerContacts");
            contact.WithOwner().HasForeignKey("CustomerId");

            contact.HasKey(c => c.Id);
            contact.Property(c => c.Id)
                .HasConversion(CustomerValueConverters.CustomerContactIdConverter);

            contact.Property(c => c.FullName).IsRequired().HasMaxLength(300);
            contact.Property(c => c.Email).HasMaxLength(320);
            contact.Property(c => c.Phone).HasMaxLength(50);
            contact.Property(c => c.IsPrimary).IsRequired();

        });

        builder.OwnsMany(x => x.Addresses, address =>
        {
            address.ToTable("CustomerAddresses");
            address.WithOwner().HasForeignKey("CustomerId");

            address.HasKey(a => a.Id);
            address.Property(a => a.Id)
                .HasConversion(CustomerValueConverters.CustomerAddressIdConverter);

            address.Property(a => a.AddressType)
                .IsRequired()
                .HasConversion(CustomerValueConverters.CustomerAddressTypeConverter)
                .HasMaxLength(30);

            address.Property(a => a.Line1).IsRequired().HasMaxLength(300);
            address.Property(a => a.Line2).HasMaxLength(300);
            address.Property(a => a.City).HasMaxLength(100);
            address.Property(a => a.Region).HasMaxLength(100);
            address.Property(a => a.PostalCode).HasMaxLength(30);
            address.Property(a => a.CountryCode).IsRequired().HasMaxLength(3);
            address.Property(a => a.IsDefault).IsRequired();
        });

        builder.Metadata.FindNavigation(nameof(Customer.Contacts))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
        builder.Metadata.FindNavigation(nameof(Customer.Addresses))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.Property(x => x.LegalNameAr).HasMaxLength(300);
        builder.Property(x => x.PreferredLanguage).HasMaxLength(10);

       
    }
}
