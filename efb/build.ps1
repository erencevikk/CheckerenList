# Builds the MSFS 2024 EFB app package (efb/checkerenlist-efb) from the sources in this folder.
# No MSFS SDK is needed: the package is static files plus manifest.json and layout.json.
# The package version is taken from the app version so updates stay in sync.
param([string]$Version = '')

$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path $here -Parent
if (!$Version) {
    [xml]$csproj = Get-Content (Join-Path $root 'src/CheckerenList.App/CheckerenList.App.csproj') -Raw
    $Version = [string]$csproj.Project.PropertyGroup.Version
}
if (!$Version) { throw 'Surum bulunamadi.' }

$out = Join-Path $here 'checkerenlist-efb'
$contentInfo = Join-Path $out 'ContentInfo/erencevikk-checkerenlist-efb'
$appOut = Join-Path $out 'html_ui/efb_ui/efb_apps/CheckerenList'
$appSrc = Join-Path $here 'PackageSources/CheckerenList'
New-Item -ItemType Directory -Force $contentInfo, $appOut | Out-Null

Copy-Item (Join-Path $here 'PackageDefinitions/erencevikk-checkerenlist-efb/ContentInfo/thumbnail.jpg') (Join-Path $contentInfo 'Thumbnail.jpg') -Force
# Keep the app's VERSION in sync with the package version in the built output.
$jsSource = Get-Content (Join-Path $appSrc 'CheckerenList.js') -Raw
$jsPatched = [regex]::Replace($jsSource, "var VERSION = '[^']*';", "var VERSION = '$Version';")
Set-Content -LiteralPath (Join-Path $appOut 'CheckerenList.js') -Value $jsPatched -Encoding utf8 -NoNewline
New-Item -ItemType Directory -Force (Join-Path $appOut 'Assets') | Out-Null
Copy-Item (Join-Path $appSrc 'Assets/app-icon.svg') (Join-Path $appOut 'Assets/app-icon.svg') -Force

$files = Get-ChildItem -LiteralPath $out -Recurse -File | Where-Object { $_.Name -notin 'manifest.json', 'layout.json' } | Sort-Object FullName
$total = ($files | Measure-Object Length -Sum).Sum
$entries = foreach ($file in $files) {
    $relative = $file.FullName.Substring($out.Length + 1).Replace('\', '/')
    [ordered]@{
        path = $relative
        size = [int64]$file.Length
        date = [int64]$file.LastWriteTimeUtc.ToFileTimeUtc()
    }
}
[ordered]@{ content = @($entries) } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $out 'layout.json') -Encoding utf8

$manifest = [ordered]@{
    dependencies = @()
    content_type = 'MISC'
    title = 'CheckerenList EFB'
    manufacturer = ''
    creator = 'Eren Cevik'
    package_version = $Version
    minimum_game_version = '1.0.0'
    export_type = 'Community'
    builder = 'CheckerenList'
    package_order_hint = 'MISC'
    release_notes = [ordered]@{ neutral = [ordered]@{ LastUpdate = 'CheckerenList MSFS 2024 EFB companion app.'; OlderHistory = '' } }
    total_package_size = "$([int64]$total)"
}
$manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $out 'manifest.json') -Encoding utf8
"Hazir: $out (surum $Version, $($files.Count) dosya, $total bayt)"
