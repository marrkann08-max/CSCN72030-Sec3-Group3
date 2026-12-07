param([double]$MinimumCoreLineCoverage = 70, [string]$OutputPath = 'artifacts/coverage-summary.json')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$lines = @{}
$reports = @()
foreach ($project in Get-ChildItem -LiteralPath (Join-Path $root 'tests') -Directory) {
    $results = Join-Path $project.FullName 'TestResults'
    if (!(Test-Path -LiteralPath $results)) { throw "No test results for $($project.Name)." }
    $report = Get-ChildItem -LiteralPath $results -Filter coverage.cobertura.xml -Recurse |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (!$report) { throw "No coverage report for $($project.Name). Run the full suite with --collect:'XPlat Code Coverage'." }
    $reports += $report.FullName
    [xml]$document = Get-Content -Raw -LiteralPath $report.FullName
    foreach ($package in $document.coverage.packages.package) {
        if ($package.name -notin @('Watershield.Core', 'Watershield.Devices')) { continue }
        foreach ($class in $package.classes.class) {
            foreach ($line in $class.lines.line) {
                $key = "$($package.name)|$($class.filename)|$($line.number)"
                $lines[$key] = ($lines[$key] -eq $true) -or ([int]$line.hits -gt 0)
            }
        }
    }
}
$covered = @($lines.Values | Where-Object { $_ }).Count
if ($lines.Count -eq 0) { throw 'No Core or Devices line coverage was collected.' }
$percent = [math]::Round(100 * $covered / $lines.Count, 2)
$result = [ordered]@{ DateUtc = [DateTimeOffset]::UtcNow.ToString('O'); Assemblies = @('Watershield.Core','Watershield.Devices'); CoveredLines = $covered; ExecutableLines = $lines.Count; LineCoveragePercent = $percent; MinimumPercent = $MinimumCoreLineCoverage; Reports = $reports }
$destination = Join-Path $root $OutputPath
New-Item -ItemType Directory -Force -Path (Split-Path $destination -Parent) | Out-Null
$result | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $destination
Write-Output "Core and Devices line coverage: $percent% ($covered / $($lines.Count)); required $MinimumCoreLineCoverage%."
if ($percent -lt $MinimumCoreLineCoverage) { throw 'Core line coverage is below the SRS requirement.' }
