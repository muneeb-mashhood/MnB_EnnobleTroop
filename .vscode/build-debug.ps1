$ErrorActionPreference = "Stop"

. "$PSScriptRoot\load-env.ps1"
Load-EnvFile (Join-Path $PSScriptRoot "..\.env")

dotnet build ".\MnB_EnnobleTroop.csproj" -c Debug
if ($LASTEXITCODE -ne 0) {
  exit $LASTEXITCODE
}
