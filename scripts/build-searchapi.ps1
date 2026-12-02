<#
.SYNOPSIS
    Builds a deployable release of the SearchApi (src\StaticWebSearch.SearchApi) into artifacts\searchapi.

.DESCRIPTION
    1. Publishes the API in Release to artifacts\searchapi\publish (framework-dependent, so the same build runs on
       Windows and Linux).
    2. Checks the output has no development settings.
    3. Renames appsettings.json to appsettings.json.template, so the server's own settings are never replaced.
    4. Writes build-info.txt with the commit it was built from.
    5. Optionally zips the publish folder for copying to the server.

    The server keeps the Solr address and credentials in its own appsettings.json. This repository is public: never
    put real settings in it. On the Linux operations server the zip is installed with DevDeploy-Scripts'
    Ops-Server/install-release.sh (app "search"), which links each release to /etc/sobek-ops/search/appsettings.json.

.EXAMPLE
    .\scripts\build-searchapi.ps1 -Zip
#>
[CmdletBinding()]
param(
    # Also create a zip of the publish folder in artifacts\searchapi.
    [switch]$Zip
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\StaticWebSearch.SearchApi\StaticWebSearch.SearchApi.csproj'
$artifacts = Join-Path $root 'artifacts\searchapi'
$publish = Join-Path $artifacts 'publish'

# Runs native commands and fails the build on a non-zero exit code.
function Invoke-Step {
    param([string]$Name, [scriptblock]$Command)

    Write-Host ''
    Write-Host "==> $Name" -ForegroundColor Cyan
    # dotnet writes progress and warnings to stderr; that alone is not a failure.
    $previousPreference = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & $Command
    }
    finally {
        $ErrorActionPreference = $previousPreference
    }
    if ($LASTEXITCODE -ne 0) {
        throw "$Name failed with exit code $LASTEXITCODE."
    }
}

# Short commit hash, marked "-modified" when there are uncommitted changes to the source.
function Get-SourceVersion {
    $previousPreference = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $commit = git -C $root rev-parse --short HEAD 2>$null
        if ($LASTEXITCODE -ne 0 -or -not $commit) { return 'unknown' }
        $changes = git -C $root status --porcelain -- 'src' 2>$null
        if ($changes) { return "$commit-modified" }
        return $commit
    }
    catch {
        return 'unknown'
    }
    finally {
        $ErrorActionPreference = $previousPreference
    }
}

if (-not (Get-Command 'dotnet' -ErrorAction SilentlyContinue)) {
    throw "'dotnet' was not found on PATH. Install the .NET 10 SDK."
}

$stopwatch = [Diagnostics.Stopwatch]::StartNew()
$version = Get-SourceVersion

if (Test-Path $artifacts) {
    Remove-Item $artifacts -Recurse -Force
}
New-Item -ItemType Directory $artifacts | Out-Null

Invoke-Step 'Publishing the SearchApi' { dotnet publish $project --configuration Release --output $publish --nologo }

# The project file keeps it out (CopyToPublishDirectory); fail if that ever stops working.
if (Test-Path (Join-Path $publish 'appsettings.Development.json')) {
    throw 'The publish output has appsettings.Development.json.'
}

# The server keeps its own appsettings.json (Solr address and credentials), so a new build must never replace it.
# The repository's copy ships as a template for setting up a new server.
Move-Item (Join-Path $publish 'appsettings.json') (Join-Path $publish 'appsettings.json.template')

Set-Content -Path (Join-Path $publish 'build-info.txt') -Encoding UTF8 -Value @(
    "Commit:  $version",
    "Built:   $(Get-Date -Format 'yyyy-MM-dd HH:mm')",
    "Machine: $env:COMPUTERNAME"
)

if ($Zip) {
    $zipPath = Join-Path $artifacts "StaticWebSearch.SearchApi-$(Get-Date -Format 'yyyyMMdd-HHmm')-$version.zip"
    Write-Host ''
    Write-Host '==> Creating the zip' -ForegroundColor Cyan
    Compress-Archive -Path (Join-Path $publish '*') -DestinationPath $zipPath
}

Write-Host ''
Write-Host "Build succeeded in $([int]$stopwatch.Elapsed.TotalSeconds)s (commit $version)." -ForegroundColor Green
Write-Host "  Files:  $publish"
if ($Zip) {
    Write-Host "  Zip:    $zipPath"
}
Write-Host ''
Write-Host 'To deploy on the operations server ( DevDeploy-Scripts\Ops-Server ):'
Write-Host '  sudo ./install-release.sh search ~/{the zip}'
Write-Host '  ( The first time it makes /etc/sobek-ops/search/appsettings.json from the template and stops for it to be filled in. )'
