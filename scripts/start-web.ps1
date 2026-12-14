Push-Location $PSScriptRoot
try {
    & "$PSScriptRoot\MeuralManager.Web.exe" @args
    exit $LASTEXITCODE
} finally {
    Pop-Location
}
