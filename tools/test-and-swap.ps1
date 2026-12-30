# Checks that online play works in the new build and, only if it passes and the game is not open, puts the new build in place.
# usage: powershell -ExecutionPolicy Bypass -File tools\test-and-swap.ps1 <name>
param([string]$name = "build")
$here = Split-Path -Parent $PSScriptRoot
Set-Location $here
$log = ".\reviews\net-check-$name-pc.log"
$out = ".\reviews\swap-$name.txt"
"started $(Get-Date -Format o)" | Set-Content $out
$running = @(Get-Process LivingWorld* -ErrorAction SilentlyContinue | Where-Object { $_.Path -notlike "*\update\*" })
& '.\update\Living World\LivingWorld.console.exe' --headless -- --net-check *> $log
$code = $LASTEXITCODE
$passed = $code -eq 0
"exit $code, passed $passed, game open $($running.Count)" | Add-Content $out
if ($passed -and $running.Count -eq 0) {
    robocopy ".\update\Living World" ".\Living World" /MIR /NFL /NDL /NP | Out-Null
    "swapped, robocopy $LASTEXITCODE" | Add-Content $out
} else { "not swapped" | Add-Content $out }
"finished $(Get-Date -Format o)" | Add-Content $out
