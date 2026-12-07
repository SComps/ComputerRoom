<#
.SYNOPSIS
    Safely migrates legacy IBM Mainframe Computer Room installations (Program Files, Per-User,
    separate TK5 / VM370 folders, and AppData\LocalLow configs) into a unified self-contained
    directory (default C:\ComputerRoom) with C:\ComputerRoom\Profiles\.

.DESCRIPTION
    Invoked automatically by ComputerRoom Setup before installing files, or runnable standalone.
    Never deletes any legacy source folder unless robocopy succeeds with exit code < 8.
    Writes a complete transcript to <TargetDir>\migration.log.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$TargetDir,

    [Parameter(Mandatory = $false)]
    [string]$SourceDirs = "",

    [Parameter(Mandatory = $false)]
    [string]$UserProfileDir = "",

    [switch]$CleanupLegacyRegistry,
    [switch]$CleanupAppData
)

$ErrorActionPreference = "Stop"

function Normalize-DirPath([string]$p) {
    if ([string]::IsNullOrWhiteSpace($p)) { return "" }
    try {
        return ([System.IO.Path]::GetFullPath($p.Trim().Trim('"'))).TrimEnd('\', '/')
    } catch {
        return $p.Trim().Trim('"').TrimEnd('\', '/')
    }
}

$target = Normalize-DirPath $TargetDir
if ([string]::IsNullOrWhiteSpace($target)) {
    Write-Error "TargetDir is empty."
    exit 1
}

# 1) Safety check: refuse to migrate if Hercules is currently running (DASD files would be locked/corrupted)
$hercProcs = Get-Process -Name "hercules", "hercules64" -ErrorAction SilentlyContinue
if ($hercProcs) {
    Write-Error "Hercules is currently running. Shut down Hercules cleanly before migrating."
    exit 2
}

New-Item -ItemType Directory -Force -Path $target | Out-Null
$profilesDir = Join-Path $target "Profiles"
New-Item -ItemType Directory -Force -Path $profilesDir | Out-Null
$logPath = Join-Path $target "migration.log"

function Write-MigLog([string]$msg) {
    $ts = (Get-Date).ToString("yyyy-MM-dd HH:mm:ss")
    $line = "[$ts] $msg"
    Add-Content -LiteralPath $logPath -Value $line -Encoding UTF8 -ErrorAction SilentlyContinue
}

Write-MigLog "=== Computer Room Migration Started ==="
Write-MigLog "TargetDir: $target"
Write-MigLog "SourceDirs raw: $SourceDirs"

# Parse & deduplicate source directories
$sourceList = New-Object System.Collections.Generic.List[string]
if (-not [string]::IsNullOrWhiteSpace($SourceDirs)) {
    foreach ($raw in ($SourceDirs -split ';')) {
        $norm = Normalize-DirPath $raw
        if ([string]::IsNullOrWhiteSpace($norm)) { continue }
        if ($norm.Equals($target, [System.StringComparison]::OrdinalIgnoreCase)) { continue }
        if (-not (Test-Path -LiteralPath $norm -PathType Container)) { continue }
        $exists = $false
        foreach ($item in $sourceList) {
            if ($item.Equals($norm, [System.StringComparison]::OrdinalIgnoreCase)) { $exists = $true; break }
        }
        if (-not $exists) {
            $sourceList.Add($norm)
        }
    }
}

# 2) Stop any running ComputerRoom / UnityCrashHandler64 processes in source or target dirs
$dirsToCheck = @($target) + $sourceList.ToArray()
try {
    $crProcs = Get-Process -Name "ComputerRoom", "UnityCrashHandler64", "UnityCrashHandler32" -ErrorAction SilentlyContinue
    foreach ($p in $crProcs) {
        try {
            $exe = $p.Path
            if (-not $exe) { continue }
            foreach ($d in $dirsToCheck) {
                if ($exe.StartsWith($d, [System.StringComparison]::OrdinalIgnoreCase)) {
                    Write-MigLog "Stopping process $($p.ProcessName) (PID $($p.Id)) from $exe"
                    Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
                    break
                }
            }
        } catch { }
    }
} catch { }

# 3) Copy mainframe OS folders (mvs-tk5, VM370CE.V1.R1.2, herc-http-root, Profiles, custom folders)
#    from every legacy install directory into TargetDir, skipping old ComputerRoom binaries.
$migratedSources = New-Object System.Collections.Generic.List[string]

foreach ($src in $sourceList) {
    Write-MigLog "Migrating data from '$src' -> '$target'..."
    $roboArgs = @(
        $src,
        $target,
        "/E",
        "/R:2",
        "/W:1",
        "/NP",
        "/NFL",
        "/NDL",
        "/XD", "ComputerRoom_Data", "agent", "MonoBleedingEdge", "D3D12",
        "/XF", "ComputerRoom.exe", "UnityPlayer.dll", "UnityCrashHandler64.exe",
               "dstorage.dll", "dstoragecore.dll", "USER_GUIDE.md", "USER_GUIDE.pdf", "unins*.*"
    )
    & robocopy @roboArgs | Out-Null
    $rc = $LASTEXITCODE
    Write-MigLog "robocopy '$src' finished with exit code $rc"
    if ($rc -ge 8) {
        Write-MigLog "ERROR: robocopy failed (code $rc) for '$src'. Aborting migration; original files preserved."
        exit 10
    }
    $migratedSources.Add($src)
}

# 4) Migrate legacy AppData\LocalLow\ComputerRoom\ComputerRoom configs into <TargetDir>\Profiles\
$userProfilesToScan = New-Object System.Collections.Generic.List[string]
if (-not [string]::IsNullOrWhiteSpace($UserProfileDir) -and (Test-Path -LiteralPath $UserProfileDir)) {
    $userProfilesToScan.Add((Normalize-DirPath $UserProfileDir))
}
$envProf = Normalize-DirPath $env:USERPROFILE
if (-not [string]::IsNullOrWhiteSpace($envProf)) {
    $dup = $false
    foreach ($u in $userProfilesToScan) {
        if ($u.Equals($envProf, [System.StringComparison]::OrdinalIgnoreCase)) { $dup = $true; break }
    }
    if (-not $dup) { $userProfilesToScan.Add($envProf) }
}

$newestConfigPath = ""
$newestConfigTime = [DateTime]::MinValue
$appDataRootsFound = New-Object System.Collections.Generic.List[string]

function Copy-JsonIfMissing([string]$srcFile, [string]$dstFile, [string]$forceProfileName = "") {
    if (-not (Test-Path -LiteralPath $srcFile -PathType Leaf)) { return }
    try {
        $mtime = (Get-Item -LiteralPath $srcFile).LastWriteTimeUtc
        if ($mtime -gt $script:newestConfigTime) {
            $script:newestConfigTime = $mtime
            $script:newestConfigPath = $dstFile
        }
        if (-not (Test-Path -LiteralPath $dstFile -PathType Leaf)) {
            $txt = [System.IO.File]::ReadAllText($srcFile)
            if (-not [string]::IsNullOrWhiteSpace($forceProfileName)) {
                $txt = [System.Text.RegularExpressions.Regex]::Replace(
                    $txt,
                    '"ProfileName"\s*:\s*"[^"]*"',
                    "`"ProfileName`": `"$forceProfileName`"")
            }
            [System.IO.File]::WriteAllText($dstFile, $txt, [System.Text.UTF8Encoding]::new($false))
            Write-MigLog "Migrated profile JSON: '$srcFile' -> '$dstFile'"
        }
    } catch {
        Write-MigLog "Warning migrating '$srcFile': $($_.Exception.Message)"
    }
}

foreach ($uProf in $userProfilesToScan) {
    $localLowApp = Join-Path $uProf "AppData\LocalLow\ComputerRoom\ComputerRoom"
    if (-not (Test-Path -LiteralPath $localLowApp -PathType Container)) { continue }
    $appDataRootsFound.Add($localLowApp)
    Write-MigLog "Scanning legacy AppData configs at '$localLowApp'"

    # Legacy TK5 edition config -> Profiles\MVS-TK5.json
    $tk5Cfg = Join-Path $localLowApp "tk5\computer_room_config.json"
    Copy-JsonIfMissing $tk5Cfg (Join-Path $profilesDir "MVS-TK5.json") "MVS-TK5"

    # Legacy VM/370-CE edition config -> Profiles\VM370-CE.json
    $vmCfg = Join-Path $localLowApp "vm370\computer_room_config.json"
    Copy-JsonIfMissing $vmCfg (Join-Path $profilesDir "VM370-CE.json") "VM370-CE"

    # Legacy Viewer-Only root config -> Profiles\computer_room_config.json
    $rootCfg = Join-Path $localLowApp "computer_room_config.json"
    Copy-JsonIfMissing $rootCfg (Join-Path $profilesDir "computer_room_config.json") ""

    # Any named profiles inside tk5\profiles, vm370\profiles, or root profiles\
    foreach ($subProfDir in @(
        (Join-Path $localLowApp "tk5\profiles"),
        (Join-Path $localLowApp "vm370\profiles"),
        (Join-Path $localLowApp "profiles")
    )) {
        if (Test-Path -LiteralPath $subProfDir -PathType Container) {
            Get-ChildItem -LiteralPath $subProfDir -Filter "*.json" -File -ErrorAction SilentlyContinue | ForEach-Object {
                if (-not $_.Name.Equals("computer_room_config.json", [System.StringComparison]::OrdinalIgnoreCase)) {
                    Copy-JsonIfMissing $_.FullName (Join-Path $profilesDir $_.Name) ""
                }
            }
        }
    }
}

# Ensure computer_room_config.json reflects the most recently used migrated profile
$activeCfgPath = Join-Path $profilesDir "computer_room_config.json"
if (-not (Test-Path -LiteralPath $activeCfgPath) -and -not [string]::IsNullOrWhiteSpace($newestConfigPath) -and (Test-Path -LiteralPath $newestConfigPath)) {
    try {
        Copy-Item -LiteralPath $newestConfigPath -Destination $activeCfgPath -Force
        Write-MigLog "Set last-run config from '$newestConfigPath' -> '$activeCfgPath'"
    } catch { }
}

# 5) Rewrite all migrated directory paths inside <TargetDir>\Profiles\*.json
if ($migratedSources.Count -gt 0) {
    $newJsonPath = $target.Replace('\', '\\')
    Get-ChildItem -LiteralPath $profilesDir -Filter "*.json" -File -ErrorAction SilentlyContinue | ForEach-Object {
        try {
            $txt = [System.IO.File]::ReadAllText($_.FullName)
            $upd = $txt
            foreach ($oldDir in $migratedSources) {
                $oldJsonPath = $oldDir.Replace('\', '\\')
                $upd = $upd.Replace($oldJsonPath, $newJsonPath).Replace($oldDir, $target)
            }
            if ($upd -ne $txt) {
                [System.IO.File]::WriteAllText($_.FullName, $upd, [System.Text.UTF8Encoding]::new($false))
                Write-MigLog "Updated paths inside '$($_.Name)'"
            }
        } catch {
            Write-MigLog "Warning updating paths in '$($_.FullName)': $($_.Exception.Message)"
        }
    }
}

# 6) Safe cleanup ONLY after all copies succeeded
foreach ($oldDir in $migratedSources) {
    try {
        Write-MigLog "Removing migrated legacy directory '$oldDir'"
        Remove-Item -LiteralPath $oldDir -Recurse -Force -ErrorAction SilentlyContinue
    } catch {
        Write-MigLog "Note: could not fully remove '$oldDir': $($_.Exception.Message)"
    }
}

if ($CleanupAppData) {
    foreach ($appDataDir in $appDataRootsFound) {
        try {
            Write-MigLog "Cleaning legacy AppData config remnants in '$appDataDir'"
            foreach ($sub in @("tk5", "vm370", "profiles", "ExternalData")) {
                $p = Join-Path $appDataDir $sub
                if (Test-Path -LiteralPath $p) {
                    Remove-Item -LiteralPath $p -Recurse -Force -ErrorAction SilentlyContinue
                }
            }
            $rcfg = Join-Path $appDataDir "computer_room_config.json"
            if (Test-Path -LiteralPath $rcfg) {
                Remove-Item -LiteralPath $rcfg -Force -ErrorAction SilentlyContinue
            }
        } catch {
            Write-MigLog "Note: AppData cleanup notice: $($_.Exception.Message)"
        }
    }
}

if ($CleanupLegacyRegistry) {
    $legacyKeys = @(
        "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{7F9D2C41-8E6A-4B53-9C1E-42A1B370C001}_is1",
        "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{7F9D2C41-8E6A-4B53-9C1E-42A1B370C002}_is1",
        "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{7F9D2C41-8E6A-4B53-9C1E-42A1B370C001}_is1",
        "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{7F9D2C41-8E6A-4B53-9C1E-42A1B370C002}_is1",
        "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{7F9D2C41-8E6A-4B53-9C1E-42A1B370C003}_is1"
    )
    foreach ($k in $legacyKeys) {
        if (Test-Path $k) {
            Write-MigLog "Removing legacy Uninstall registry key: $k"
            Remove-Item -Path $k -Recurse -Force -ErrorAction SilentlyContinue
        }
    }

    # Remove stale old Start Menu folders & per-user Desktop shortcuts (including OneDrive Desktop)
    $oldStartMenuDirs = @(
        "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\TK5 Computer Room",
        "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\VM-370CE Computer Room",
        "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\Computer Room"
    )
    foreach ($uProf in $userProfilesToScan) {
        $oldStartMenuDirs += "$uProf\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\TK5 Computer Room"
        $oldStartMenuDirs += "$uProf\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\VM-370CE Computer Room"
        $oldStartMenuDirs += "$uProf\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Computer Room"
    }
    foreach ($sm in $oldStartMenuDirs) {
        if (Test-Path -LiteralPath $sm) {
            Write-MigLog "Removing old Start Menu folder: $sm"
            Remove-Item -LiteralPath $sm -Recurse -Force -ErrorAction SilentlyContinue
        }
    }

    $staleDesktopDirs = New-Object System.Collections.Generic.List[string]
    if (-not [string]::IsNullOrWhiteSpace($env:PUBLIC)) {
        $staleDesktopDirs.Add((Join-Path $env:PUBLIC "Desktop"))
    }
    foreach ($uProf in $userProfilesToScan) {
        $staleDesktopDirs.Add((Join-Path $uProf "Desktop"))
        $staleDesktopDirs.Add((Join-Path $uProf "OneDrive\Desktop"))
    }
    foreach ($dd in $staleDesktopDirs) {
        if (-not (Test-Path -LiteralPath $dd)) { continue }
        foreach ($lnk in @("Computer Room.lnk", "TK5 Computer Room.lnk", "VM-370CE Computer Room.lnk")) {
            $lp = Join-Path $dd $lnk
            if (Test-Path -LiteralPath $lp) {
                Write-MigLog "Removing stale Desktop shortcut: $lp"
                Remove-Item -LiteralPath $lp -Force -ErrorAction SilentlyContinue
            }
        }
    }
}

Write-MigLog "=== Computer Room Migration Completed Successfully ==="
exit 0
