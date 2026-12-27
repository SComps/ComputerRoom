<#
.SYNOPSIS
    One-command release publisher for IBM Mainframe Computer Room.
    Builds and verifies Windows x64 and/or Linux x64 release artifacts + SHA256SUMS:
      Windows (4 files):
        1. ComputerRoom-Windows-Portable-ViewerOnly-<Version>.zip   (No mvs-tk5 — safe for updates & VM/370)
        2. ComputerRoom-Setup-ViewerOnly-<Version>.exe              (No mvs-tk5 installer)
        3. ComputerRoom-Windows-Portable-<Version>.zip              (Full bundle with mvs-tk5)
        4. ComputerRoom-Setup-<Version>.exe                         (Full bundle installer with mvs-tk5)
      Linux x64 (2 files, each portable + includes install.sh/run-computer-room.sh):
        5. ComputerRoom-Linux-x64-ViewerOnly-<Version>.tar.gz       (No mvs-tk5 — safe for updates & VM/370)
        6. ComputerRoom-Linux-x64-<Version>.tar.gz                  (Full bundle with mvs-tk5)

.PARAMETER Platform
    Which platform(s) to build: Windows, Linux, or All (default: All).

.PARAMETER Variant
    Which package variant(s) to build: ViewerOnly, FullWithTk5, or Both (default: Both).

.PARAMETER Version
    Optional version string. When omitted, derived automatically from ProjectSettings bundleVersion + git commit count.

.PARAMETER SkipUnityBuild
    Package existing Unity builds (Builds\Windows and/or Builds\Linux) without invoking Unity batchmode.

.PARAMETER UnityExe
    Optional path to Unity.exe (defaults to Unity 6000.6.10f1).

.EXAMPLE
    .\Packaging\Publish-All-Releases.ps1
    .\Packaging\Publish-All-Releases.ps1 -Platform Windows
    .\Packaging\Publish-All-Releases.ps1 -Platform Linux
    .\Packaging\Publish-All-Releases.ps1 -Platform All -Variant ViewerOnly
    .\Packaging\Publish-All-Releases.ps1 -SkipUnityBuild
#>
[CmdletBinding()]
param(
    [ValidateSet("Windows", "Linux", "Agent", "All")]
    [string]$Platform = "All",
    [ValidateSet("ViewerOnly", "FullWithTk5", "FullWithVm370", "Both", "All")]
    [string]$Variant = "All",
    [string]$Version = "",
    [switch]$SkipUnityBuild,
    [string]$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe"
)

$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $PSScriptRoot
$ReleaseDir  = Join-Path $ProjectRoot "Releases"
$WinScript   = Join-Path $PSScriptRoot "Build-And-Package-Windows.ps1"
$LinuxScript = Join-Path $PSScriptRoot "Build-And-Package-Linux.ps1"
$LockFile    = Join-Path $ProjectRoot "Temp\UnityLockfile"

# Derive exact version once so all filenames and SHA256SUMS match 100%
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

if (-not $SkipUnityBuild -and $Platform -ne "Agent" -and (Test-Path $LockFile)) {
    Write-Warning "Unity Editor appears to have this project open (Temp\UnityLockfile exists)."
    Write-Host "Unity cannot run a batchmode build while the Editor is open." -ForegroundColor Yellow
    Write-Host "Either close Unity Editor and re-run, OR build in Unity and run:" -ForegroundColor Cyan
    Write-Host "    .\Packaging\Publish-All-Releases.ps1 -Platform $Platform -Variant $Variant -SkipUnityBuild -Version $Version" -ForegroundColor White
    exit 1
}

$doWin        = ($Platform -eq "Windows" -or $Platform -eq "All")
$doLinux      = ($Platform -eq "Linux"   -or $Platform -eq "All")
$doAgent      = ($Platform -eq "Agent"   -or $Platform -eq "All")
$doViewerOnly = ($Variant -eq "ViewerOnly"    -or $Variant -eq "Both" -or $Variant -eq "All")
$doFullTk5    = ($Variant -eq "FullWithTk5"   -or $Variant -eq "Both" -or $Variant -eq "All")
$doFullVm370  = ($Variant -eq "FullWithVm370" -or $Variant -eq "All")

Write-Host "================================================================" -ForegroundColor Cyan
Write-Host " IBM Mainframe Computer Room — Publish Release Artifacts"        -ForegroundColor Cyan
Write-Host " Version: $Version  |  Platform: $Platform  |  Variant: $Variant" -ForegroundColor Cyan
Write-Host "================================================================" -ForegroundColor Cyan

$commonArgs = @{
    Version  = $Version
    Variant  = $Variant
    UnityExe = $UnityExe
}
if ($SkipUnityBuild) { $commonArgs.SkipUnityBuild = $true }

if ($doWin) {
    if (-not (Test-Path $WinScript)) { throw "Missing $WinScript" }
    & $WinScript @commonArgs
    if ($LASTEXITCODE -ne 0) { throw "Windows packaging failed (exit $LASTEXITCODE)" }
}

