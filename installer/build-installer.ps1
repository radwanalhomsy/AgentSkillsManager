<#
.SYNOPSIS
    Publishes Agent Skills Manager and builds a Windows MSI installer.

.DESCRIPTION
    Produces a self-contained win-x64 publish folder and wraps it in an MSI
    using the WiX Toolset v5 dotnet tool (wix).

.PARAMETER Version
    Product version written into the assembly and the MSI.

.PARAMETER SkipPublish
    Reuse an existing publish folder instead of running dotnet publish.
#>
param(
    [string]$Version = "1.0.0",
    [switch]$SkipPublish
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$publishDir = Join-Path $root "publish\win-x64"
$distDir = Join-Path $root "dist"
$wxs = Join-Path $PSScriptRoot "AgentSkillsManager.wxs"

if (-not (Get-Command wix -ErrorAction SilentlyContinue)) {
    throw "WiX Toolset v5 is required. Install it with: dotnet tool install --global wix"
}

if (-not $SkipPublish) {
    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
    New-Item -ItemType Directory -Path $publishDir -Force | Out-Null

    dotnet publish (Join-Path $root "AgentSkillsManager.vbproj") `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=false `
        -p:PublishReadyToRun=true `
        -p:Version=$Version `
        -p:DebugType=none `
        -o $publishDir
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }
}

if (-not (Test-Path (Join-Path $publishDir "AgentSkillsManager.exe"))) {
    throw "Publish output is missing AgentSkillsManager.exe at $publishDir"
}

if (Test-Path $distDir) { Remove-Item $distDir -Recurse -Force }
New-Item -ItemType Directory -Path $distDir -Force | Out-Null

$msi = Join-Path $distDir "AgentSkillsManager-$Version-x64.msi"
wix build $wxs -arch x64 -d "PublishDir=$publishDir" -d "ProductVersion=$Version" -o $msi
if ($LASTEXITCODE -ne 0) { throw "wix build failed." }

Write-Host ""
Write-Host "Installer created: $msi" -ForegroundColor Green
Get-Item $msi | Select-Object FullName, @{ Name = "SizeMB"; Expression = { [math]::Round($_.Length / 1MB, 1) } }
