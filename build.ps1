<#
.SYNOPSIS
  Builds the Lightweight RGB downloads: an installer (.exe) and a portable .zip.

.DESCRIPTION
  One command:  .\build.ps1        (or .\build.ps1 -Version 1.2.3)

  Output in .\dist:
    LightweightRGB-<version>-setup.exe      installs for the current Windows user (no admin rights)
    LightweightRGB-<version>-portable.zip   unzip anywhere and run; nothing is installed
    SHA256SUMS.txt                          checksums of both

  Needs the .NET 10 SDK and Inno Setup 6. Official releases are built only by GitHub Actions
  (.github/workflows/release.yml), never on a personal PC.

  Licensing: .NET's build packs are taken from their MIT-licensed NuGet packages instead of the
  locally installed SDK, so the small .NET launcher ("app host") inside LightweightRGB.exe is
  clearly under the MIT License. That package's LICENSE.TXT and THIRD-PARTY-NOTICES.TXT are
  copied into both downloads.
#>
[CmdletBinding()]
param(
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$project = Join-Path $root 'src\App\LightweightRgb.csproj'

if (-not $Version) {
    $Version = [regex]::Match((Get-Content -Raw $project), '<Version>([^<]+)</Version>').Groups[1].Value
}
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version must look like 1.2.3 (got '$Version')." }

$artifacts = Join-Path $root 'artifacts'
$dist = Join-Path $root 'dist'
foreach ($dir in $artifacts, $dist) {
    # Delete with the \\?\ long-path form: NuGet package folders can be nested deeper than 260 characters.
    if (Test-Path -LiteralPath $dir) { [IO.Directory]::Delete('\\?\' + (Resolve-Path -LiteralPath $dir).ProviderPath, $true) }
    New-Item -ItemType Directory -Path $dir | Out-Null
}

# 1. Build the app: one small exe that uses the .NET runtime installed on the PC.
Write-Host "Building Lightweight RGB $Version..."
$publish = Join-Path $artifacts 'publish'
$noSdkPacks = Join-Path $artifacts 'no-sdk-packs'      # hides the SDK's bundled packs, so NuGet's are used
New-Item -ItemType Directory -Path $noSdkPacks | Out-Null
$env:NUGET_PACKAGES = Join-Path $artifacts 'nuget'      # private package folder: we know exactly what was used
try {
    dotnet publish $project -c Release -o $publish -nologo "-p:Version=$Version" `
        "-p:NetCoreTargetingPackRoot=$noSdkPacks" "-p:AllowMissingPrunePackageData=true"
    if ($LASTEXITCODE) { throw 'dotnet publish failed.' }
}
finally {
    Remove-Item Env:NUGET_PACKAGES -ErrorAction SilentlyContinue
}

# 2. The files that go into both downloads.
$package = Join-Path $artifacts 'package'
New-Item -ItemType Directory -Path $package | Out-Null
Copy-Item (Join-Path $publish 'LightweightRGB.exe') $package
Copy-Item (Join-Path $root 'LICENSE') (Join-Path $package 'LICENSE.txt')
Copy-Item (Join-Path $root 'THIRD-PARTY-NOTICES.md') (Join-Path $package 'THIRD-PARTY-NOTICES.txt')
$appHostPackage = @(Get-ChildItem (Join-Path $artifacts 'nuget\microsoft.netcore.app.host.win-x64') -Directory)
if ($appHostPackage.Count -ne 1) { throw "Expected exactly one .NET app host package, found $($appHostPackage.Count)." }
$appHostPackage = $appHostPackage[0]
Write-Host "Using .NET app host package $($appHostPackage.Name) (MIT)."
Copy-Item (Join-Path $appHostPackage.FullName 'LICENSE.TXT') (Join-Path $package 'dotnet-LICENSE.txt')
Copy-Item (Join-Path $appHostPackage.FullName 'THIRD-PARTY-NOTICES.TXT') (Join-Path $package 'dotnet-THIRD-PARTY-NOTICES.txt')

# 3. Portable zip.
Compress-Archive -Path (Join-Path $package '*') -DestinationPath (Join-Path $dist "LightweightRGB-$Version-portable.zip")

# 4. Installer, made with Inno Setup 6.
$iscc = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 was not found. Get it from https://jrsoftware.org/isdl.php' }
& $iscc /Q "/DAppVersion=$Version" (Join-Path $root 'installer\LightweightRGB.iss')
if ($LASTEXITCODE) { throw 'Inno Setup failed.' }

# 5. Checksums.
$sums = Get-ChildItem $dist -File | Sort-Object Name | ForEach-Object {
    '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name
}
[IO.File]::WriteAllLines((Join-Path $dist 'SHA256SUMS.txt'), [string[]]$sums)

Write-Host "`nDone. Files in dist:"
Get-ChildItem $dist | ForEach-Object { Write-Host ('  {0}  ({1:N0} KB)' -f $_.Name, ($_.Length / 1KB)) }
