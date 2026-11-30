<#
.SYNOPSIS
  Draws the README banner (light and dark versions) as SVG and exports each to PNG.

.DESCRIPTION
  Run from anywhere:  .\tools\make-banner.ps1

  Writes, 1280 x 400 each:
    docs\banner-light.svg   docs\banner-light.png
    docs\banner-dark.svg    docs\banner-dark.png

  - Everything is drawn here from simple shapes: the app's icon and a generic, stylized keyboard
    (a standard 60% layout). No product photos, no logos, no copy of any real keyboard's design.
  - Text is converted to outlines, so the SVGs need no fonts and look the same everywhere.
  - Font: Inter 4.1 (SIL Open Font License 1.1), downloaded once into tools\.cache and checked against a
    pinned SHA-256. The font file is never stored in the repository; only the outlines of the banner's
    words end up in the SVGs, which the OFL allows.
  - The PNGs are rendered from the SVGs by Microsoft Edge (or Google Chrome) in headless mode, with a
    throwaway browser profile.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
$inv = [Globalization.CultureInfo]::InvariantCulture
$root = Split-Path $PSScriptRoot -Parent
$docs = Join-Path $root 'docs'
$cache = Join-Path $PSScriptRoot '.cache'
New-Item -ItemType Directory -Force -Path $docs, $cache | Out-Null

function N([double]$v) { [math]::Round($v, 2).ToString($inv) }   # numbers for SVG, culture-independent

