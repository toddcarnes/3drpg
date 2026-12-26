param(
    [string]$Root = (Split-Path -Parent $PSScriptRoot),
    [string]$Configuration = "Release",
    [switch]$Check
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$utf8NoBom = [System.Text.UTF8Encoding]::new($false)
[Console]::OutputEncoding = $utf8NoBom
$OutputEncoding = $utf8NoBom

$Root = [System.IO.Path]::GetFullPath($Root)
$project = Join-Path $PSScriptRoot "ApiReferenceGenerator/ApiReferenceGenerator.csproj"
$output = Join-Path $Root "docs/api"

$arguments = @(
    "run",
    "--project", $project,
    "-c", $Configuration,
    "--",
    "--root", $Root,
    "--output", $output
)
if ($Check) {
    $arguments += "--check"
}

& dotnet @arguments
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}
