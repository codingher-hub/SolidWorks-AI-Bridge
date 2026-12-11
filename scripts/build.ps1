param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "SwAiAddin\SwAiAddin.csproj"
$msbuild = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe"

if (-not (Test-Path $msbuild)) {
    throw "MSBuild not found: $msbuild"
}

& (Join-Path $PSScriptRoot "restore.ps1")
if ($LASTEXITCODE -ne 0) {
    throw "Reference assembly restore failed."
}

& $msbuild $project /m /p:Configuration=$Configuration /p:Platform=x64
if ($LASTEXITCODE -ne 0) {
    throw "Build failed with exit code $LASTEXITCODE"
}

Write-Output "Build succeeded: $root\SwAiAddin\bin\$Configuration\SwAiAddin.dll"
