# fix-platform-snapshot.ps1
# Run from IESEnterprisePlatform root.
$ErrorActionPreference = 'Stop'
$rel = 'src/Platform/IESEnterprise.Platform.Provisioning/Infrastructure/Persistence/Migrations/PlatformDbContextModelSnapshot.cs'

Write-Host 'Restoring snapshot from commit 7d7a279...'
git show 7d7a279:IESEnterprisePlatform/src/Platform/IESEnterprise.Platform.Provisioning/Infrastructure/Persistence/Migrations/PlatformDbContextModelSnapshot.cs |
  Set-Content -Path $rel -Encoding utf8

$raw = [IO.File]::ReadAllText((Resolve-Path $rel))
if ($raw -match 'AutonomyEnabled') {
  Write-Host 'AutonomyEnabled already present.'
  exit 0
}

$regex = New-Object System.Text.RegularExpressions.Regex(
  'b\.Property<bool>\("AiEnabled"\)[\s\S]*?\.HasDefaultValue\(true\);[\s\S]*?b\.Property<int\?>\("ApiRateLimitPerMinute"\)',
  [System.Text.RegularExpressions.RegexOptions]::None)

if (-not $regex.IsMatch($raw)) { throw 'AiEnabled block not found in snapshot' }

$replacement = @"
b.Property<bool>("AiEnabled")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("bit")
                        .HasDefaultValue(true);

                    b.Property<string>("AutonomyAllowedActions")
                        .HasMaxLength(500)
                        .HasColumnType("nvarchar(500)");

                    b.Property<bool>("AutonomyEnabled")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("bit")
                        .HasDefaultValue(false);

                    b.Property<int?>("ApiRateLimitPerMinute")
"@

$raw2 = $regex.Replace($raw, $replacement.Trim(), 1)
[IO.File]::WriteAllText((Resolve-Path $rel), $raw2)
Write-Host 'OK: AutonomyEnabled default false added to snapshot.'
Write-Host 'Commit and push the snapshot, then run database update.'
