$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$packageRoot = Join-Path $root ".build\refasm-1.0.3"
$contentRoot = Join-Path $packageRoot "content"
$mscorlib = Join-Path $contentRoot "build\.NETFramework\v4.8\mscorlib.dll"

if (Test-Path $mscorlib) {
    Write-Output "Reference assemblies already available."
    exit 0
}

New-Item -ItemType Directory -Force -Path $packageRoot | Out-Null
$nupkg = Join-Path $packageRoot "net48.nupkg"
$zip = Join-Path $packageRoot "net48.zip"
$url = "https://api.nuget.org/v3-flatcontainer/microsoft.netframework.referenceassemblies.net48/1.0.3/microsoft.netframework.referenceassemblies.net48.1.0.3.nupkg"

Invoke-WebRequest -Uri $url -OutFile $nupkg
Copy-Item -LiteralPath $nupkg -Destination $zip -Force
Expand-Archive -LiteralPath $zip -DestinationPath $contentRoot -Force

if (-not (Test-Path $mscorlib)) {
    throw "Reference assemblies were not restored correctly."
}

Write-Output "Reference assemblies restored."
