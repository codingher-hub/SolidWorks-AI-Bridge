$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$python = Join-Path $root ".venv\Scripts\python.exe"

& (Join-Path $PSScriptRoot "build.ps1")
& $python -m unittest discover -s (Join-Path $root "sw_mcp_server\tests") -v
if ($LASTEXITCODE -ne 0) {
    throw "Python tests failed."
}

& $python (Join-Path $PSScriptRoot "smoke_mcp.py")
if ($LASTEXITCODE -ne 0) {
    throw "MCP smoke test failed."
}
