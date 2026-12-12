# S3-4 Handler wire-up + recover CrmCommands

**Remote tip may contain a damaged `CrmCommands.cs` (placeholder). Restore before building.**

## Recover

```powershell
git fetch origin
git checkout 9e155388474aa40f844669db670850c05c3e2c80 -- src/Engagement/IESEnterprise.CustomerRelationship/Application/Commands/CrmCommands.cs
```

## Apply S3-4 (after restore)

1. Add: `using IESEnterprise.Platform.SharedKernel.Provenance;`

2. **CreateLeadHandler** — inject `IWriteProvenanceAccessor provenance`

Before `await leadRepository.AddAsync`:

```csharp
lead.ApplyProvenance(provenance.Current);
provenance.Touch("Lead", lead.Id.Value, "Created");
```

3. **SetLeadQualificationDetailsHandler** — inject `IWriteProvenanceAccessor provenance`

Before `await leadRepository.UpdateAsync`:

```csharp
lead.ApplyProvenance(provenance.Current);
provenance.Touch("Lead", lead.Id.Value, "Updated");
```

4. **ConvertLeadHandler** — inject `IWriteProvenanceAccessor provenance`

Before opportunity/lead save:

```csharp
lead.ApplyProvenance(provenance.Current);
opportunity.ApplyProvenance(provenance.Current);
provenance.Touch("Lead", lead.Id.Value, "Converted");
provenance.Touch("Opportunity", opportunity.Id.Value, "Created");
if (command.CreateAccount)
    provenance.Touch("Account", accountId.Value, "Created");
if (command.CreateContact && contactId is not null)
    provenance.Touch("Contact", contactId.Value, "Created");
```

## S3-2 EF (Opportunity domain already has ApplyProvenance on tip)

In `OpportunityConfiguration` after `AssignedToUserName`:

```csharp
builder.Property(x => x.ChangeOrigin).HasMaxLength(32);
builder.Property(x => x.AiCorrelationId);
builder.HasIndex(x => new { x.TenantId, x.AiCorrelationId })
    .HasDatabaseName("IX_Opportunities_Tenant_AiCorrelation")
    .HasFilter("[AiCorrelationId] IS NOT NULL");
```

Then `dotnet ef migrations add FixOpportunityProvenanceColumns` + `database update`.

## Verify

```powershell
Select-String -Path "src\Engagement\...\CrmCommands.cs" -Pattern "IWriteProvenanceAccessor|ApplyProvenance|provenance.Touch"
```
