<#
.SYNOPSIS
    Builds and packages IBM Mainframe Computer Room for Linux x64,
    producing portable/installable .tar.gz archives (ViewerOnly without mvs-tk5
    and/or FullWithTk5 including bundled mvs-tk5), complete with LF launcher
    and desktop installer scripts (run-computer-room.sh, install.sh, uninstall.sh).

.PARAMETER Version
    Optional release version string stamped into archive filenames.
    When omitted, derived from ProjectSettings bundleVersion + git commit count.

.PARAMETER Variant
    Which Linux release package(s) to build:
      - ViewerOnly  : .tar.gz with NO mvs-tk5 (safe for updates & custom OSes like VM/370)
      - FullWithTk5 : .tar.gz including bundled mvs-tk5
      - Both        : Produces both ViewerOnly and FullWithTk5 archives (default)

.PARAMETER SkipUnityBuild
    Skip running Unity batchmode build and package existing Builds\Linux\ output.

.PARAMETER BuildDir
    Optional explicit Linux build directory (defaults to Builds\Linux).

.PARAMETER UnityExe
    Optional path to Unity.exe (defaults to Unity 6000.6.10f1).
#>
[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$BuildDir = "",
    [ValidateSet("ViewerOnly", "FullWithTk5", "FullWithVm370", "Both", "All")]
    [string]$Variant = "All",
    [switch]$SkipUnityBuild,
    [switch]$SkipAgentBuild,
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

if ([string]::IsNullOrWhiteSpace($BuildDir)) {
    $BuildDir = Join-Path $ProjectRoot "Builds\Linux"
}
$ReleaseDir  = Join-Path $ProjectRoot "Releases"
$Tk5Src      = Join-Path $ProjectRoot "mvs-tk5"
$Tk5Dst      = Join-Path $BuildDir "mvs-tk5"
$Vm370Src    = Join-Path $ProjectRoot "VM370CE.V1.R1.2"
$Vm370Dst    = Join-Path $BuildDir "VM370CE.V1.R1.2"
$HttpRootSrc = Join-Path $ProjectRoot "herc-http-root"
$HttpRootDst = Join-Path $BuildDir "herc-http-root"

New-Item -ItemType Directory -Force -Path $BuildDir   | Out-Null
New-Item -ItemType Directory -Force -Path $ReleaseDir | Out-Null

$buildViewerOnly = ($Variant -eq "ViewerOnly"    -or $Variant -eq "Both" -or $Variant -eq "All")
$buildFullTk5    = ($Variant -eq "FullWithTk5"   -or $Variant -eq "Both" -or $Variant -eq "All")
$buildFullVm370  = ($Variant -eq "FullWithVm370" -or $Variant -eq "All")

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " IBM Mainframe Computer Room — Linux x64 Build & Packaging"  -ForegroundColor Cyan
Write-Host " Version: $Version  |  Variant: $Variant"                    -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

# 1. Unity Linux x64 Build
if (-not $SkipUnityBuild) {
    if (-not (Test-Path $UnityExe)) {
        throw "Unity.exe not found at '$UnityExe'. Pass -UnityExe or build manually in Unity and use -SkipUnityBuild."
    }

    Write-Host "[1/3] Running Unity Linux x64 batchmode build..." -ForegroundColor Yellow
    $logFile = Join-Path $ReleaseDir "unity_build_linux.log"
    $args = @(
        "-batchmode",
        "-quit",
        "-projectPath", $ProjectRoot,
        "-executeMethod", "ComputerRoom.Editor.ComputerRoomBuildCli.BuildLinux64",
        "-logFile", $logFile
    )
    $proc = Start-Process -FilePath $UnityExe -ArgumentList $args -Wait -PassThru -NoNewWindow
    if ($proc.ExitCode -ne 0) {
        throw "Unity Linux build failed with exit code $($proc.ExitCode). Check log: $logFile"
    }
    Write-Host "      Unity Linux build succeeded -> $BuildDir\ComputerRoom.x86_64" -ForegroundColor Green
} else {
    Write-Host "[1/3] Skipping Unity build (-SkipUnityBuild)." -ForegroundColor DarkGray
}

if (-not (Test-Path (Join-Path $BuildDir "ComputerRoom.x86_64"))) {
    throw "ComputerRoom.x86_64 not found in '$BuildDir'. Build for Linux x64 first or run without -SkipUnityBuild."
}

# 2. Verify USER_GUIDE.md, App Icon, Linux helper scripts (Unix LF), quietly bundle ComputerRoom.Agent sidecar, & optional mvs-tk5
Write-Host "[2/3] Staging USER_GUIDE.md, icon, and Linux helper scripts (LF)..." -ForegroundColor Yellow
Copy-Item -Path (Join-Path $ProjectRoot "USER_GUIDE.md") -Destination (Join-Path $BuildDir "USER_GUIDE.md") -Force
$pdfGuideSrc = Join-Path $ProjectRoot "USER_GUIDE.pdf"
if (Test-Path $pdfGuideSrc) {
    Copy-Item -Path $pdfGuideSrc -Destination (Join-Path $BuildDir "USER_GUIDE.pdf") -Force
}
$iconSrc = Join-Path $ProjectRoot "Assets\Art\Icons\ComputerRoomIcon.png"
if (Test-Path $iconSrc) {
    Copy-Item -Path $iconSrc -Destination (Join-Path $BuildDir "ComputerRoomIcon.png") -Force
}

$sidecarProj = Join-Path $ProjectRoot "Sidecar\ComputerRoom.Agent\ComputerRoom.Agent.csproj"
if (-not $SkipAgentBuild -and (Test-Path $sidecarProj)) {
    $agentDst = Join-Path $BuildDir "agent"
    if (Test-Path $agentDst) { Remove-Item $agentDst -Recurse -Force }
    New-Item -ItemType Directory -Path $agentDst -Force | Out-Null
    Write-Host "      Bundling ComputerRoom.Agent (linux-x64) quietly into $agentDst..." -ForegroundColor DarkGray
    & dotnet publish $sidecarProj -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o $agentDst --nologo -v quiet
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish ComputerRoom.Agent (linux-x64) failed with exit code $LASTEXITCODE"
    }
    Copy-Item (Join-Path $ProjectRoot "Sidecar\ComputerRoom.Agent\agent.config.example.json") (Join-Path $agentDst "agent.config.example.json") -Force
    Copy-Item (Join-Path $ProjectRoot "Sidecar\ComputerRoom.Agent\README.md") (Join-Path $agentDst "README.md") -Force
    Copy-Item (Join-Path $ProjectRoot "Sidecar\ComputerRoom.Agent\deploy\computerroom-agent.service") (Join-Path $agentDst "computerroom-agent.service") -Force
}