# ---------------------------------------------------------------------------------------------
# 1. Font: Inter 4.1 (OFL-1.1), pinned and checksum-verified
# ---------------------------------------------------------------------------------------------
$fontZip = Join-Path $cache 'Inter-4.1.zip'
$fontZipUrl = 'https://github.com/rsms/inter/releases/download/v4.1/Inter-4.1.zip'
$fontZipSha256 = '9883FDD4A49D4FB66BD8177BA6625EF9A64AA45899767DDE3D36AA425756B11E'
$fontDir = Join-Path $cache 'fonts'
if (-not (Test-Path (Join-Path $fontDir 'Inter-SemiBold.ttf'))) {
    if (-not (Test-Path $fontZip)) {
        Write-Host 'Downloading Inter 4.1 (SIL Open Font License 1.1)...'
        Invoke-WebRequest -Uri $fontZipUrl -OutFile $fontZip -UseBasicParsing
    }
    $actual = (Get-FileHash $fontZip -Algorithm SHA256).Hash
    if ($actual -ne $fontZipSha256) { Remove-Item $fontZip; throw "Inter download checksum mismatch: $actual" }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    New-Item -ItemType Directory -Force -Path $fontDir | Out-Null
    $zip = [IO.Compression.ZipFile]::OpenRead($fontZip)
    try {
        foreach ($name in 'extras/ttf/Inter-Regular.ttf', 'extras/ttf/Inter-SemiBold.ttf', 'LICENSE.txt') {
            $entry = $zip.Entries | Where-Object { $_.FullName -eq $name } | Select-Object -First 1
            if (-not $entry) { throw "Missing $name in the Inter zip." }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $fontDir (Split-Path $name -Leaf)), $true)
        }
    }
    finally { $zip.Dispose() }
}
$fontFamily = New-Object Windows.Media.FontFamily((New-Object Uri($fontDir.TrimEnd('\') + '\')), './#Inter')

# Converts text to an SVG path (outlines), with its left edge at X and its baseline at Baseline.
function Get-TextOutline([string]$Text, [Windows.FontWeight]$Weight, [string]$FontFile, [double]$Size, [double]$X, [double]$Baseline) {
    $typeface = New-Object Windows.Media.Typeface($fontFamily, [Windows.FontStyles]::Normal, $Weight, [Windows.FontStretches]::Normal)
    $glyphs = $null
    if (-not $typeface.TryGetGlyphTypeface([ref]$glyphs) -or -not $glyphs.FontUri.LocalPath.EndsWith($FontFile, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Could not load $FontFile from $fontDir"
    }
    $formatted = New-Object Windows.Media.FormattedText($Text, $inv, [Windows.FlowDirection]::LeftToRight, $typeface, $Size, [Windows.Media.Brushes]::Black, 1.0)
    $origin = New-Object Windows.Point($X, ($Baseline - $formatted.Baseline))
    $data = [Windows.Media.PathGeometry]::CreateFromGeometry($formatted.BuildGeometry($origin)).ToString($inv) -replace '^F[01]', ''
    $data = [regex]::Replace($data, '-?\d+(\.\d+)?(E-?\d+)?', { param($m) N ([double]::Parse($m.Value, $inv)) })
    [pscustomobject]@{ Data = $data; Width = $formatted.WidthIncludingTrailingWhitespace }
}

# ---------------------------------------------------------------------------------------------
# 2. Artwork
# ---------------------------------------------------------------------------------------------
$W = 1280; $H = 400
$rainbow = @(@(0.00, '#FF3D5A'), @(0.16, '#FF8A1F'), @(0.33, '#FFD21F'), @(0.50, '#2BD67B'), @(0.67, '#19C3FF'), @(0.83, '#5B6CFF'), @(1.00, '#B44DFF'))
$iconStops = @(@(0.00, '#FF3C3C'), @(0.25, '#FFC800'), @(0.50, '#00DC78'), @(0.75, '#00A0FF'), @(1.00, '#C83CFF'))   # same as the app's tray icon

$themes = [ordered]@{
    light = @{ BgFrom = '#FAFBFD'; BgTo = '#EBEFF6'; Title = '#0F172A'; Tagline = '#475569'; Deck = '#E2E7EF'; DeckEdge = '#C9D1DD'
               CapTop = '#FFFFFF'; CapTopOpacity = 0.74; Glow = 0.55; Ambient = 0.16 }
    dark  = @{ BgFrom = '#0B0E14'; BgTo = '#161C2A'; Title = '#F4F6FA'; Tagline = '#9AA4B5'; Deck = '#121722'; DeckEdge = '#28324A'
               CapTop = '#141A26'; CapTopOpacity = 0.80; Glow = 0.85; Ambient = 0.24 }
}

# Text block (left)
$left = 84
$title1 = Get-TextOutline 'Lightweight ' ([Windows.FontWeights]::SemiBold) 'Inter-SemiBold.ttf' 58 $left 219
$title2 = Get-TextOutline 'RGB' ([Windows.FontWeights]::SemiBold) 'Inter-SemiBold.ttf' 58 ($left + $title1.Width) 219
$tag1 = Get-TextOutline 'Lightweight lighting control for your keyboard.' ([Windows.FontWeights]::Normal) 'Inter-Regular.ttf' 23 $left 267
$tag2 = Get-TextOutline 'No vendor suite needed.' ([Windows.FontWeights]::Normal) 'Inter-Regular.ttf' 23 $left 298
$textRight = $left + [math]::Max($title1.Width + $title2.Width, $tag1.Width)

# App icon (left, above the title): rounded rainbow bar with three keycaps, like the tray icon
$iconSize = 84; $iconX = $left - 0.06 * $iconSize; $iconY = 79
$barX = $iconX + 0.06 * $iconSize; $barY = $iconY + 0.2 * $iconSize; $barW = 0.88 * $iconSize; $barH = 0.6 * $iconSize
$capS = $barH * 0.32; $capGap = ($barW - 3 * $capS) / 4

# Keyboard (right): a generic 60% layout, 15 key units wide; widths per row in key units
$rows = @(
    @(1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2),
    @(1.5, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.5),
    @(1.75, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2.25),
    @(2.25, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2.75),
    @(1.25, 1.25, 1.25, 6.25, 1.25, 1.25, 1.25, 1.25)
)
$u = 44; $gap = 7; $pad = 16
$kbW = 15 * $u; $kbH = $rows.Count * $u
$cx = 1030; $cy = 204; $angle = -8
$kbX = $cx - $kbW / 2; $kbY = $cy - $kbH / 2
# (PowerShell variable names ignore case, so loop variables must not reuse $W/$H-style names.)
$keys = foreach ($row in 0..($rows.Count - 1)) {
    $keyX = $kbX
    foreach ($keyUnits in $rows[$row]) {
        [pscustomobject]@{ X = $keyX + $gap / 2; Y = $kbY + $row * $u + $gap / 2; W = $keyUnits * $u - $gap; H = $u - $gap }
        $keyX += $keyUnits * $u
    }
}

function Get-Stops($stops) { ($stops | ForEach-Object { '<stop offset="{0}" stop-color="{1}"/>' -f (N $_[0]), $_[1] }) -join '' }

function New-BannerSvg($t) {
    $sb = New-Object Text.StringBuilder
    $add = { param($s) [void]$sb.AppendLine($s) }
    & $add ('<svg xmlns="http://www.w3.org/2000/svg" width="{0}" height="{1}" viewBox="0 0 {0} {1}" role="img" aria-labelledby="t d">' -f $W, $H)
    & $add '<title id="t">Lightweight RGB</title>'
    & $add '<desc id="d">Lightweight lighting control for your keyboard. No vendor suite needed.</desc>'
    & $add '<defs>'
    & $add ('<linearGradient id="bg" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="{0}"/><stop offset="1" stop-color="{1}"/></linearGradient>' -f $t.BgFrom, $t.BgTo)
    & $add ('<linearGradient id="rainbow" gradientUnits="userSpaceOnUse" x1="{0}" y1="0" x2="{1}" y2="0">{2}</linearGradient>' -f (N $kbX), (N ($kbX + $kbW)), (Get-Stops $rainbow))
    & $add ('<linearGradient id="rgb" gradientUnits="userSpaceOnUse" x1="{0}" y1="0" x2="{1}" y2="0">{2}</linearGradient>' -f (N ($left + $title1.Width)), (N ($left + $title1.Width + $title2.Width)), (Get-Stops $rainbow))
    & $add ('<linearGradient id="icon" gradientUnits="userSpaceOnUse" x1="{0}" y1="0" x2="{1}" y2="0">{2}</linearGradient>' -f (N $barX), (N ($barX + $barW)), (Get-Stops $iconStops))
    & $add '<filter id="glow" x="-10%" y="-20%" width="120%" height="140%"><feGaussianBlur stdDeviation="9"/></filter>'
    & $add '<filter id="ambient" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="60"/></filter>'
    & $add ('<clipPath id="frame"><rect width="{0}" height="{1}"/></clipPath>' -f $W, $H)
    & $add '</defs>'
    & $add ('<rect width="{0}" height="{1}" fill="url(#bg)"/>' -f $W, $H)
    & $add '<g clip-path="url(#frame)">'
    & $add ('<g transform="rotate({0} {1} {2})">' -f $angle, (N $cx), (N $cy))
    & $add ('<rect x="{0}" y="{1}" width="{2}" height="{3}" rx="60" fill="url(#rainbow)" opacity="{4}" filter="url(#ambient)"/>' -f (N ($kbX + 40)), (N ($kbY + 20)), (N ($kbW - 80)), (N ($kbH - 40)), (N $t.Ambient))
    & $add ('<rect x="{0}" y="{1}" width="{2}" height="{3}" rx="24" fill="{4}" stroke="{5}" stroke-width="1.5"/>' -f (N ($kbX - $pad)), (N ($kbY - $pad)), (N ($kbW + 2 * $pad)), (N ($kbH + 2 * $pad)), $t.Deck, $t.DeckEdge)
    & $add ('<g fill="url(#rainbow)" opacity="{0}" filter="url(#glow)">' -f (N $t.Glow))
    foreach ($k in $keys) { & $add ('<rect x="{0}" y="{1}" width="{2}" height="{3}" rx="8"/>' -f (N $k.X), (N $k.Y), (N $k.W), (N $k.H)) }
    & $add '</g>'
    & $add '<g fill="url(#rainbow)">'
    foreach ($k in $keys) { & $add ('<rect x="{0}" y="{1}" width="{2}" height="{3}" rx="8"/>' -f (N $k.X), (N $k.Y), (N $k.W), (N $k.H)) }
    & $add '</g>'
    & $add ('<g fill="{0}" opacity="{1}">' -f $t.CapTop, (N $t.CapTopOpacity))
    foreach ($k in $keys) { & $add ('<rect x="{0}" y="{1}" width="{2}" height="{3}" rx="6.5"/>' -f (N ($k.X + 2.5)), (N ($k.Y + 2)), (N ($k.W - 5)), (N ($k.H - 6))) }
    & $add '</g>'
    & $add '</g>'
    & $add '</g>'
    & $add ('<rect x="{0}" y="{1}" width="{2}" height="{3}" rx="{4}" fill="url(#icon)"/>' -f (N $barX), (N $barY), (N $barW), (N $barH), (N (0.14 * $iconSize)))
    foreach ($i in 0..2) {
        & $add ('<rect x="{0}" y="{1}" width="{2}" height="{2}" rx="{3}" fill="#191C24" fill-opacity="0.9"/>' -f (N ($barX + $capGap + $i * ($capS + $capGap))), (N ($barY + $barH / 2 - $capS / 2)), (N $capS), (N ($capS * 0.18)))
    }
    & $add ('<path fill="{0}" d="{1}"/>' -f $t.Title, $title1.Data)
    & $add ('<path fill="url(#rgb)" d="{0}"/>' -f $title2.Data)
    & $add ('<path fill="{0}" d="{1}"/>' -f $t.Tagline, $tag1.Data)
    & $add ('<path fill="{0}" d="{1}"/>' -f $t.Tagline, $tag2.Data)
    & $add '</svg>'
    $sb.ToString()
}

# ---------------------------------------------------------------------------------------------
# 3. Write the SVGs and export PNGs
# ---------------------------------------------------------------------------------------------
$browser = @(
    "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
    "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe",
    "$env:ProgramFiles\Google\Chrome\Application\chrome.exe",
    "${env:ProgramFiles(x86)}\Google\Chrome\Application\chrome.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $browser) { throw 'Microsoft Edge or Google Chrome is needed to export the PNGs.' }

$utf8 = New-Object Text.UTF8Encoding($false)
foreach ($name in $themes.Keys) {
    $svgPath = Join-Path $docs "banner-$name.svg"
    $pngPath = Join-Path $docs "banner-$name.png"
    [IO.File]::WriteAllText($svgPath, ((New-BannerSvg $themes[$name]) -replace "`r`n", "`n"), $utf8)

    $profileDir = Join-Path ([IO.Path]::GetTempPath()) ('banner-render-' + [guid]::NewGuid().ToString('N'))
    if (Test-Path $pngPath) { Remove-Item $pngPath }
    $psi = New-Object Diagnostics.ProcessStartInfo $browser
    $psi.Arguments = ('--headless=new --disable-gpu --hide-scrollbars --force-device-scale-factor=1 --window-size={0},{1} ' +
        '--no-first-run --no-default-browser-check --disable-extensions --disable-sync --disable-background-networking ' +
        '--disable-component-update --disable-breakpad --virtual-time-budget=3000 --user-data-dir="{2}" --screenshot="{3}" "{4}"') -f $W, $H, $profileDir, $pngPath, ([Uri]$svgPath).AbsoluteUri
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $proc = [Diagnostics.Process]::Start($psi)
    if (-not $proc.WaitForExit(60000)) { $proc.Kill(); throw "The browser didn't finish rendering $svgPath" }
    Start-Sleep -Milliseconds 500
    Remove-Item $profileDir -Recurse -Force -ErrorAction SilentlyContinue
    if (-not (Test-Path $pngPath)) { throw "PNG export failed for $svgPath" }

    $png = [Windows.Media.Imaging.BitmapFrame]::Create((New-Object Uri $pngPath), [Windows.Media.Imaging.BitmapCreateOptions]::None, [Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
    Write-Host ('{0,-18} {1,6:N1} KB   {2,-18} {3,6:N1} KB, {4} x {5}' -f "banner-$name.svg", ((Get-Item $svgPath).Length / 1KB), "banner-$name.png", ((Get-Item $pngPath).Length / 1KB), $png.PixelWidth, $png.PixelHeight)
}
Write-Host ('Text block ends at x = {0:N0}; keyboard area starts around x = {1:N0}.' -f $textRight, ($kbX - $pad))
