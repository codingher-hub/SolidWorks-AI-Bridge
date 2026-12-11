$ErrorActionPreference = "Stop"
$machineUninstaller = Join-Path $PSScriptRoot "uninstall-machine.ps1"
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
$isAdmin = $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

if (-not $isAdmin) {
    $arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$machineUninstaller`""
    $process = Start-Process powershell -Verb RunAs -ArgumentList $arguments -Wait -PassThru
    if ($process.ExitCode -ne 0) {
        throw "Administrator uninstallation failed with exit code $($process.ExitCode)."
    }
    Write-Output "Uninstallation completed."
    exit 0
}

& $machineUninstaller
