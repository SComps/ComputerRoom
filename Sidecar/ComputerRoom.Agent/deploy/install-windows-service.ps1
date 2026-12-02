<#
.SYNOPSIS
    Installs ComputerRoom.Agent as a Windows background service (requires Administrator).
#>
param(
    [string]$InstallDir = "C:\ProgramData\ComputerRoomAgent",
    [string]$ServiceName = "ComputerRoomAgent"
)

$exe = Join-Path $InstallDir "ComputerRoom.Agent.exe"
$cfg = Join-Path $InstallDir "agent.config.json"

if (-not (Test-Path $exe)) {
    Write-Error "Missing $exe. Copy the win-x64 publish output into $InstallDir first."
    exit 1
}
if (-not (Test-Path $cfg)) {
    Write-Error "Missing $cfg. Copy agent.config.example.json to $cfg and set ApiToken and Roots."
    exit 1
}

sc.exe create $ServiceName binPath= "`"$exe`" `"$cfg`"" start= auto DisplayName= "Computer Room Remote Hercules Agent"
sc.exe description $ServiceName "Sandboxed HTTP file-transfer and printout-tailing sidecar for IBM Mainframe Computer Room."
sc.exe start $ServiceName
