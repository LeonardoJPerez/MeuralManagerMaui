param(
    [ValidateSet('x64', 'arm64')]
    [string] $Architecture = 'x64'
)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $Output = Join-Path (Get-Location) "publish/windows-$Architecture"
    dotnet publish src/MeuralManager.Maui -c Release -f net10.0-windows10.0.19041.0 -m:1 --self-contained true `
        "-p:RuntimeIdentifierOverride=win-$Architecture" -p:WindowsPackageType=None `
        -p:WindowsAppSDKSelfContained=true -o $Output
    if ($LASTEXITCODE) { throw "Publish failed with exit code $LASTEXITCODE" }
    Copy-Item LICENSE $Output
    Copy-Item docs/app/README.md (Join-Path $Output 'README.md')
    Compress-Archive -Path "$Output/*" -DestinationPath "$Output.zip" -Force
} finally {
    Pop-Location
}
