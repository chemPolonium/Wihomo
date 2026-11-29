param(
    [string]$Configuration = "Debug",
    [string]$Platform = "x64"
)

# Manual pre-release gate. This script does not package, publish, or create a
# release; it only runs the build, tests, and version consistency checks.

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
Push-Location $projectRoot

try {
    Write-Host "Building $Configuration/$Platform..."
    dotnet build Wihomo.sln -c $Configuration -p:Platform=$Platform
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed."
    }

    Write-Host "Running tests..."
    dotnet test Wihomo.Tests\Wihomo.Tests.csproj -c $Configuration -p:Platform=$Platform --no-build
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet test failed."
    }

    [xml]$project = Get-Content Wihomo.csproj -Raw
    $projectVersion = ($project.Project.PropertyGroup |
        Where-Object { $_.Version } |
        Select-Object -First 1).Version
    $manifestText = Get-Content Package.appxmanifest -Raw
    $versionMatch = [regex]::Match(
        $manifestText,
        'Identity[\s\S]*?Version="([0-9]+\.[0-9]+\.[0-9]+\.[0-9]+)"')
    $manifestVersion = if ($versionMatch.Success) { $versionMatch.Groups[1].Value } else { $null }

    if (-not $projectVersion) {
        throw "Wihomo.csproj does not define Version."
    }

    if ($manifestVersion -ne "$projectVersion.0") {
        throw "Version mismatch: project=$projectVersion manifest=$manifestVersion"
    }

    Write-Host "Pre-release verification passed."
    Write-Host "Project version: $projectVersion"
    Write-Host "Manifest version: $manifestVersion"
}
finally {
    Pop-Location
}
