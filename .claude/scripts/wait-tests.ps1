# Waits for TestRunHelper to finish a run and prints the summary.
param([ValidateSet('EditMode', 'PlayMode')][string]$Mode = 'EditMode', [int]$TimeoutSeconds = 240)

$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$file = Join-Path $root "TestSummary-$Mode.txt"
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
Start-Sleep 3
while ((Get-Date) -lt $deadline) {
    $text = if (Test-Path $file) { Get-Content $file -Raw } else { 'RUNNING' }
    if ($text -notmatch '^RUNNING') { $text; exit 0 }
    Start-Sleep 5
}
"TIMEOUT: $Mode tests still running after $TimeoutSeconds s"
