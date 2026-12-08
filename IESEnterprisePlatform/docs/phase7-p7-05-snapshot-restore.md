# Restore PlatformDbContextModelSnapshot (P7-05)

Remote snapshot was corrupted (PLACEHOLDER / truncated). Fix **locally** then push.

## One-shot

From `IESEnterprisePlatform`:

```powershell
powershell -File docs\fix-platform-snapshot.ps1

git add src\Platform\IESEnterprise.Platform.Provisioning\Infrastructure\Persistence\Migrations\PlatformDbContextModelSnapshot.cs
git commit -m "P7-05: restore PlatformDbContextModelSnapshot with AutonomyEnabled default false"
git push origin CommercialAgents-P6-Step1

dotnet ef database update `
  --project src\Platform\IESEnterprise.Platform.Provisioning `
  --startup-project src\Presentation\IESEnterprise.Api
```

## Manual equivalent

```powershell
git show 7d7a279:IESEnterprisePlatform/src/Platform/IESEnterprise.Platform.Provisioning/Infrastructure/Persistence/Migrations/PlatformDbContextModelSnapshot.cs `
  | Set-Content -Path src\Platform\IESEnterprise.Platform.Provisioning\Infrastructure\Persistence\Migrations\PlatformDbContextModelSnapshot.cs -Encoding utf8
```

Then after `AiEnabled` / `HasDefaultValue(true);` insert:

```csharp
                    b.Property<string>("AutonomyAllowedActions")
                        .HasMaxLength(500)
                        .HasColumnType("nvarchar(500)");

                    b.Property<bool>("AutonomyEnabled")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("bit")
                        .HasDefaultValue(false);
```

## If update says already up to date

Check columns exist:

```sql
SELECT COLUMN_NAME, COLUMN_DEFAULT
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'platform' AND TABLE_NAME = 'Tenants'
  AND COLUMN_NAME IN ('AutonomyEnabled','AutonomyAllowedActions');
```

If missing, either re-run migrate after snapshot is fixed, or apply:

```sql
ALTER TABLE platform.Tenants ADD AutonomyEnabled bit NOT NULL CONSTRAINT DF_Tenants_AutonomyEnabled DEFAULT 0;
ALTER TABLE platform.Tenants ADD AutonomyAllowedActions nvarchar(500) NULL;
```

Then insert into `__EFMigrationsHistory` only if you applied SQL by hand:

```sql
INSERT INTO platform.__EFMigrationsHistory (MigrationId, ProductVersion)
VALUES (N'20261208180000_AddTenantAutonomyConfig', N'10.0.10');
```
