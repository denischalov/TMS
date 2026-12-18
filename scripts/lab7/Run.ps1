param(

    [switch]$SkipGui,
    [switch]$SkipLoad,
    [string]$ResultsRoot = (Join-Path $PSScriptRoot '../../artifacts/lab7/latest')
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$env:MSBuildEnableWorkloadResolver = 'false'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$ResultsRoot = [IO.Path]::GetFullPath($ResultsRoot)
New-Item -ItemType Directory -Force -Path $ResultsRoot | Out-Null
$selectedSuites = @('functional', 'unit')
if (-not $SkipGui) { $selectedSuites += 'gui' }
[ordered]@{ startedAtUtc = [DateTimeOffset]::UtcNow.ToString('o'); suites = $selectedSuites; includeLoad = -not $SkipLoad } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $ResultsRoot 'run-manifest.json') -Encoding utf8
$functionalProject = Join-Path $repositoryRoot 'tests/Lab7.Tests/Lab7.Tests.csproj'
$guiProject = Join-Path $repositoryRoot 'tests/Lab7.GuiTests/Lab7.GuiTests.csproj'
$loadProject = Join-Path $repositoryRoot 'tests/Lab7.LoadTests/Lab7.LoadTests.csproj'
$settings = Join-Path $repositoryRoot 'tests/lab7.coverage.runsettings'
$exitCodes = [ordered]@{}

dotnet restore $functionalProject --locked-mode
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
dotnet test $functionalProject -c Release --no-restore --collect:'XPlat Code Coverage' --settings $settings --results-directory (Join-Path $ResultsRoot 'functional') --logger 'trx;LogFileName=functional.trx'
$exitCodes.functional = $LASTEXITCODE
dotnet test $functionalProject -c Release --no-build --no-restore --filter 'TestCategory=Unit' --collect:'XPlat Code Coverage' --settings $settings --results-directory (Join-Path $ResultsRoot 'unit') --logger 'trx;LogFileName=unit.trx'
$exitCodes.unit = $LASTEXITCODE

if (-not $SkipGui) {
    dotnet restore $guiProject --locked-mode
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    dotnet test $guiProject -c Release --no-restore --results-directory (Join-Path $ResultsRoot 'gui') --logger 'trx;LogFileName=gui.trx'
    $exitCodes.gui = $LASTEXITCODE
}
if (-not $SkipLoad) {
    dotnet restore $loadProject --locked-mode
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    dotnet run --project $loadProject -c Release --no-restore -- (Join-Path $ResultsRoot 'load')
    $exitCodes.load = $LASTEXITCODE
}

& (Join-Path $PSScriptRoot 'Summarize.ps1') -ResultsRoot $ResultsRoot
$exitCodes | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $ResultsRoot 'exit-codes.json') -Encoding utf8
if (@($exitCodes.Values | Where-Object { $_ -ne 0 }).Count -gt 0) { exit 1 }
exit 0
