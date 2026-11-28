# Stop hook: keeps Claude working while the active feature plan has unchecked steps.
# Lets it stop when: no plan, all steps checked or blocked, the plan is marked paused,
# or the plan hasn't changed across 3 blocked stops in a row (stuck guard).

$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$plan = Get-ChildItem (Join-Path $root 'Docs') -Filter 'feature-*-plan.md' -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime | Select-Object -Last 1
if (-not $plan) { exit 0 }

$text = [IO.File]::ReadAllText($plan.FullName)
if ($text -match '(?m)^<!--\s*run:\s*paused\s*-->') { exit 0 }

$open = [regex]::Matches($text, '(?m)^\s*- \[ \]').Count
if ($open -eq 0) { exit 0 }

# Stuck guard: count consecutive blocks where the plan file didn't change.
$stateFile = Join-Path $PSScriptRoot '.plan-state'
$hash = (Get-FileHash $plan.FullName -Algorithm SHA1).Hash
$strikes = 0
if (Test-Path $stateFile) {
    $prev = (Get-Content $stateFile -Raw).Trim() -split '\|'
    if ($prev[0] -eq $hash) { $strikes = [int]$prev[1] }
}
$strikes++
[IO.File]::WriteAllText($stateFile, "$hash|$strikes")
if ($strikes -gt 3) { exit 0 }

$reason = "$open unchecked step(s) remain in Docs/$($plan.Name). Invoke the next-step skill and continue with the next one. If truly stuck, mark the step [!] with a reason, or set <!-- run: paused --> in the plan."
@{ decision = 'block'; reason = $reason } | ConvertTo-Json -Compress
