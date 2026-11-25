<#
.SYNOPSIS
    One-command release publisher for IBM System/370 Computer Room.
    Builds and verifies all 4 Windows x64 release artifacts + SHA256SUMS:
      1. ComputerRoom-Windows-Portable-ViewerOnly-<Version>.zip   (No mvs-tk5 — safe for updates & VM/370)
      2. ComputerRoom-Setup-ViewerOnly-<Version>.exe              (No mvs-tk5 installer)
      3. ComputerRoom-Windows-Portable-<Version>.zip              (Full bundle with mvs-tk5)
      4. ComputerRoom-Setup-<Version>.exe                         (Full bundle installer with mvs-tk5)

.PARAMETER Version
    Optional version string. When omitted, derived automatically from ProjectSettings bundleVersion + git commit count.

.PARAMETER SkipUnityBuild
    Package the existing Unity Windows build (Builds\Windows or Build) without invoking Unity batchmode.
    Use this when Unity Editor is currently open and you just built from File -> Build Profiles -> Windows.

.PARAMETER BuildDir
    Optional explicit Unity Windows build output directory.

.PARAMETER UnityExe
    Optional path to Unity.exe (defaults to Unity 6000.6.10f1).

.EXAMPLE
    .\Packaging\Publish-All-Releases.ps1
    .\Packaging\Publish-All-Releases.ps1 -SkipUnityBuild
    .\Packaging\Publish-All-Releases.ps1 -SkipUnityBuild -Version 0.2.0
#>
[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$BuildDir = "",
    [switch]$SkipUnityBuild,
    [string]$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe"
)

$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $PSScriptRoot
$ReleaseDir  = Join-Path $ProjectRoot "Releases"
$PackScript  = Join-Path $PSScriptRoot "Build-And-Package-Windows.ps1"
$LockFile    = Join-Path $ProjectRoot "Temp\UnityLockfile"

if (-not (Test-Path $PackScript)) {
    throw "Packaging script not found: $PackScript"
}

# Derive exact version once so filenames and SHA256SUMS match 100%
if ([string]::IsNullOrWhiteSpace($Version)) {
    $baseVer = "0.1.0"
    $projSettings = Join-Path $ProjectRoot "ProjectSettings\ProjectSettings.asset"
    if (Test-Path $projSettings) {
        $verLine = Select-String -Path $projSettings -Pattern '^\s*bundleVersion:\s*(.+)$' | Select-Object -First 1
        if ($verLine) {
            $parsed = $verLine.Matches[0].Groups[1].Value.Trim()
            if (-not [string]::IsNullOrWhiteSpace($parsed)) { $baseVer = $parsed }
        }
    }

    $buildNum = "0"
    try {
        $gitCount = (& git -C $ProjectRoot rev-list --count HEAD 2>$null)
        if ($LASTEXITCODE -eq 0 -and -not [string]::IsNullOrWhiteSpace($gitCount)) {
            $buildNum = $gitCount.Trim()
        }
    } catch { }

    $Version = "$baseVer.$buildNum"
}

if (-not $SkipUnityBuild -and (Test-Path $LockFile)) {
    Write-Warning "Unity Editor appears to have this project open (Temp\UnityLockfile exists)."
    Write-Host "Unity cannot run a batchmode build while the Editor is open." -ForegroundColor Yellow
    Write-Host "Either close Unity Editor and re-run, OR build in Unity and run:" -ForegroundColor Cyan
    Write-Host "    .\Packaging\Publish-All-Releases.ps1 -SkipUnityBuild -Version $Version" -ForegroundColor White
    exit 1
}

Write-Host "================================================================" -ForegroundColor Cyan
Write-Host " IBM System/370 Computer Room — Publish All 4 Release Variants"   -ForegroundColor Cyan
Write-Host " Version: $Version"                                               -ForegroundColor Cyan
Write-Host "================================================================" -ForegroundColor Cyan

$packArgs = @{
    Version  = $Version
    Variant  = "Both"
    UnityExe = $UnityExe
}
if (-not [string]::IsNullOrWhiteSpace($BuildDir)) { $packArgs.BuildDir = $BuildDir }
if ($SkipUnityBuild) { $packArgs.SkipUnityBuild = $true }

& $PackScript @packArgs
if ($LASTEXITCODE -ne 0) {
    throw "Build-And-Package-Windows.ps1 exited with code $LASTEXITCODE"
}

$expectedFiles = @(
    "ComputerRoom-Windows-Portable-ViewerOnly-$Version.zip",
    "ComputerRoom-Setup-ViewerOnly-$Version.exe",
    "ComputerRoom-Windows-Portable-$Version.zip",
    "ComputerRoom-Setup-$Version.exe"
)

Write-Host ""
Write-Host "================================================================" -ForegroundColor Green
Write-Host " Release Artifacts ($ReleaseDir)"                                 -ForegroundColor Green
Write-Host "================================================================" -ForegroundColor Green

$checksumLines = New-Object System.Collections.Generic.List[string]
$missing = New-Object System.Collections.Generic.List[string]

foreach ($name in $expectedFiles) {
    $full = Join-Path $ReleaseDir $name
    if (Test-Path $full) {
        $fi = Get-Item $full
        $mb = [Math]::Round($fi.Length / 1MB, 1)
        $hash = (Get-FileHash -Path $full -Algorithm SHA256).Hash.ToLowerInvariant()
        $checksumLines.Add("$hash  $name")
        Write-Host ("  [OK] {0,-58} {1,8:N1} MB" -f $name, $mb) -ForegroundColor White
    } else {
        $missing.Add($name)
        Write-Host ("  [MISSING] {0}" -f $name) -ForegroundColor Red
    }
}

if ($checksumLines.Count -gt 0) {
    $sumFile = Join-Path $ReleaseDir "SHA256SUMS-$Version.txt"
    $checksumLines | Set-Content -Path $sumFile -Encoding ASCII
    Write-Host ""
    Write-Host "SHA-256 checksums written to: $sumFile" -ForegroundColor Cyan
}

if ($missing.Count -gt 0) {
    Write-Warning "Some expected release files were not created (e.g., if Inno Setup 6 ISCC.exe is not installed)."
    exit 1
}

Write-Host ""
Write-Host "ALL 4 PUBLISH ARTIFACTS READY!" -ForegroundColor Green
