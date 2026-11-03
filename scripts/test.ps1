param(
    [ValidateSet('All', 'Unit', 'Integration', 'KnownDefect')]
    [string]$Category = 'All',
    [switch]$Coverage
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'tests/TournamentApp.Tests/TournamentApp.Tests.csproj'
$results = Join-Path $repoRoot "artifacts/$Category"
$testArgs = @('test', $project, '-c', 'Release', '--results-directory', $results, '--logger', 'trx;LogFileName=results.trx')
if ($Category -eq 'All') { $testArgs += @('--filter', 'Category!=KnownDefect') }
else { $testArgs += @('--filter', "Category=$Category") }
if ($Coverage) { $testArgs += @('--collect:XPlat Code Coverage', '--settings', (Join-Path $repoRoot 'tests/coverage.runsettings')) }
& dotnet @testArgs
exit $LASTEXITCODE
