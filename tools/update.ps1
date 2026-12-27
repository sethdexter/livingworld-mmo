# Puts the build that lies in .\build into ".\Living World". Run by "Update the game.cmd". Touches nothing outside this folder.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
if (Get-Process LivingWorld* -ErrorAction SilentlyContinue) { Write-Host 'The game is running. Close it and run this again. Nothing was changed.' -ForegroundColor Yellow; exit 2 }
foreach ($name in 'LivingWorld-windows.zip', 'prototype-source.zip') {
  $parts = Get-ChildItem "build\$name.part*" | Sort-Object Name
  $out = [IO.File]::Create((Join-Path (Get-Location) "build\$name"))
  foreach ($p in $parts) { $in = [IO.File]::OpenRead($p.FullName); $in.CopyTo($out); $in.Close() }
  $out.Close()
  $want = ((Get-Content build\sums.txt | Where-Object { $_ -match [regex]::Escape($name) }) -split '\s+')[0]
  $have = (Get-FileHash "build\$name" -Algorithm SHA256).Hash.ToLower()
  if ($want -ne $have) { Write-Host "$name did not arrive whole. Nothing was changed. Tell Claude." -ForegroundColor Red; exit 3 }
}
Expand-Archive -Force build\prototype-source.zip -DestinationPath .
if (Test-Path '.\update\Living World') { Remove-Item -Recurse -Force '.\update\Living World' }
Expand-Archive -Force build\LivingWorld-windows.zip -DestinationPath .\update
robocopy '.\update\Living World' '.\Living World' /MIR /NFL /NDL /NP | Out-Null
if ($LASTEXITCODE -ge 8) { Write-Host 'The copy failed. Tell Claude.' -ForegroundColor Red; exit 4 }
$exe = Get-Item '.\Living World\LivingWorld.exe'
"updated $($exe.LastWriteTime.ToString('yyyy-MM-dd HH:mm')) $have" | Set-Content .\build\updated.txt
Write-Host "The game is updated (build of $($exe.LastWriteTime.ToString('d MMM HH:mm'))). You can start it now." -ForegroundColor Green
