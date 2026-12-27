<#
.SYNOPSIS
    Builds and packages IBM Mainframe Computer Room for Windows x64,
    including the bundled MVS 3.8j TK5 distribution, a portable ZIP,
    and an Inno Setup 6 Windows Installer (.exe).

.PARAMETER Version
    Optional release version string stamped into the installer/ZIP filenames.
    When omitted, automatically derived from ProjectSettings bundleVersion + git build number (e.g. 0.1.0.67).

.PARAMETER SkipUnityBuild
    Skip running Unity batchmode build and package the existing Builds\Windows\ output.

.PARAMETER SkipPortableZip
    Skip creating the portable .zip archive in Releases\.

.PARAMETER Variant
    Which release package set(s) to build:
      - ViewerOnly  : Portable ZIP + Setup EXE with NO mvs-tk5 (safe for updates & custom OSes like VM/370)
      - FullWithTk5 : Portable ZIP + Setup EXE including bundled mvs-tk5
      - Both        : Produces both ViewerOnly and FullWithTk5 sets (default)

.PARAMETER UnityExe
    Optional path to Unity.exe (auto-detected for Unity 6000.6.10f1 by default).
#>
[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$BuildDir = "",
    [ValidateSet("ViewerOnly", "FullWithTk5", "FullWithVm370", "Both", "All")]
    [string]$Variant = "All",
    [switch]$SkipUnityBuild,
    [switch]$SkipAgentBuild,
    [switch]$SkipPortableZip,
    [string]$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe"
)

$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $PSScriptRoot

# Auto-derive version + build number from Unity bundleVersion and git commit count when not explicitly provided
if ([string]::IsNullOrWhiteSpace($Version)) {
    $baseVer = "1.2.0"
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
$Vm370Src    = Join-Path $ProjectRoot "VM370CE.V1.R1.2"
$Vm370Dst    = Join-Path $BuildDir "VM370CE.V1.R1.2"
$HttpRootSrc = Join-Path $ProjectRoot "herc-http-root"
$HttpRootDst = Join-Path $BuildDir "herc-http-root"
$IssPath     = Join-Path $PSScriptRoot "ComputerRoom.iss"

New-Item -ItemType Directory -Force -Path $BuildDir | Out-Null
New-Item -ItemType Directory -Force -Path $ReleaseDir | Out-Null

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " IBM Mainframe Computer Room — Windows Build & Packaging"    -ForegroundColor Cyan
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

$buildViewerOnly = ($Variant -eq "ViewerOnly"    -or $Variant -eq "Both" -or $Variant -eq "All")
$buildFullTk5    = ($Variant -eq "FullWithTk5"   -or $Variant -eq "Both" -or $Variant -eq "All")
$buildFullVm370  = ($Variant -eq "FullWithVm370" -or $Variant -eq "All")

# 2. Verify USER_GUIDE.md, quietly bundle ComputerRoom.Agent sidecar (no shortcuts/icons), & Optional Bundled Mainframe Systems
Write-Host "[2/4] Verifying USER_GUIDE.md (Variant: $Variant)..." -ForegroundColor Yellow
Copy-Item -Path (Join-Path $ProjectRoot "USER_GUIDE.md") -Destination (Join-Path $BuildDir "USER_GUIDE.md") -Force
$pdfGuideSrc = Join-Path $ProjectRoot "USER_GUIDE.pdf"
if (Test-Path $pdfGuideSrc) {
    Copy-Item -Path $pdfGuideSrc -Destination (Join-Path $BuildDir "USER_GUIDE.pdf") -Force
}

$sidecarProj = Join-Path $ProjectRoot "Sidecar\ComputerRoom.Agent\ComputerRoom.Agent.csproj"
if (-not $SkipAgentBuild -and (Test-Path $sidecarProj)) {
    $agentDst = Join-Path $BuildDir "agent"
    if (Test-Path $agentDst) { Remove-Item $agentDst -Recurse -Force }
    New-Item -ItemType Directory -Path $agentDst -Force | Out-Null
    Write-Host "      Bundling ComputerRoom.Agent (win-x64) quietly into $agentDst..." -ForegroundColor DarkGray
    & dotnet publish $sidecarProj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=none -p:DebugSymbols=false -o $agentDst --nologo -v quiet
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish ComputerRoom.Agent (win-x64) failed with exit code $LASTEXITCODE"
    }
    Copy-Item (Join-Path $ProjectRoot "Sidecar\ComputerRoom.Agent\agent.config.example.json") (Join-Path $agentDst "agent.config.example.json") -Force
    Copy-Item (Join-Path $ProjectRoot "Sidecar\ComputerRoom.Agent\README.md") (Join-Path $agentDst "README.md") -Force
    Copy-Item (Join-Path $ProjectRoot "Sidecar\ComputerRoom.Agent\deploy\install-windows-service.ps1") (Join-Path $agentDst "install-windows-service.ps1") -Force
}

