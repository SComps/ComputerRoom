<#
.SYNOPSIS
    Cross-compiles ComputerRoom.Agent into self-contained single-file binaries for Windows and Linux.
#>
param(
    [string[]]$Runtimes = @("win-x64", "linux-x64", "linux-arm64")
)

$ErrorActionPreference = "Stop"
$projDir = $PSScriptRoot
$outBase = Join-Path $projDir "dist"

foreach ($rid in $Runtimes) {
    $outDir = Join-Path $outBase $rid
    Write-Host "=== Publishing ComputerRoom.Agent ($rid) ===" -ForegroundColor Cyan
    dotnet publish (Join-Path $projDir "ComputerRoom.Agent.csproj") `
        -c Release `
        -r $rid `
        --self-contained true `
        -p:PublishSingleFile=true `
        -o $outDir
    Copy-Item (Join-Path $projDir "agent.config.example.json") (Join-Path $outDir "agent.config.example.json") -Force
}

Write-Host "Sidecar binaries written to: $outBase" -ForegroundColor Green
