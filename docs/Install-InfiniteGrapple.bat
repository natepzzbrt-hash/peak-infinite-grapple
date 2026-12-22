@echo off
title Infinite Grapple installer for PEAK
rem Finds PEAK, adds the BepInEx mod loader if it is missing, then adds the mod.
rem Everything below the #PS# line is the readable PowerShell script this file runs.
rem If it can't find PEAK, drag your PEAK folder onto this file.
set "IG_SELF=%~f0"
set "IG_DIR=%~1"
powershell -NoProfile -Command "$t=[IO.File]::ReadAllText($env:IG_SELF); $m='#PS'+'#'; & ([scriptblock]::Create($t.Substring($t.LastIndexOf($m)+4)))"
set "IG_CODE=%errorlevel%"
echo.
if not defined IG_NOPAUSE pause
exit /b %IG_CODE%
#PS#
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$loader = @{ Name = 'BepInEx mod loader'; Url = 'https://thunderstore.io/package/download/BepInEx/BepInExPack_PEAK/5.4.75301/'; Hash = 'a71432613ab0b2f560046bc341d949c9d853b4f5d5223ab5e7f2ef1f113522e7' }
$mod = @{ Name = 'Infinite Grapple'; Url = 'https://natepzzbrt-hash.github.io/peak-infinite-grapple/InfiniteGrapple.zip'; Hash = '014334e1f6d1e8b8600f1c0bc58c5b9ee2463ccfc8c967b7512f1d765ed90135' }

function Test-Peak($dir) { $dir -and (Test-Path -LiteralPath (Join-Path $dir 'PEAK.exe')) }

function Find-Peak {
    if (Test-Peak $env:IG_DIR) { return $env:IG_DIR }
    $steam = @()
    foreach ($k in @(@('HKCU:\Software\Valve\Steam', 'SteamPath'), @('HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'InstallPath'))) {
        $p = (Get-ItemProperty -Path $k[0] -ErrorAction SilentlyContinue).($k[1])
        if ($p) { $steam += $p }
    }
    $libs = @($steam)
    foreach ($s in $steam) {
        $vdf = Join-Path $s 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf) {
            foreach ($m in [regex]::Matches([IO.File]::ReadAllText($vdf), '"path"\s+"([^"]+)"')) { $libs += $m.Groups[1].Value.Replace('\\', '\') }
        }
    }
    foreach ($l in $libs) {
        $dir = "$l\steamapps\common\PEAK"
        if (Test-Peak $dir) { return $dir.Replace('/', '\') }
    }
}

function Get-Package($item, $work) {
    $zip = Join-Path $work ([guid]::NewGuid().ToString('N') + '.zip')
    Write-Host "Downloading $($item.Name)..."
    Invoke-WebRequest -Uri $item.Url -OutFile $zip -UseBasicParsing
    if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $item.Hash) {
        throw "The $($item.Name) download isn't the file this installer expects. Get the newest installer from the website and try again."
    }
    $out = $zip.Replace('.zip', '')
    Expand-Archive -LiteralPath $zip -DestinationPath $out
    $out
}

$work = Join-Path ([IO.Path]::GetTempPath()) ('InfiniteGrapple-' + [guid]::NewGuid().ToString('N'))
try {
    Write-Host ''
    Write-Host '  INFINITE GRAPPLE FOR PEAK' -ForegroundColor Yellow
    Write-Host ''
    $peak = Find-Peak
    if (-not $peak) { throw "Couldn't find PEAK. In Steam, right-click PEAK, then Manage, then Browse local files. Drag that PEAK folder onto this installer file." }
    Write-Host "Found PEAK: $peak"
    if (Get-Process -Name PEAK -ErrorAction SilentlyContinue) { throw 'PEAK is running. Close it, then run this installer again.' }
    New-Item -ItemType Directory -Path $work | Out-Null

    if ((Test-Path -LiteralPath "$peak\winhttp.dll") -and (Test-Path -LiteralPath "$peak\BepInEx\core\BepInEx.dll")) {
        Write-Host 'BepInEx is already installed, leaving it as it is.'
    } else {
        $from = Join-Path (Get-Package $loader $work) 'BepInExPack_PEAK'
        Get-ChildItem -LiteralPath $from -Force | Copy-Item -Destination $peak -Recurse -Force
    }
    $from = Get-Package $mod $work
    $to = "$peak\BepInEx\plugins\InfiniteGrapple"
    New-Item -ItemType Directory -Path $to -Force | Out-Null
    Copy-Item -LiteralPath "$from\BepInEx\plugins\InfiniteGrapple\InfiniteGrapple.dll" -Destination $to -Force

    Write-Host ''
    Write-Host 'Done! Start PEAK from Steam. Press F to hook, hold P for the rocket.' -ForegroundColor Green
    Write-Host "To remove the mod, delete this folder: $to"
    $code = 0
} catch {
    Write-Host ''
    Write-Host "Not installed. $($_.Exception.Message)" -ForegroundColor Red
    $code = 1
} finally {
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
}
exit $code