if ($buildFullTk5 -and (Test-Path $Tk5Src)) {
    if (-not (Test-Path (Join-Path $Tk5Src "conf\tk5.cnf")) -and (Test-Path (Join-Path $Tk5Src "mvs-tk5\conf\tk5.cnf"))) {
        Write-Warning "Detected double-nested mvs-tk5\mvs-tk5\ directory; using inner mvs-tk5 folder."
        $Tk5Src = Join-Path $Tk5Src "mvs-tk5"
    }
    if (-not (Test-Path (Join-Path $Tk5Src "conf\tk5.cnf"))) {
        throw "Invalid mvs-tk5 source at '$Tk5Src': missing conf\tk5.cnf. Ensure mvs-tk5 is not nested inside an extra subfolder."
    }
    Write-Host "      Syncing mvs-tk5 into $Tk5Dst via robocopy /MIR..." -ForegroundColor Yellow
    & robocopy $Tk5Src $Tk5Dst /MIR /R:1 /W:1 /NFL /NDL /NJH /NJS | Out-Null
    if ($LASTEXITCODE -ge 8) {
        throw "robocopy mvs-tk5 failed with exit code $LASTEXITCODE"
    }
}
if ($buildFullVm370 -and (Test-Path $Vm370Src)) {
    Write-Host "      Syncing VM370CE.V1.R1.2 into $Vm370Dst via robocopy..." -ForegroundColor Yellow
    & robocopy $Vm370Src $Vm370Dst /E /XO /R:1 /W:1 /NFL /NDL /NJH /NJS | Out-Null
    if ($LASTEXITCODE -ge 8) {
        throw "robocopy VM370CE.V1.R1.2 failed with exit code $LASTEXITCODE"
    }
    if (Test-Path $HttpRootSrc) {
        Write-Host "      Syncing herc-http-root into $HttpRootDst via robocopy..." -ForegroundColor Yellow
        & robocopy $HttpRootSrc $HttpRootDst /E /XO /R:1 /W:1 /NFL /NDL /NJH /NJS | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "robocopy herc-http-root failed with exit code $LASTEXITCODE"
        }
    }
    $winHercSrc = Join-Path $Tk5Src "hercules\windows\64"
    $winHercDst = Join-Path $Vm370Dst "hercules\windows\64"
    if ((Test-Path $winHercSrc) -and -not (Test-Path (Join-Path $winHercDst "hercules.exe"))) {
        Write-Host "      Bundling Hercules Windows x64 runtime into VM370CE.V1.R1.2\hercules\windows\64..." -ForegroundColor Yellow
        & robocopy $winHercSrc $winHercDst /E /XO /R:1 /W:1 /NFL /NDL /NJH /NJS | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "robocopy VM370CE Hercules runtime failed with exit code $LASTEXITCODE"
        }
    }
}
Write-Host "      Build folder verified: $BuildDir" -ForegroundColor Green

# 3. Optional Portable ZIP(s)
if (-not $SkipPortableZip) {
    if ($buildViewerOnly) {
        $viewerZip = Join-Path $ReleaseDir "ComputerRoom-Windows-Portable-ViewerOnly-$Version.zip"
        if (Test-Path $viewerZip) { Remove-Item $viewerZip -Force }
        Write-Host "[3/4] Creating Viewer-Only portable ZIP -> $viewerZip ..." -ForegroundColor Yellow
        $viewerItems = Get-ChildItem -Path $BuildDir | Where-Object {
            $_.Name -ne "mvs-tk5" -and
            $_.Name -ne "VM370CE.V1.R1.2" -and
            $_.Name -ne "herc-http-root" -and
            $_.Name -ne "computer_room_config.json" -and
            $_.Name -notlike "*.log" -and
            $_.Name -notlike "*_ButDontShipItWithYourGame" -and
            $_.Name -notlike "*_BurstDebugInformation_DoNotShip"
        } | Select-Object -ExpandProperty FullName
        Compress-Archive -Path $viewerItems -DestinationPath $viewerZip -CompressionLevel Optimal
        Write-Host "      Viewer-Only Portable ZIP created." -ForegroundColor Green
    }

    if ($buildFullTk5) {
        $zipPath = Join-Path $ReleaseDir "ComputerRoom-Windows-Portable-$Version.zip"
        if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
        Write-Host "[3/4] Creating Full portable ZIP (with mvs-tk5) -> $zipPath ..." -ForegroundColor Yellow
        $zipItems = Get-ChildItem -Path $BuildDir | Where-Object {
            $_.Name -ne "VM370CE.V1.R1.2" -and
            $_.Name -ne "herc-http-root" -and
            $_.Name -ne "computer_room_config.json" -and
            $_.Name -notlike "*.log" -and
            $_.Name -notlike "*_ButDontShipItWithYourGame" -and
            $_.Name -notlike "*_BurstDebugInformation_DoNotShip"
        } | Select-Object -ExpandProperty FullName
        Compress-Archive -Path $zipItems -DestinationPath $zipPath -CompressionLevel Optimal
        Write-Host "      Full TK5 Portable ZIP created." -ForegroundColor Green
    }

    if ($buildFullVm370) {
        $vmZipPath = Join-Path $ReleaseDir "ComputerRoom-Windows-Portable-VM370CE-$Version.zip"
        if (Test-Path $vmZipPath) { Remove-Item $vmZipPath -Force }
        Write-Host "[3/4] Creating VM/370-CE portable ZIP -> $vmZipPath ..." -ForegroundColor Yellow
        $vmZipItems = Get-ChildItem -Path $BuildDir | Where-Object {
            $_.Name -ne "mvs-tk5" -and
            $_.Name -ne "computer_room_config.json" -and
            $_.Name -notlike "*.log" -and
            $_.Name -notlike "*_ButDontShipItWithYourGame" -and
            $_.Name -notlike "*_BurstDebugInformation_DoNotShip"
        } | Select-Object -ExpandProperty FullName
        Compress-Archive -Path $vmZipItems -DestinationPath $vmZipPath -CompressionLevel Optimal
        Write-Host "      VM/370-CE Portable ZIP created." -ForegroundColor Green
    }
} else {
    Write-Host "[3/4] Skipping portable ZIP (-SkipPortableZip)." -ForegroundColor DarkGray
}

