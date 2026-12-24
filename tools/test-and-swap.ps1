# Runs the new build's self-test and, only if it passes and the game is not open, puts the new build in place.
# usage: powershell -ExecutionPolicy Bypass -File tools\test-and-swap.ps1 <name>
param([string]$name = "build")
$here = Split-Path -Parent $PSScriptRoot
Set-Location $here
$log = ".\reviews\selftest-$name-pc.log"
$out = ".\reviews\swap-$name.txt"
"started $(Get-Date -Format o)" | Set-Content $out
$running = @(Get-Process LivingWorld* -ErrorAction SilentlyContinue | Where-Object { $_.Path -notlike "*\update\*" })
& '.\update\Living World\LivingWorld.console.exe' -- --selftest *> $log
$code = $LASTEXITCODE
$passed = (Select-String -Path $log -Pattern "selftest passed" -Quiet)
"exit $code, passed $passed, game open $($running.Count)" | Add-Content $out
if ($code -eq 0 -and $passed -and $running.Count -eq 0) {
    robocopy ".\update\Living World" ".\Living World" /MIR /NFL /NDL /NP | Out-Null
    "swapped, robocopy $LASTEXITCODE" | Add-Content $out
} else { "not swapped" | Add-Content $out }
"finished $(Get-Date -Format o)" | Add-Content $out
