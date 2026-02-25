$ErrorActionPreference = "Stop"

. "$PSScriptRoot\load-env.ps1"
Load-EnvFile (Join-Path $PSScriptRoot "..\.env")

dotnet build ".\MnB_EnnobleTroop.csproj" -c Release
if ($LASTEXITCODE -ne 0) {
  exit $LASTEXITCODE
}

$modRoot = if ($env:MOD_ROOT) { 
  $env:MOD_ROOT 
} elseif ($env:GAME_MODULE_DIR) { 
  $env:GAME_MODULE_DIR 
} else { 
  "D:\SteamLibrary\steamapps\common\Mount & Blade II Bannerlord\Modules\MnB_EnnobleTroop" 
}

$binSource = Join-Path $PSScriptRoot "..\bin\Release\net48"
$binDest = Join-Path $modRoot "bin\Win64_Shipping_Client"
$moduleDataDest = Join-Path $modRoot "ModuleData"

New-Item -ItemType Directory -Force -Path $binDest, $moduleDataDest | Out-Null
Copy-Item (Join-Path $PSScriptRoot "..\_Module\SubModule.xml") -Destination (Join-Path $modRoot "SubModule.xml") -Force
Copy-Item (Join-Path $PSScriptRoot "..\_Module\ModuleData\*") -Destination $moduleDataDest -Recurse -Force

function Test-FileLocked {
  param([string]$Path)

  if (-not (Test-Path $Path)) {
    return $false
  }

  try {
    $stream = [System.IO.File]::Open($Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
    $stream.Close()
    return $false
  }
  catch {
    return $true
  }
}

$skipCopy = $false
$sourceFiles = Get-ChildItem $binSource -File | Where-Object { $_.Extension -in '.dll', '.pdb', '.xml', '.json' }
foreach ($file in $sourceFiles) {
  $dest = Join-Path $binDest $file.Name
  if (Test-FileLocked $dest) {
    Write-Warning "Deploy skipped for locked file: $dest"
    $skipCopy = $true
    continue
  }

  Copy-Item $file.FullName -Destination $dest -Force
}

if ($skipCopy) {
  Write-Warning "Close Bannerlord and re-run the task to copy locked files."
}

Write-Host "Deploy complete to: $modRoot"