if ($doLinux) {
    if (-not (Test-Path $LinuxScript)) { throw "Missing $LinuxScript" }
    & $LinuxScript @commonArgs
    if ($LASTEXITCODE -ne 0) { throw "Linux packaging failed (exit $LASTEXITCODE)" }
}

if ($doAgent) {
    $sidecarProj = Join-Path $ProjectRoot "Sidecar\ComputerRoom.Agent\ComputerRoom.Agent.csproj"
    if (Test-Path $sidecarProj) {
        Write-Host ""
        Write-Host "============================================================" -ForegroundColor Cyan
        Write-Host " ComputerRoom.Agent — Multi-Arch Package (win-x64 / linux-x64 / linux-arm64)" -ForegroundColor Cyan
        Write-Host " Version: $Version" -ForegroundColor Cyan
        Write-Host "============================================================" -ForegroundColor Cyan

        if (-not (Test-Path $ReleaseDir)) { New-Item -ItemType Directory -Path $ReleaseDir -Force | Out-Null }
        $agentStage = Join-Path $ProjectRoot "Builds\AgentBundle"
        if (Test-Path $agentStage) { Remove-Item $agentStage -Recurse -Force }
        New-Item -ItemType Directory -Path $agentStage -Force | Out-Null

        Copy-Item (Join-Path $ProjectRoot "Sidecar\ComputerRoom.Agent\README.md") (Join-Path $agentStage "README.md") -Force
        Copy-Item (Join-Path $ProjectRoot "Sidecar\ComputerRoom.Agent\agent.config.example.json") (Join-Path $agentStage "agent.config.example.json") -Force

        $rids = @("win-x64", "linux-x64", "linux-arm64")
        foreach ($rid in $rids) {
            $ridDir = Join-Path $agentStage $rid
            New-Item -ItemType Directory -Path $ridDir -Force | Out-Null
            Write-Host "  Publishing ComputerRoom.Agent ($rid)..." -ForegroundColor DarkGray
            $singleFileFlag = if ($rid -like "win-*") { "false" } else { "true" }
            & dotnet publish $sidecarProj -c Release -r $rid --self-contained true -p:PublishSingleFile=$singleFileFlag -p:DebugType=none -p:DebugSymbols=false -o $ridDir --nologo -v quiet
            if ($LASTEXITCODE -ne 0) { throw "dotnet publish ComputerRoom.Agent ($rid) failed (exit $LASTEXITCODE)" }

            if ($rid -like "win-*") {
                Copy-Item (Join-Path $ProjectRoot "Sidecar\ComputerRoom.Agent\deploy\install-windows-service.ps1") (Join-Path $ridDir "install-windows-service.ps1") -Force
            } else {
                Copy-Item (Join-Path $ProjectRoot "Sidecar\ComputerRoom.Agent\deploy\computerroom-agent.service") (Join-Path $ridDir "computerroom-agent.service") -Force
            }
        }

        $agentZip = Join-Path $ReleaseDir "ComputerRoom-Agent-$Version.zip"
        if (Test-Path $agentZip) { Remove-Item $agentZip -Force }
        Write-Host "  Creating multi-arch archive -> $agentZip ..." -ForegroundColor Cyan
        Compress-Archive -Path (Join-Path $agentStage "*") -DestinationPath $agentZip -CompressionLevel Optimal
        Remove-Item $agentStage -Recurse -Force
        Write-Host "  Multi-arch Agent archive ready." -ForegroundColor Green
    }
}

$expectedFiles = New-Object System.Collections.Generic.List[string]
if ($doWin) {
    if ($doViewerOnly) {
        $expectedFiles.Add("ComputerRoom-Windows-Portable-ViewerOnly-$Version.zip")
        $expectedFiles.Add("ComputerRoom-Setup-ViewerOnly-$Version.exe")
    }
    if ($doFullTk5) {
        $expectedFiles.Add("ComputerRoom-Windows-Portable-$Version.zip")
        $expectedFiles.Add("ComputerRoom-Setup-$Version.exe")
    }
    if ($doFullVm370) {
        $expectedFiles.Add("ComputerRoom-Windows-Portable-VM370CE-$Version.zip")
        $expectedFiles.Add("ComputerRoom-Setup-VM370CE-$Version.exe")
    }
}
if ($doLinux) {
    if ($doViewerOnly) {
        $expectedFiles.Add("ComputerRoom-Linux-x64-ViewerOnly-$Version.tar.gz")
    }
    if ($doFullTk5) {
        $expectedFiles.Add("ComputerRoom-Linux-x64-$Version.tar.gz")
    }
    if ($doFullVm370) {
        $expectedFiles.Add("ComputerRoom-Linux-x64-VM370CE-$Version.tar.gz")
    }
}
if ($doAgent) {
    $expectedFiles.Add("ComputerRoom-Agent-$Version.zip")
}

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
    Write-Warning "Some expected release files were not created."
    exit 1
}

Write-Host ""
Write-Host "ALL $($expectedFiles.Count) PUBLISH ARTIFACTS READY!" -ForegroundColor Green
