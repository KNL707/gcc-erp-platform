# CM-3 + CM-4 local apply

## CM-3 (Account hierarchy) — mostly already on branch

Present: ParentAccountId, team, buying centre, cycle guard.

**New:** `AccountHierarchyQueries.cs` (ancestors/children + `AccountHierarchyLimits.MaxDepth = 5`).

Wire depth in `Account.SetParent` and `SetAccountParentHandler`:

```csharp
if (ancestors is not null && ancestors.Count >= AccountHierarchyLimits.MaxDepth)
    throw new CrmDomainException(
        $"Account hierarchy cannot exceed {AccountHierarchyLimits.MaxDepth} levels.");
```

## CM-4 (Customer core)

**Pull:** expanded `CustomerValueObjects` (Registered/Service, ContactUsage, MaxDepth).
**Replace** `Customer.cs` with CM-4 body (LegalNameAr, PreferredLanguage, EnsureEditable, depth on SetParent, default address **per type**).

### CustomerConfiguration additions

```csharp
builder.Property(x => x.LegalNameAr).HasMaxLength(300);
builder.Property(x => x.PreferredLanguage).HasMaxLength(10);
// inside OwnsMany Contacts:
contact.Property(c => c.Usage)
    .HasConversion(new ValueConverter<ContactUsage, string>(
        v => v.ToString(), v => Enum.Parse<ContactUsage>(v)))
    .HasMaxLength(30)
    .HasDefaultValue(ContactUsage.General);
```

### Migration

```powershell
dotnet ef migrations add AddCustomerCoreCm4 --context SalesDbContext `
  --project src/Engagement/IESEnterprise.SalesManagement `
  --startup-project src/Presentation/IESEnterprise.Api
dotnet ef database update --context SalesDbContext `
  --project src/Engagement/IESEnterprise.SalesManagement `
  --startup-project src/Presentation/IESEnterprise.Api
```

## Next

CM-5 commercial profile (credit hold separate, PaymentTermId, freight/incoterm defaults).
