param([string]$ResultsRoot = (Join-Path $PSScriptRoot '../../artifacts/lab7/latest'))


$ErrorActionPreference = 'Stop'
$ResultsRoot = [IO.Path]::GetFullPath($ResultsRoot)
$report = [ordered]@{ generatedAtUtc = [DateTimeOffset]::UtcNow.ToString('o'); suites = @(); coverage = @(); load = $null }
$allTests = @()
$manifestPath = Join-Path $ResultsRoot 'run-manifest.json'
$manifest = if (Test-Path -LiteralPath $manifestPath) { Get-Content -Raw -LiteralPath $manifestPath | ConvertFrom-Json } else { $null }
$selectedSuites = if ($manifest) { @($manifest.suites) } else { @('functional', 'unit', 'gui') }

foreach ($suite in $selectedSuites) {
    $file = Get-ChildItem -LiteralPath (Join-Path $ResultsRoot $suite) -Filter '*.trx' -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $file) { continue }
    [xml]$document = Get-Content -Raw -LiteralPath $file.FullName
    $tests = @($document.TestRun.Results.UnitTestResult)
    $definitions = @{}
    foreach ($definition in $document.TestRun.TestDefinitions.UnitTest) {
        $definitions[[string]$definition.id] = $definition
    }
    $report.suites += [ordered]@{
        name = $suite
        total = $tests.Count
        passed = @($tests | Where-Object outcome -eq 'Passed').Count
        failed = @($tests | Where-Object outcome -eq 'Failed').Count
        skipped = @($tests | Where-Object outcome -notin @('Passed','Failed')).Count
        started = [string]$document.TestRun.Times.start
        finished = [string]$document.TestRun.Times.finish
        source = [IO.Path]::GetRelativePath($ResultsRoot, $file.FullName)
    }
    foreach ($test in $tests) {
        $definition = $definitions[[string]$test.testId]
        $className = [string]$definition.TestMethod.className
        $category = if ($suite -eq 'gui') { 'GUI' } elseif ($className -match 'KnownDefectsTests') { 'KnownDefect' } elseif ($className -match '\.Unit\.') { 'Unit' } elseif ($className -match '\.Integration\.') { 'Integration' } else { 'BDD' }
        $allTests += [pscustomobject]@{
            suite = $suite
            category = $category
            name = [string]$test.testName
            class = $className
            outcome = [string]$test.outcome
            duration = [string]$test.duration
            error = [string]$test.Output.ErrorInfo.Message
        }
    }
    $coverage = Get-ChildItem -LiteralPath (Join-Path $ResultsRoot $suite) -Recurse -Filter 'coverage.cobertura.xml' | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
    if (-not $coverage) { continue }
    [xml]$coverageXml = Get-Content -Raw -LiteralPath $coverage.FullName
    $classes = @($coverageXml.SelectNodes('//class'))
    $files = @()
    foreach ($group in ($classes | Group-Object filename)) {
        $lines = @($group.Group | ForEach-Object { $_.lines.line })
        $covered = @($lines | Where-Object { [int]$_.hits -gt 0 }).Count
        $branchesCovered = 0
        $branchesValid = 0
        foreach ($line in $lines) {
            if ([string]$line.'condition-coverage' -match '\((\d+)/(\d+)\)') {
                $branchesCovered += [int]$Matches[1]
                $branchesValid += [int]$Matches[2]
            }
        }
        $files += [ordered]@{ file = $group.Name.Replace('\','/'); linesCovered = $covered; linesValid = $lines.Count; branchesCovered = $branchesCovered; branchesValid = $branchesValid }
    }
    $report.coverage += [ordered]@{
        suite = $suite
        linesCovered = [int]$coverageXml.coverage.'lines-covered'
        linesValid = [int]$coverageXml.coverage.'lines-valid'
        branchesCovered = [int]$coverageXml.coverage.'branches-covered'
        branchesValid = [int]$coverageXml.coverage.'branches-valid'
        files = $files
        source = [IO.Path]::GetRelativePath($ResultsRoot, $coverage.FullName)
    }
}

$loadPath = Join-Path $ResultsRoot 'load/summary.json'
if ((-not $manifest -or $manifest.includeLoad) -and (Test-Path -LiteralPath $loadPath)) { $report.load = Get-Content -Raw -LiteralPath $loadPath | ConvertFrom-Json }
$report.tests = $allTests
$report | ConvertTo-Json -Depth 15 | Set-Content -LiteralPath (Join-Path $ResultsRoot 'summary.json') -Encoding utf8
$allTests | Export-Csv -LiteralPath (Join-Path $ResultsRoot 'test-results.csv') -NoTypeInformation -Encoding utf8
$report.suites | ForEach-Object { [pscustomobject]$_ } | Format-Table name,total,passed,failed,skipped
