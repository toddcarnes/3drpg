param(
    [string]$ResultsDirectory = "TestResults",
    [string]$PackageName = "Engine.Core",
    [double]$MinLineCoveragePercent = 75.0
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path -Path $ResultsDirectory)) {
    Write-Error "Coverage results directory '$ResultsDirectory' not found."
    exit 1
}

$files = Get-ChildItem -Path $ResultsDirectory -Filter "coverage.cobertura.xml" -Recurse
if (-not $files -or $files.Count -eq 0) {
    Write-Error "No coverage.cobertura.xml files found under '$ResultsDirectory'."
    exit 1
}

$bestByPackage = @{}
foreach ($file in $files) {
    [xml]$xml = Get-Content -Path $file.FullName
    foreach ($pkg in $xml.coverage.packages.package) {
        $name = [string]$pkg.name
        $linePct = [math]::Round([double]$pkg.'line-rate' * 100.0, 2)
        $branchPct = [math]::Round([double]$pkg.'branch-rate' * 100.0, 2)

        if (-not $bestByPackage.ContainsKey($name) -or $linePct -gt $bestByPackage[$name].LinePercent) {
            $bestByPackage[$name] = [pscustomobject]@{
                Package       = $name
                LinePercent   = $linePct
                BranchPercent = $branchPct
            }
        }
    }
}

$rows = $bestByPackage.Values | Sort-Object -Property Package
Write-Host "Code Coverage Summary (best per package):"
foreach ($row in $rows) {
    Write-Host ("  {0,-20} Line: {1,6:N2}%   Branch: {2,6:N2}%" -f $row.Package, $row.LinePercent, $row.BranchPercent)
}

if ($env:GITHUB_STEP_SUMMARY) {
    $summary = @(
        "### Code Coverage Summary"
        ""
        "| Package | Line Coverage | Branch Coverage |"
        "| --- | ---: | ---: |"
    )
    foreach ($row in $rows) {
        $summary += "| $($row.Package) | $($row.LinePercent.ToString('N2'))% | $($row.BranchPercent.ToString('N2'))% |"
    }
    $summary += ""
    $summary += "Minimum required line coverage for ``$PackageName``: **$($MinLineCoveragePercent.ToString('N1'))%**"
    $summary -join "`n" | Out-File -FilePath $env:GITHUB_STEP_SUMMARY -Append -Encoding utf8
}

if (-not $bestByPackage.ContainsKey($PackageName)) {
    Write-Error "Package '$PackageName' not found in coverage reports."
    exit 1
}

$actual = $bestByPackage[$PackageName].LinePercent
if ($actual -lt $MinLineCoveragePercent) {
    Write-Error ("Coverage check FAILED: {0} line coverage is {1:N2}%, below threshold {2:N1}%." -f $PackageName, $actual, $MinLineCoveragePercent)
    exit 1
}

Write-Host ("Coverage check PASSED: {0} line coverage is {1:N2}% (>= {2:N1}%)." -f $PackageName, $actual, $MinLineCoveragePercent)
exit 0