function Write-UnixLfFile([string]$Path, [string]$Content) {
    $lf = $Content.Replace("`r`n", "`n").Replace("`r", "`n")
    [System.IO.File]::WriteAllText($Path, $lf, (New-Object System.Text.UTF8Encoding($false)))
}

$runSh = @'
#!/usr/bin/env bash
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
chmod +x "$SCRIPT_DIR/ComputerRoom.x86_64" 2>/dev/null || true
if [ -f "$SCRIPT_DIR/mvs-tk5/mvs" ]; then
    chmod +x "$SCRIPT_DIR/mvs-tk5/mvs" 2>/dev/null || true
    chmod +x "$SCRIPT_DIR/mvs-tk5/hercules/linux/64/bin/"* 2>/dev/null || true
fi
if [ -d "$SCRIPT_DIR/VM370CE.V1.R1.2" ]; then
    chmod +x "$SCRIPT_DIR/VM370CE.V1.R1.2/"*.sh 2>/dev/null || true
    chmod +x "$SCRIPT_DIR/VM370CE.V1.R1.2/hercules/linux/64/bin/"* 2>/dev/null || true
fi
exec "$SCRIPT_DIR/ComputerRoom.x86_64" "$@"
'@
Write-UnixLfFile (Join-Path $BuildDir "run-computer-room.sh") $runSh

