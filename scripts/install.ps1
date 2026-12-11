param(
    [string]$DllPath = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$machineInstaller = Join-Path $PSScriptRoot "install-machine.ps1"
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
$isAdmin = $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

if ([string]::IsNullOrWhiteSpace($DllPath)) {
    $DllPath = Join-Path $root "SwAiAddin\bin\Release\SwAiAddin.dll"
}

if (-not (Test-Path $DllPath)) {
    & (Join-Path $PSScriptRoot "build.ps1")
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed before installation."
    }
}

$dll = (Resolve-Path -LiteralPath $DllPath).Path

if (-not $isAdmin) {
    $arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$machineInstaller`" -DllPath `"$dll`""
    $process = Start-Process powershell -Verb RunAs -ArgumentList $arguments -Wait -PassThru
    if ($process.ExitCode -ne 0) {
        throw "Administrator installation failed with exit code $($process.ExitCode)."
    }
    Write-Output "Installation completed."
    exit 0
}

& $machineInstaller -DllPath $dll
