$ErrorActionPreference = "Stop"
$guid = "F9833B16-5FEA-4570-957B-2047DE09DF83"
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)

if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "This script must run as administrator."
}

$installDir = Join-Path $env:LOCALAPPDATA "SwAiAddin\bin"
$installedDll = Join-Path $installDir "SwAiAddin.dll"
$regasm = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe"

if (Test-Path $installedDll) {
    & $regasm $installedDll /u
}

$currentUser = [Microsoft.Win32.Registry]::CurrentUser
$localMachine = [Microsoft.Win32.Registry]::LocalMachine
$addinPath = "Software\SolidWorks\Addins\" + "{" + $guid + "}"
$startupPath = "Software\SolidWorks\AddInsStartup\" + "{" + $guid + "}"

$localMachine.DeleteSubKeyTree($addinPath, $false)
$currentUser.DeleteSubKeyTree($addinPath, $false)
$currentUser.DeleteSubKeyTree($startupPath, $false)

Write-Output "Removed registration. Installed files remain at $installDir"