# 4. Compile Windows Installer(s) with Inno Setup 6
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
    Write-Host "    .\Packaging\Build-And-Package-Windows.ps1 -SkipUnityBuild -SkipPortableZip -Variant $Variant -Version $Version" -ForegroundColor White
    exit 0
}

function Invoke-IsccWithRetry {
    param(
        [string]$Label,
        [string[]]$IsccArgs,
        [int]$MaxAttempts = 3
    )
    for ($attempt = 1; $attempt -le $MaxAttempts; $attempt++) {
        & $iscc @IsccArgs
        if ($LASTEXITCODE -eq 0) {
            return
        }
        if ($attempt -lt $MaxAttempts) {
            Write-Warning "Inno Setup $Label attempt $attempt/$MaxAttempts failed (exit $LASTEXITCODE — often a transient antivirus lock on Setup.exe). Retrying in 3s..."
            Start-Sleep -Seconds 3
        } else {
            throw "Inno Setup $Label compilation failed with exit code $LASTEXITCODE after $MaxAttempts attempts"
        }
    }
}

if ($buildViewerOnly) {
    Write-Host "      Compiling Viewer-Only Installer (no mainframe OS)..." -ForegroundColor Yellow
    Invoke-IsccWithRetry -Label "Viewer-Only" -IsccArgs @("/DAppVersion=$Version", "/DBuildDir=$BuildDir", "/DOutputDir=$ReleaseDir", "/DBundleEdition=ViewerOnly", "/DIncludeTk5=0", $IssPath)
    Write-Host "      Viewer-Only Installer ready: $(Join-Path $ReleaseDir "ComputerRoom-Setup-ViewerOnly-$Version.exe")" -ForegroundColor Green
}

if ($buildFullTk5) {
    Write-Host "      Compiling Full Installer (with mvs-tk5)..." -ForegroundColor Yellow
    Invoke-IsccWithRetry -Label "Full" -IsccArgs @("/DAppVersion=$Version", "/DBuildDir=$BuildDir", "/DOutputDir=$ReleaseDir", "/DBundleEdition=MvsTk5", "/DIncludeTk5=1", $IssPath)
    Write-Host "      Full Installer ready: $(Join-Path $ReleaseDir "ComputerRoom-Setup-$Version.exe")" -ForegroundColor Green
}

if ($buildFullVm370) {
    Write-Host "      Compiling VM/370-CE Installer (with VM370CE.V1.R1.2 + herc-http-root)..." -ForegroundColor Yellow
    Invoke-IsccWithRetry -Label "VM/370-CE" -IsccArgs @("/DAppVersion=$Version", "/DBuildDir=$BuildDir", "/DOutputDir=$ReleaseDir", "/DBundleEdition=Vm370Ce", "/DIncludeTk5=0", $IssPath)
    Write-Host "      VM/370-CE Installer ready: $(Join-Path $ReleaseDir "ComputerRoom-Setup-VM370CE-$Version.exe")" -ForegroundColor Green
}

Write-Host ""
Write-Host "SUCCESS! Packaging complete in: $ReleaseDir" -ForegroundColor Green
