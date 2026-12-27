<#
.SYNOPSIS
    One-time helper to package the gitignored mainframe base bundles (mvs-tk5, VM370CE.V1.R1.2,
    herc-http-root) and upload them to a pinned GitHub Release (default: base-bundles-v1) so
    GitHub-hosted Actions runners can build Full TK5 and VM/370-CE releases alongside Viewer-Only.

.EXAMPLE
    .\Packaging\Upload-Base-Bundles.ps1
    .\Packaging\Upload-Base-Bundles.ps1 -Tag base-bundles-v1
#>
[CmdletBinding()]
param(
    [string]$Repo = "SComps/ComputerRoom",
    [string]$Tag  = "base-bundles-v1"
)

$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $PSScriptRoot
$StageDir    = Join-Path $ProjectRoot "Builds\BaseBundlesStage"
New-Item -ItemType Directory -Force -Path $StageDir | Out-Null

$bundles = @(
    @{ Dir = (Join-Path $ProjectRoot "mvs-tk5");         Zip = "mvs-tk5-base.zip" },
    @{ Dir = (Join-Path $ProjectRoot "VM370CE.V1.R1.2"); Zip = "vm370ce-base.zip" },
    @{ Dir = (Join-Path $ProjectRoot "herc-http-root");  Zip = "herc-http-root-base.zip" }
)

$createdZips = New-Object System.Collections.Generic.List[string]
foreach ($b in $bundles) {
    if (-not (Test-Path $b.Dir)) {
        Write-Warning "Skipping missing directory: $($b.Dir)"
        continue
    }
    $zipPath = Join-Path $StageDir $b.Zip
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    Write-Host "Packing $($b.Dir) -> $zipPath ..." -ForegroundColor Cyan
    Compress-Archive -Path (Join-Path $b.Dir "*") -DestinationPath $zipPath -CompressionLevel Optimal
    $createdZips.Add($zipPath)
}

if ($createdZips.Count -eq 0) {
    throw "No base bundle folders found to upload."
}

# Write SHA256SUMS for base bundles
$sumPath = Join-Path $StageDir "SHA256SUMS-base-bundles.txt"
$sumLines = foreach ($z in $createdZips) {
    $h = (Get-FileHash -Path $z -Algorithm SHA256).Hash.ToLowerInvariant()
    "$h  $(Split-Path -Leaf $z)"
}
$sumLines | Set-Content -Path $sumPath -Encoding ASCII
$createdZips.Add($sumPath)

# Obtain GitHub token via Git Credential Manager
$credOut = "protocol=https`nhost=github.com`n`n" | git credential fill
$token = ""
foreach ($line in ($credOut -split "`r?`n")) {
    if ($line -match '^password=(.+)$') { $token = $Matches[1].Trim(); break }
}
if ([string]::IsNullOrWhiteSpace($token)) {
    throw "No GitHub token found in Git Credential Manager. Sign in with 'git push' or set up Git Credential Manager first."
}

$headers = @{
    "Authorization" = "Bearer $token"
    "Accept"        = "application/vnd.github+json"
    "User-Agent"    = "ComputerRoom-BaseBundle-Uploader"
}

# Fetch or create the pinned prerelease
$release = $null
try {
    $release = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases/tags/$Tag" -Headers $headers
} catch {
    Write-Host "Creating GitHub prerelease '$Tag' on $Repo..." -ForegroundColor Yellow
    $body = @{
        tag_name   = $Tag
        name       = "CI Base Mainframe Bundles ($Tag)"
        body       = "Pinned static mainframe OS bundles (mvs-tk5, VM370CE.V1.R1.2, herc-http-root) consumed by GitHub Actions release builds."
        draft      = $false
        prerelease = $true
    } | ConvertTo-Json
    $release = Invoke-RestMethod -Method Post -Uri "https://api.github.com/repos/$Repo/releases" -Headers $headers -Body $body -ContentType "application/json"
}

$existingByName = @{}
foreach ($a in $release.assets) { $existingByName[$a.name] = $a.id }

$curlCfg = [System.IO.Path]::GetTempFileName()
try {
    Set-Content -Path $curlCfg -Value "header = `"Authorization: Bearer $token`"" -Encoding ASCII
    foreach ($fullPath in $createdZips) {
        $name = Split-Path -Leaf $fullPath
        if ($existingByName.ContainsKey($name)) {
            Invoke-RestMethod -Method Delete -Uri "https://api.github.com/repos/$Repo/releases/assets/$($existingByName[$name])" -Headers $headers | Out-Null
        }
        $mb = [Math]::Round((Get-Item $fullPath).Length / 1MB, 1)
        Write-Host "Uploading $name ($mb MB) to $Repo ($Tag)..." -ForegroundColor Cyan
        $ct = if ($name.EndsWith(".txt")) { "text/plain" } else { "application/zip" }
        $url = "https://uploads.github.com/repos/$Repo/releases/$($release.id)/assets?name=$([Uri]::EscapeDataString($name))"
        $respFile = [System.IO.Path]::GetTempFileName()
        try {
            $code = & curl.exe -sS -K $curlCfg -X POST -H "Accept: application/vnd.github+json" -H "Content-Type: $ct" --data-binary "@$fullPath" -o $respFile -w "%{http_code}" $url
            if ($LASTEXITCODE -ne 0 -or $code -lt 200 -or $code -ge 300) {
                throw "Upload failed for $name (HTTP $code): $(Get-Content $respFile -Raw -ErrorAction SilentlyContinue)"
            }
            Write-Host "  [OK] $name (HTTP $code)" -ForegroundColor Green
        } finally {
            Remove-Item $respFile -Force -ErrorAction SilentlyContinue
        }
    }
} finally {
    Remove-Item $curlCfg -Force -ErrorAction SilentlyContinue
}

Write-Host "Base bundles uploaded to https://github.com/$Repo/releases/tag/$Tag" -ForegroundColor Green
