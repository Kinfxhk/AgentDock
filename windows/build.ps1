<#
.SYNOPSIS
    Builds and publishes the native Windows 11 AgentDock WPF single-file Release executable.
.PARAMETER Configuration
    Build configuration (default: Release).
.PARAMETER Runtime
    Target Windows runtime identifier (default: win-x64).
.PARAMETER OutputDir
    Output directory for the published executable (default: windows\publish\win-x64).
#>
param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$OutputDir = ""
)

$ErrorActionPreference = "Stop"

$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectPath = Join-Path $scriptRoot "AgentDock.Windows\AgentDock.Windows.csproj"

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $scriptRoot "publish\$Runtime"
}

Write-Host "Building AgentDock for Windows 11 ($Configuration / $Runtime)..." -ForegroundColor Cyan

dotnet build $projectPath -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) {
    throw "dotnet build failed with exit code $LASTEXITCODE"
}

Write-Host "Publishing single-file Release executable to $OutputDir..." -ForegroundColor Cyan

dotnet publish $projectPath `
    -c $Configuration `
    -r $Runtime `
    --self-contained false `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $OutputDir `
    --nologo

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

$exePath = Join-Path $OutputDir "AgentDock.exe"
if (-not (Test-Path $exePath)) {
    throw "Expected output executable not found: $exePath"
}

Write-Host "Build succeeded: $exePath" -ForegroundColor Green
