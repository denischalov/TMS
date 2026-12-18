param([string]$ResultsRoot = (Join-Path $PSScriptRoot '../../artifacts/lab7/profile'))

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$env:MSBuildEnableWorkloadResolver = 'false'
$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$ResultsRoot = [IO.Path]::GetFullPath($ResultsRoot)
$tools = Join-Path $repositoryRoot 'artifacts/lab7/tools'
$trace = Join-Path $tools 'dotnet-trace.exe'
New-Item -ItemType Directory -Force -Path $ResultsRoot | Out-Null
if (-not (Test-Path -LiteralPath $trace)) {
    dotnet tool install dotnet-trace --version 10.0.750501 --tool-path $tools --allow-roll-forward
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
dotnet build (Join-Path $repositoryRoot 'tests/Lab7.LoadTests/Lab7.LoadTests.csproj') -c Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$assembly = Join-Path $repositoryRoot 'tests/Lab7.LoadTests/bin/Release/net10.0-windows/Lab7.LoadTests.dll'
& $trace collect --profile dotnet-sampled-thread-time,gc-verbose --output (Join-Path $ResultsRoot 'load.nettrace') -- dotnet $assembly (Join-Path $ResultsRoot 'load')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $trace report (Join-Path $ResultsRoot 'load.nettrace') topN --number 12 --inclusive | Set-Content -LiteralPath (Join-Path $ResultsRoot 'top-methods.txt') -Encoding utf8
exit $LASTEXITCODE
