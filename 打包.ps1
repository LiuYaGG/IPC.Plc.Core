$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

function Invoke-DotNetStep {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet returned $LASTEXITCODE"
    }
}

Push-Location -LiteralPath $PSScriptRoot
try {
    $packages = Join-Path $PSScriptRoot 'artifacts/packages'
    Invoke-DotNetStep build IPC.Plc.Core.slnx -c Release '-m:1'
    Invoke-DotNetStep pack IPC.Plc.Core.slnx --no-build -c Release '-m:1' -o $packages
}
finally {
    Pop-Location
}
