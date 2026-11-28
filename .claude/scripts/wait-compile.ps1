# Waits until Unity has rebuilt the script assemblies after the newest .cs/.asmdef change.
# Prints "compiled" (then waits a few seconds more for the MCP bridge to come back) or
# "TIMEOUT" — on timeout, check Unity_GetConsoleLogs for compile errors.
param([int]$TimeoutSeconds = 120)

$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$newest = Get-ChildItem (Join-Path $root 'Assets') -Recurse -Include *.cs, *.asmdef |
    Sort-Object LastWriteTime | Select-Object -Last 1
# Unity only rebuilds assemblies whose sources (or referenced public API) changed, so compare
# against whichever of the project's assemblies was written last.
$assemblies = Join-Path $root 'Library\ScriptAssemblies'

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
while ((Get-Date) -lt $deadline) {
    $built = Get-ChildItem $assemblies -Filter 'CreatureGame*.dll' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime | Select-Object -Last 1
    if ($built -and $built.LastWriteTime -gt $newest.LastWriteTime) {
        Start-Sleep 12
        "compiled (newest source: $($newest.Name))"
        exit 0
    }
    Start-Sleep 3
}
"TIMEOUT waiting for compile (newest source: $($newest.Name)); check console for errors"
