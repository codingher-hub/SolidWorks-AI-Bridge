param(
    [Parameter(Mandatory = $true)]
    [string]$DllPath
)

$ErrorActionPreference = "Stop"
$guid = "F9833B16-5FEA-4570-957B-2047DE09DF83"
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)

if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "This script must run as administrator."
}

$sourceDll = (Resolve-Path -LiteralPath $DllPath).Path
$installDir = Join-Path $env:LOCALAPPDATA "SwAiAddin\bin"
$redist = "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\api\redist"
$regasm = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe"

New-Item -ItemType Directory -Force -Path $installDir | Out-Null
Copy-Item -LiteralPath $sourceDll -Destination $installDir -Force

$pdb = [IO.Path]::ChangeExtension($sourceDll, ".pdb")
if (Test-Path $pdb) {
    Copy-Item -LiteralPath $pdb -Destination $installDir -Force
}

foreach ($name in @(
    "SolidWorks.Interop.sldworks.dll",
    "SolidWorks.Interop.swconst.dll",
    "SolidWorks.Interop.swpublished.dll",
    "SolidWorks.Interop.cosworks.dll"
)) {
    Copy-Item -LiteralPath (Join-Path $redist $name) -Destination $installDir -Force
}

$installedDll = Join-Path $installDir "SwAiAddin.dll"
$tlb = Join-Path $installDir "SwAiAddin.tlb"

& $regasm $installedDll /codebase /tlb:$tlb
if ($LASTEXITCODE -ne 0) {
    throw "RegAsm failed with exit code $LASTEXITCODE."
}

$currentUser = [Microsoft.Win32.Registry]::CurrentUser
$localMachine = [Microsoft.Win32.Registry]::LocalMachine
$addinPath = "Software\SolidWorks\Addins\" + "{" + $guid + "}"
$startupPath = "Software\SolidWorks\AddInsStartup\" + "{" + $guid + "}"

$addin = $localMachine.CreateSubKey($addinPath)
$addin.SetValue("", 1, [Microsoft.Win32.RegistryValueKind]::DWord)
$addin.SetValue("Title", "SW AI MCP Bridge")
$addin.SetValue("Description", "AI Agent Bridge for SolidWorks")

$userAddin = $currentUser.CreateSubKey($addinPath)
$userAddin.SetValue("", 1, [Microsoft.Win32.RegistryValueKind]::DWord)
$userAddin.SetValue("Title", "SW AI MCP Bridge")
$userAddin.SetValue("Description", "AI Agent Bridge for SolidWorks")

$startup = $currentUser.CreateSubKey($startupPath)
$startup.SetValue("", 1, [Microsoft.Win32.RegistryValueKind]::DWord)

Write-Output "Installed: $installedDll"
Write-Output "Type library: $tlb"
Write-Output "Restart SolidWorks and enable SW AI MCP Bridge in Tools > Add-Ins."
