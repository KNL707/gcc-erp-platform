# Run from IESEnterprisePlatform solution root
# Restores full snapshot from 7d7a279 then adds AutonomyEnabled (default false).

$ErrorActionPreference = 'Stop'
$rel = "src/Platform/IESEnterprise.Platform.Provisioning/Infrastructure/Persistence/Migrations/PlatformDbContextModelSnapshot.cs"

# Restore complete snapshot (before incomplete remote pushes)
git show 7d7a279:IESEnterprisePlatform/src/Platform/IESEnterprise.Platform.Provisioning/Infrastructure/Persistence/Migrations/PlatformDbContextModelSnapshot.cs |
  Set-Content -Path $rel -Encoding utf8

$path = Resolve-Path $rel
$text = [IO.File]::ReadAllText($path)

$old = @"
                    b.Property<bool>("AiEnabled")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("bit")
                        .HasDefaultValue(true);

                    b.Property<int?>("ApiRateLimitPerMinute")
"@

$new = @"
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

if ($text -notlike "*AutonomyEnabled*") {
  if ($text -notlike "*HasDefaultValue(true)*") { throw "Unexpected snapshot format — abort" }
  if (-not $text.Contains('HasDefaultValue(true)')) { throw "AiEnabled block not found" }
  $idx = $text.IndexOf('b.Property<bool>("AiEnabled")')
  if ($idx -lt 0) { throw "AiEnabled property not found" }
  # Safer: replace exact old block
  if (-not $text.Contains($old.Trim())) {
    # Try normalized newlines
    $text2 = $text -replace "`r`n", "`n"
    $old2 = $old -replace "`r`n", "`n"
    $new2 = $new -replace "`r`n", "`n"
    if (-not $text2.Contains($old2)) { throw "Could not locate AiEnabled/ApiRateLimit block" }
    $text = $text2.Replace($old2, $new2)
  } else {
    $text = $text.Replace($old, $new)
  }
  [IO.File]::WriteAllText($path, $text)
  Write-Host "Patched AutonomyEnabled into snapshot."
} else {
  Write-Host "Snapshot already has AutonomyEnabled."
}

Write-Host "Next:"
Write-Host "  git add $rel"
Write-Host "  git commit -m 'P7-05: complete PlatformDbContextModelSnapshot with AutonomyEnabled default false'"
Write-Host "  git push"
Write-Host "  dotnet ef database update --project src/Platform/IESEnterprise.Platform.Provisioning --startup-project src/Presentation/IESEnterprise.Api"
