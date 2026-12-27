# Test the source and publish a new, self-contained Windows x64 distribution.
param(
    [string]$OutputDirectory = '',
    [string]$DotNetPath = 'dotnet',
    [string]$VoiceModel = '',
    [string]$SimConnectDll = '',
    [switch]$NoRestore
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$app = Join-Path $root 'src/CheckerenList.App/CheckerenList.App.csproj'
$tests = Join-Path $root 'tests/CheckerenList.Tests/CheckerenList.Tests.csproj'
[xml]$project = Get-Content $app -Raw
$version = [string]$project.Project.PropertyGroup.Version
$out = if ($OutputDirectory) { [IO.Path]::GetFullPath($OutputDirectory) } else { Join-Path $root "dist/CheckerenList-$version" }
if (Test-Path -LiteralPath $out) { throw "Yayın hedefi zaten var. Yeni bir klasör seç: $out" }
$stage = "$out.stage-$([guid]::NewGuid().ToString('N'))"
$sdk = (Get-Command $DotNetPath -ErrorAction Stop).Source
[string[]]$restore = if ($NoRestore) { '--no-restore' } else { '-p:NuGetAuditMode=all', '-warnaserror:NU1900,NU1901,NU1902,NU1903,NU1904' }

if (!$SimConnectDll) {
    $SimConnectDll = @($env:MSFS2024_SDK, $env:MSFS_SDK, 'C:\MSFS 2024 SDK', 'C:\MSFS SDK') |
        Where-Object { $_ -and [IO.Path]::IsPathFullyQualified($_) } |
        ForEach-Object { Join-Path $_ 'SimConnect SDK/lib/SimConnect.dll' } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
}
if (!$SimConnectDll) { throw 'SimConnect.dll bulunamadı. MSFS SDK kurulumunu kontrol et veya -SimConnectDll ile x64 DLL yolunu ver.' }
$simConnect = Get-Item -LiteralPath $SimConnectDll
if ($simConnect.Name -ine 'SimConnect.dll' -or $simConnect.PSIsContainer) { throw 'MSFS SDK içindeki SimConnect.dll dosyasını seç.' }
$reader = [IO.BinaryReader]::new([IO.File]::OpenRead($simConnect.FullName))
try {
    if ($reader.BaseStream.Length -lt 88 -or $reader.ReadUInt16() -ne 0x5A4D) { throw 'Geçersiz SimConnect DLL başlığı.' }
    $reader.BaseStream.Position = 0x3C
    $header = $reader.ReadInt32()
    if ($header -lt 64 -or $header -gt $reader.BaseStream.Length - 24) { throw 'Geçersiz SimConnect PE başlığı.' }
    $reader.BaseStream.Position = $header
    if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne 0x8664) { throw 'Paket x64 SimConnect.dll gerektirir.' }
    $reader.BaseStream.Position = $header + 22
    if (!($reader.ReadUInt16() -band 0x2000)) { throw 'SimConnect dosyası bir DLL olmalı.' }
}
finally { $reader.Dispose() }

Push-Location $root
try {
    & $sdk build $tests -c Release -m:1 --nologo @restore
    if ($LASTEXITCODE -ne 0) { throw 'Test derlemesi başarısız.' }
    & $sdk run --project $tests -c Release --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Testler geçmedi.' }
    & $sdk publish $app -c Release -r win-x64 --self-contained true -o $stage --nologo -m:1 @restore
    if ($LASTEXITCODE -ne 0) { throw 'Yayın başarısız.' }

    foreach ($folder in 'profiles', 'profiles/checklists', 'samples', 'recordings') {
        $pattern = if ($folder -eq 'recordings') { '*.wav' } else { '*.json' }
        $target = Join-Path $stage $folder
        New-Item -ItemType Directory -Force $target | Out-Null
        Get-ChildItem -LiteralPath (Join-Path $root $folder) -File -Filter $pattern |
            Copy-Item -Destination $target
    }
    Get-ChildItem -LiteralPath $stage -Filter '*.pdb' -File | Remove-Item

    $efbOut = Join-Path $stage 'efb/checkerenlist-efb'
    New-Item -ItemType Directory -Force $efbOut | Out-Null
    Copy-Item -LiteralPath (Join-Path $root 'efb/checkerenlist-efb') -Destination (Join-Path $stage 'efb') -Recurse -Force

    Copy-Item -LiteralPath $simConnect.FullName -Destination (Join-Path $stage 'SimConnect.dll')

    $defaultModel = Join-Path $root 'models/vosk-model-en-us-0.22-lgraph'
    $model = if ($VoiceModel) { $VoiceModel } else { $defaultModel }
    if (!(Test-Path -LiteralPath (Join-Path $model 'am/final.mdl'))) { throw "Ses modeli eksik: $model" }
    $modelPath = (Resolve-Path -LiteralPath $model).Path
    New-Item -ItemType Directory -Force (Join-Path $stage 'models') | Out-Null
    Copy-Item -LiteralPath $modelPath -Destination (Join-Path $stage 'models') -Recurse
    Copy-Item -LiteralPath (Join-Path $root 'docs/CheckerenList_Kilavuz.pdf') -Destination $stage
    Copy-Item (Join-Path $root 'tools/paket/*') -Destination $stage

    foreach ($needed in 'CheckerenList.exe', 'CheckerenList.dll', 'CheckerenList.runtimeconfig.json', 'SimConnect.dll', 'libvosk.dll',
        'profiles/fenix-a320.json', 'profiles/checklists/a32x.json', 'samples/fenix-yer-akisi.json',
        'recordings/q_parking_brake.wav', 'recordings/sys.ten_thousand_flow.wav',
        'efb/checkerenlist-efb/manifest.json', 'efb/checkerenlist-efb/html_ui/efb_ui/efb_apps/CheckerenList/CheckerenList.js',
        'CheckerenList_Kilavuz.pdf', 'BENI OKU.txt', 'LISANSLAR.txt') {
        if (!(Test-Path -LiteralPath (Join-Path $stage $needed))) { throw "Pakette eksik: $needed" }
    }
    $runtime = (Get-Content -LiteralPath (Join-Path $stage 'CheckerenList.runtimeconfig.json') -Raw |
        ConvertFrom-Json).runtimeOptions.includedFrameworks
    if ($runtime.Count -eq 0 -or ($runtime | Where-Object { $_.version -notlike '10.0.*' })) {
        throw 'Paket .NET 10 çalışma zamanı ile üretilmedi.'
    }
    $productVersion = (Get-Item -LiteralPath (Join-Path $stage 'CheckerenList.exe')).VersionInfo.ProductVersion
    # The .NET SDK appends +<commit> to an informational version in a Git checkout.
    if (($productVersion -split '\+', 2)[0] -ne $version) {
        throw 'EXE sürümü kaynak sürümüyle eşleşmiyor.'
    }
    $stagePrefix = $stage.TrimEnd('\', '/').Length + 1
    $files = Get-ChildItem -LiteralPath $stage -Recurse -File | Sort-Object FullName | ForEach-Object {
        [ordered]@{
            path = $_.FullName.Substring($stagePrefix).Replace('\', '/')
            bytes = $_.Length
            sha256 = (Get-FileHash -LiteralPath $_.FullName).Hash
        }
    }
    [ordered]@{
        version = $version
        sdk = (& $sdk --version)
        runtime = $runtime
        includesLocalSimConnect = $true
        files = @($files)
    } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $stage 'paket-manifest.json') -Encoding utf8
    [IO.Directory]::Move($stage, $out)
    "Hazır: $(Join-Path $out 'CheckerenList.exe')"
}
finally {
    Pop-Location
}
