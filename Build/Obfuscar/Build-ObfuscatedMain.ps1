$ErrorActionPreference = "Stop"

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$projectPath = Join-Path $repoRoot "Source\MiliraExpandedXY\MiliraExpandedXY.csproj"
$obfuscarConfig = Join-Path $repoRoot "Build\Obfuscar\obfuscar-main.xml"
$obfuscatedDll = Join-Path $repoRoot "Build\Obfuscated\1.6\Assemblies\MiliraExpandedXY.dll"
$targetDll = Join-Path $repoRoot "1.6\Assemblies\MiliraExpandedXY.dll"

Write-Host "Building Release main DLL..."
dotnet build $projectPath -c Release --no-restore

if ($LASTEXITCODE -ne 0) {
    throw "dotnet build failed with exit code $LASTEXITCODE."
}

Write-Host "Running Obfuscar..."
obfuscar.console $obfuscarConfig

if ($LASTEXITCODE -ne 0) {
    throw "Obfuscar failed with exit code $LASTEXITCODE."
}

if (!(Test-Path -LiteralPath $obfuscatedDll)) {
    throw "Obfuscated DLL was not created: $obfuscatedDll"
}

Write-Host "Replacing deployed DLL..."
Copy-Item -LiteralPath $obfuscatedDll -Destination $targetDll -Force

Write-Host "Done: $targetDll"
