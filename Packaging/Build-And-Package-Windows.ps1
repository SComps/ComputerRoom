<#
.SYNOPSIS
    Builds and packages IBM System/370 Computer Room for Windows x64,
    including the bundled MVS 3.8j TK5 distribution, a portable ZIP,
    and an Inno Setup 6 Windows Installer (.exe).

.PARAMETER Version
    Optional release version string stamped into the installer/ZIP filenames.
    When omitted, automatically derived from ProjectSettings bundleVersion + git build number (e.g. 0.1.0.67).

.PARAMETER SkipUnityBuild
    Skip running Unity batchmode build and package the existing Builds\Windows\ output.

.PARAMETER SkipPortableZip
    Skip creating the portable .zip archive in Releases\.

.PARAMETER UnityExe
    Optional path to Unity.exe (auto-detected for Unity 6000.6.10f1 by default).
#>
[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$BuildDir = "",
    [switch]$SkipUnityBuild,
    [switch]$SkipPortableZip,
    [string]$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe"
)

$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $PSScriptRoot

# Auto-derive version + build number from Unity bundleVersion and git commit count when not explicitly provided
if ([string]::IsNullOrWhiteSpace($Version)) {
    $baseVer = "0.1.0"
    $projSettings = Join-Path $ProjectRoot "ProjectSettings\ProjectSettings.asset"
    if (Test-Path $projSettings) {
        $verLine = Select-String -Path $projSettings -Pattern '^\s*bundleVersion:\s*(.+)$' | Select-Object -First 1
        if ($verLine) {
            $parsed = $verLine.Matches[0].Groups[1].Value.Trim()
            if (-not [string]::IsNullOrWhiteSpace($parsed)) {
                $baseVer = $parsed
            }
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
if ([string]::IsNullOrWhiteSpace($BuildDir)) {
    $buildsWin = Join-Path $ProjectRoot "Builds\Windows"
    $legacyBuild = Join-Path $ProjectRoot "Build"
    if ($SkipUnityBuild -and -not (Test-Path (Join-Path $buildsWin "ComputerRoom.exe")) -and (Test-Path (Join-Path $legacyBuild "ComputerRoom.exe"))) {
        $BuildDir = $legacyBuild
    } else {
        $BuildDir = $buildsWin
    }
}
$ReleaseDir  = Join-Path $ProjectRoot "Releases"
$Tk5Src      = Join-Path $ProjectRoot "mvs-tk5"
$Tk5Dst      = Join-Path $BuildDir "mvs-tk5"
$IssPath     = Join-Path $PSScriptRoot "ComputerRoom.iss"

New-Item -ItemType Directory -Force -Path $BuildDir | Out-Null
New-Item -ItemType Directory -Force -Path $ReleaseDir | Out-Null

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " IBM System/370 Computer Room — Windows Build & Packaging"    -ForegroundColor Cyan
Write-Host " Version: $Version"                                            -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

# 1. Unity Windows x64 Build
if (-not $SkipUnityBuild) {
    if (-not (Test-Path $UnityExe)) {
        throw "Unity.exe not found at '$UnityExe'. Pass -UnityExe or build manually in Unity and use -SkipUnityBuild."
    }

    Write-Host "[1/4] Running Unity Windows x64 batchmode build..." -ForegroundColor Yellow
    $logFile = Join-Path $ReleaseDir "unity_build_windows.log"
    $args = @(
        "-batchmode",
        "-quit",
        "-projectPath", $ProjectRoot,
        "-executeMethod", "ComputerRoom.Editor.ComputerRoomBuildCli.BuildWindows64",
        "-logFile", $logFile
    )
    $proc = Start-Process -FilePath $UnityExe -ArgumentList $args -Wait -PassThru -NoNewWindow
    if ($proc.ExitCode -ne 0) {
        throw "Unity build failed with exit code $($proc.ExitCode). Check log: $logFile"
    }
    Write-Host "      Unity build succeeded -> $BuildDir\ComputerRoom.exe" -ForegroundColor Green
} else {
    Write-Host "[1/4] Skipping Unity build (-SkipUnityBuild)." -ForegroundColor DarkGray
}

if (-not (Test-Path (Join-Path $BuildDir "ComputerRoom.exe"))) {
    throw "ComputerRoom.exe not found in '$BuildDir'. Build in Unity (File -> Build Profiles -> Windows) into '$BuildDir' first, or run without -SkipUnityBuild."
}

# 2. Verify USER_GUIDE.md & Bundled mvs-tk5 in BuildDir
Write-Host "[2/4] Verifying USER_GUIDE.md and bundled mvs-tk5..." -ForegroundColor Yellow
Copy-Item -Path (Join-Path $ProjectRoot "USER_GUIDE.md") -Destination (Join-Path $BuildDir "USER_GUIDE.md") -Force

if ((Test-Path $Tk5Src) -and -not (Test-Path (Join-Path $Tk5Dst "mvs.bat"))) {
    Write-Host "      Copying mvs-tk5 into $Tk5Dst via robocopy..." -ForegroundColor Yellow
    & robocopy $Tk5Src $Tk5Dst /E /XO /R:1 /W:1 /NFL /NDL /NJH /NJS | Out-Null
    if ($LASTEXITCODE -ge 8) {
        throw "robocopy failed with exit code $LASTEXITCODE"
    }
}
Write-Host "      Build folder verified: $BuildDir" -ForegroundColor Green

# 3. Optional Portable ZIP
if (-not $SkipPortableZip) {
    $zipPath = Join-Path $ReleaseDir "ComputerRoom-Windows-Portable-$Version.zip"
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    Write-Host "[3/4] Creating portable ZIP -> $zipPath ..." -ForegroundColor Yellow
    $zipItems = Get-ChildItem -Path $BuildDir | Where-Object {
        $_.Name -notlike "*_ButDontShipItWithYourGame" -and $_.Name -notlike "*_BurstDebugInformation_DoNotShip"
    } | Select-Object -ExpandProperty FullName
    Compress-Archive -Path $zipItems -DestinationPath $zipPath -CompressionLevel Optimal
    Write-Host "      Portable ZIP created." -ForegroundColor Green
} else {
    Write-Host "[3/4] Skipping portable ZIP (-SkipPortableZip)." -ForegroundColor DarkGray
}

# 4. Compile Windows Installer with Inno Setup 6
Write-Host "[4/4] Compiling Windows Installer (Inno Setup 6)..." -ForegroundColor Yellow
$isccCandidates = @(
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe",
    (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    $cmd = Get-Command iscc -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}

if (-not $iscc) {
    Write-Warning "Inno Setup 6 (ISCC.exe) is not installed on this machine."
    Write-Host "Install Inno Setup 6 with one command:" -ForegroundColor Cyan
    Write-Host "    winget install --id JRSoftware.InnoSetup -e" -ForegroundColor White
    Write-Host "Then re-run:" -ForegroundColor Cyan
    Write-Host "    .\Packaging\Build-And-Package-Windows.ps1 -SkipUnityBuild -SkipPortableZip -Version $Version" -ForegroundColor White
    exit 0
}

& $iscc "/DAppVersion=$Version" "/DBuildDir=$BuildDir" "/DOutputDir=$ReleaseDir" $IssPath
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup compilation failed with exit code $LASTEXITCODE"
}

$setupExe = Join-Path $ReleaseDir "ComputerRoom-Setup-$Version.exe"
Write-Host ""
Write-Host "SUCCESS! Windows Installer ready: $setupExe" -ForegroundColor Green