$installSh = @'
#!/usr/bin/env bash
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DEFAULT_DIR="$HOME/ComputerRoom"
DESKTOP_ID="computer-room"
APP_TITLE="Computer Room"
if [ -d "$SCRIPT_DIR/VM370CE.V1.R1.2" ]; then
    DEFAULT_DIR="$HOME/ComputerRoom-VM370"
    DESKTOP_ID="computer-room-vm370"
    APP_TITLE="VM-370CE Computer Room"
elif [ -d "$SCRIPT_DIR/mvs-tk5" ]; then
    DEFAULT_DIR="$HOME/ComputerRoom-TK5"
    DESKTOP_ID="computer-room-tk5"
    APP_TITLE="TK5 Computer Room"
fi
INSTALL_DIR="${1:-$DEFAULT_DIR}"
APP_MENU_DIR="$HOME/.local/share/applications"
USER_DESKTOP_DIR="$(command -v xdg-user-dir >/dev/null 2>&1 && xdg-user-dir DESKTOP 2>/dev/null || echo "$HOME/Desktop")"

echo "Installing IBM Mainframe Computer Room to: $INSTALL_DIR"
mkdir -p "$INSTALL_DIR" "$APP_MENU_DIR"

# Copy viewer files (excluding bundled mainframe dirs first so we never overwrite an existing mainframe system)
for item in "$SCRIPT_DIR"/*; do
    base="$(basename "$item")"
    [ "$base" = "mvs-tk5" ] && continue
    [ "$base" = "VM370CE.V1.R1.2" ] && continue
    rm -rf "$INSTALL_DIR/$base"
    cp -a "$item" "$INSTALL_DIR/$base"
done

# Only install bundled mvs-tk5 if present in this archive AND not already installed
if [ -d "$SCRIPT_DIR/mvs-tk5" ]; then
    if [ -d "$INSTALL_DIR/mvs-tk5" ]; then
        echo "Existing mvs-tk5 detected at $INSTALL_DIR/mvs-tk5 — keeping it untouched to preserve your data."
    else
        echo "Copying bundled mvs-tk5..."
        cp -a "$SCRIPT_DIR/mvs-tk5" "$INSTALL_DIR/mvs-tk5"
    fi
fi

# Only install bundled VM370CE.V1.R1.2 if present in this archive AND not already installed
if [ -d "$SCRIPT_DIR/VM370CE.V1.R1.2" ]; then
    if [ -d "$INSTALL_DIR/VM370CE.V1.R1.2" ]; then
        echo "Existing VM370CE.V1.R1.2 detected at $INSTALL_DIR/VM370CE.V1.R1.2 — keeping it untouched to preserve your data."
    else
        echo "Copying bundled VM370CE.V1.R1.2..."
        cp -a "$SCRIPT_DIR/VM370CE.V1.R1.2" "$INSTALL_DIR/VM370CE.V1.R1.2"
    fi
fi

chmod +x "$INSTALL_DIR/ComputerRoom.x86_64" "$INSTALL_DIR/run-computer-room.sh" "$INSTALL_DIR/install.sh" "$INSTALL_DIR/uninstall.sh" 2>/dev/null || true
if [ -f "$INSTALL_DIR/mvs-tk5/mvs" ]; then
    chmod +x "$INSTALL_DIR/mvs-tk5/mvs" 2>/dev/null || true
    chmod +x "$INSTALL_DIR/mvs-tk5/hercules/linux/64/bin/"* 2>/dev/null || true
fi
if [ -d "$INSTALL_DIR/VM370CE.V1.R1.2" ]; then
    chmod +x "$INSTALL_DIR/VM370CE.V1.R1.2/"*.sh 2>/dev/null || true
    chmod +x "$INSTALL_DIR/VM370CE.V1.R1.2/hercules/linux/64/bin/"* 2>/dev/null || true
fi

DESKTOP_CONTENT="[Desktop Entry]
Type=Application
Name=$APP_TITLE
Comment=3D IBM Mainframe Computer Center for Hercules (System/370 & IBM Z)
Exec=$INSTALL_DIR/run-computer-room.sh
Icon=$INSTALL_DIR/ComputerRoomIcon.png
Path=$INSTALL_DIR
Terminal=false
Categories=System;Emulator;Utility;
"

printf '%s' "$DESKTOP_CONTENT" > "$APP_MENU_DIR/$DESKTOP_ID.desktop"
chmod +x "$APP_MENU_DIR/$DESKTOP_ID.desktop" 2>/dev/null || true

if [ -d "$USER_DESKTOP_DIR" ]; then
    DESKTOP_SHORTCUT="$USER_DESKTOP_DIR/$DESKTOP_ID.desktop"
    printf '%s' "$DESKTOP_CONTENT" > "$DESKTOP_SHORTCUT"
    chmod +x "$DESKTOP_SHORTCUT" 2>/dev/null || true
    # Mark trusted on GNOME/Ubuntu so the icon is immediately launchable
    if command -v gio >/dev/null 2>&1; then
        gio set "$DESKTOP_SHORTCUT" metadata::trusted true 2>/dev/null || true
    fi
    echo "Desktop shortcut created: $DESKTOP_SHORTCUT"
fi

echo "Done! Launch from your Desktop icon, application menu, or run: $INSTALL_DIR/run-computer-room.sh"
'@
Write-UnixLfFile (Join-Path $BuildDir "install.sh") $installSh

$uninstallSh = @'
#!/usr/bin/env bash
set -euo pipefail
INSTALL_DIR="${1:-$HOME/ComputerRoom}"
USER_DESKTOP_DIR="$(command -v xdg-user-dir >/dev/null 2>&1 && xdg-user-dir DESKTOP 2>/dev/null || echo "$HOME/Desktop")"
rm -f "$HOME/.local/share/applications/computer-room.desktop"
rm -f "$USER_DESKTOP_DIR/computer-room.desktop"
echo "Removed Desktop and application menu launchers."
echo "NOTE: $INSTALL_DIR was left in place to protect any mvs-tk5 user data."
echo "To remove completely, run: rm -rf \"$INSTALL_DIR\""
'@
Write-UnixLfFile (Join-Path $BuildDir "uninstall.sh") $uninstallSh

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
        throw "robocopy failed with exit code $LASTEXITCODE"
    }
}

# Ensure TK5 unattended/mode is Unix LF "CONSOLE" (no CR) and mvs scripts use LF so Linux never falls back to hercules -d
if ($buildFullTk5 -and (Test-Path $Tk5Dst)) {
    $modePath = Join-Path $Tk5Dst "unattended\mode"
    if (Test-Path (Split-Path $modePath -Parent)) {
        Write-UnixLfFile $modePath "CONSOLE`n"
    }
    foreach ($shName in @("mvs", "mvs_ipl")) {
        $shPath = Join-Path $Tk5Dst $shName
        if (Test-Path $shPath) {
            Write-UnixLfFile $shPath ([System.IO.File]::ReadAllText($shPath))
        }
    }
}

if ($buildFullVm370 -and (Test-Path $Vm370Src)) {
    Write-Host "      Syncing VM370CE.V1.R1.2 into $Vm370Dst via robocopy..." -ForegroundColor Yellow
    & robocopy $Vm370Src $Vm370Dst /E /XO /R:1 /W:1 /NFL /NDL /NJH /NJS | Out-Null
    if ($LASTEXITCODE -ge 8) {
        throw "robocopy VM370CE.V1.R1.2 failed with exit code $LASTEXITCODE"
    }
    foreach ($shName in @("vm370ce-headless.sh", "vm370ce.sh")) {
        $shPath = Join-Path $Vm370Dst $shName
        if (Test-Path $shPath) {
            Write-UnixLfFile $shPath ([System.IO.File]::ReadAllText($shPath))
        }
    }
    if (Test-Path $HttpRootSrc) {
        Write-Host "      Syncing herc-http-root into $HttpRootDst via robocopy..." -ForegroundColor Yellow
        & robocopy $HttpRootSrc $HttpRootDst /E /XO /R:1 /W:1 /NFL /NDL /NJH /NJS | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "robocopy herc-http-root failed with exit code $LASTEXITCODE"
        }
    }
    $linHercSrc = Join-Path $Tk5Src "hercules\linux\64"
    $linHercDst = Join-Path $Vm370Dst "hercules\linux\64"
    if ((Test-Path $linHercSrc) -and -not (Test-Path (Join-Path $linHercDst "bin\hercules"))) {
        Write-Host "      Bundling Hercules Linux x64 runtime into VM370CE.V1.R1.2\hercules\linux\64..." -ForegroundColor Yellow
        & robocopy $linHercSrc $linHercDst /E /XO /R:1 /W:1 /NFL /NDL /NJH /NJS | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "robocopy VM370CE Linux Hercules runtime failed with exit code $LASTEXITCODE"
        }
    }
}

# 3. Package .tar.gz archive(s) via built-in tar.exe
$tarExe = (Get-Command tar -ErrorAction SilentlyContinue).Source
if (-not $tarExe) {
    throw "tar.exe not found in PATH. Windows 10/11 includes C:\Windows\System32\tar.exe."
}

if ($buildViewerOnly) {
    $viewerTar = Join-Path $ReleaseDir "ComputerRoom-Linux-x64-ViewerOnly-$Version.tar.gz"
    if (Test-Path $viewerTar) { Remove-Item $viewerTar -Force }
    Write-Host "[3/3] Creating Linux Viewer-Only archive -> $viewerTar ..." -ForegroundColor Yellow
    & $tarExe -czf $viewerTar `
        --exclude="mvs-tk5" `
        --exclude="VM370CE.V1.R1.2" `
        --exclude="herc-http-root" `
        --exclude="computer_room_config.json" `
        --exclude="*.log" `
        --exclude="*_ButDontShipItWithYourGame" `
        --exclude="*_BurstDebugInformation_DoNotShip" `
        -C $BuildDir .
    if ($LASTEXITCODE -ne 0) {
        throw "tar failed creating Viewer-Only Linux archive (exit $LASTEXITCODE)"
    }
    Write-Host "      Linux Viewer-Only .tar.gz created." -ForegroundColor Green
}

if ($buildFullTk5) {
    $fullTar = Join-Path $ReleaseDir "ComputerRoom-Linux-x64-$Version.tar.gz"
    if (Test-Path $fullTar) { Remove-Item $fullTar -Force }
    Write-Host "[3/3] Creating Linux Full TK5 archive (with mvs-tk5) -> $fullTar ..." -ForegroundColor Yellow
    & $tarExe -czf $fullTar `
        --exclude="VM370CE.V1.R1.2" `
        --exclude="herc-http-root" `
        --exclude="computer_room_config.json" `
        --exclude="*.log" `
        --exclude="*_ButDontShipItWithYourGame" `
        --exclude="*_BurstDebugInformation_DoNotShip" `
        -C $BuildDir .
    if ($LASTEXITCODE -ne 0) {
        throw "tar failed creating Full Linux archive (exit $LASTEXITCODE)"
    }
    Write-Host "      Linux Full TK5 .tar.gz created." -ForegroundColor Green
}

if ($buildFullVm370) {
    $vmTar = Join-Path $ReleaseDir "ComputerRoom-Linux-x64-VM370CE-$Version.tar.gz"
    if (Test-Path $vmTar) { Remove-Item $vmTar -Force }
    Write-Host "[3/3] Creating Linux VM/370-CE archive -> $vmTar ..." -ForegroundColor Yellow
    & $tarExe -czf $vmTar `
        --exclude="mvs-tk5" `
        --exclude="computer_room_config.json" `
        --exclude="*.log" `
        --exclude="*_ButDontShipItWithYourGame" `
        --exclude="*_BurstDebugInformation_DoNotShip" `
        -C $BuildDir .
    if ($LASTEXITCODE -ne 0) {
        throw "tar failed creating VM/370-CE Linux archive (exit $LASTEXITCODE)"
    }
    Write-Host "      Linux VM/370-CE .tar.gz created." -ForegroundColor Green
}

Write-Host ""
Write-Host "SUCCESS! Linux packaging complete in: $ReleaseDir" -ForegroundColor Green
