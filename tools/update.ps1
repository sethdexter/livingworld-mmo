# Pulls the newest code and the newest built game from git, and puts the game into ".\Living World". Run by "Update the game.cmd" and "Play the game.cmd".
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
if (Get-Process LivingWorld* -ErrorAction SilentlyContinue) { Write-Host 'The game is running. Close it and run this again. Nothing was changed.' -ForegroundColor Yellow; exit 2 }
git pull --ff-only origin main
if ($LASTEXITCODE) { Write-Host 'The code was not pulled (see above). Going on with the game.' -ForegroundColor Yellow }
# Show everything since the last update, even if the commits reached this copy some other way than this pull.
New-Item -ItemType Directory -Force build | Out-Null
$last = if (Test-Path build\lastcode.txt) { (Get-Content build\lastcode.txt).Trim() } else { 'HEAD~5' }
git log --color=always --format='%C(yellow)%h%Creset %ad %s' --date=format:'%d %b %H:%M' "$last..HEAD"
git diff --color=always --stat "$last" HEAD
git rev-parse HEAD | Set-Content build\lastcode.txt
git fetch origin game-build
if ($LASTEXITCODE) { Write-Host 'Could not fetch the game from git. Nothing was changed.' -ForegroundColor Red; exit 5 }
$newest = (git show FETCH_HEAD:sums.txt | Where-Object { $_ -match 'LivingWorld-windows' }) -split '\s+' | Select-Object -First 1
if ($newest -and (Test-Path build\updated.txt) -and (Test-Path '.\Living World\LivingWorld.exe') -and (Get-Content -Raw build\updated.txt).Contains($newest)) { Write-Host 'The game is already the newest.' -ForegroundColor Green; exit 0 }
New-Item -ItemType Directory -Force build | Out-Null
Remove-Item 'build\LivingWorld-windows.zip.part*'
git archive --format=zip -o build\carry.zip FETCH_HEAD
if ($LASTEXITCODE) { Write-Host 'Could not unpack the game from git. Tell Claude.' -ForegroundColor Red; exit 5 }
Expand-Archive -Force build\carry.zip -DestinationPath build
Remove-Item build\carry.zip
foreach ($name in 'LivingWorld-windows.zip') {
  $parts = Get-ChildItem "build\$name.part*" | Sort-Object Name
  $out = [IO.File]::Create((Join-Path (Get-Location) "build\$name"))
  foreach ($p in $parts) { $in = [IO.File]::OpenRead($p.FullName); $in.CopyTo($out); $in.Close() }
  $out.Close()
  $want = ((Get-Content build\sums.txt | Where-Object { $_ -match [regex]::Escape($name) }) -split '\s+')[0]
  $have = (Get-FileHash "build\$name" -Algorithm SHA256).Hash.ToLower()
  if ($want -ne $have) { Write-Host "$name did not arrive whole. Nothing was changed. Tell Claude." -ForegroundColor Red; exit 3 }
}
if (Test-Path '.\update\Living World') { Remove-Item -Recurse -Force '.\update\Living World' }
Expand-Archive -Force build\LivingWorld-windows.zip -DestinationPath .\update
robocopy '.\update\Living World' '.\Living World' /MIR /NFL /NDL /NP | Out-Null
if ($LASTEXITCODE -ge 8) { Write-Host 'The copy failed. Tell Claude.' -ForegroundColor Red; exit 4 }
$exe = Get-Item '.\Living World\LivingWorld.exe'
"updated $($exe.LastWriteTime.ToString('yyyy-MM-dd HH:mm')) $have" | Set-Content .\build\updated.txt
Write-Host "The game is updated (build of $($exe.LastWriteTime.ToString('d MMM HH:mm'))). You can start it now." -ForegroundColor Green
