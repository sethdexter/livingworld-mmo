@echo off
cd /d H:\projects\livingworld-mmo\prototype
powershell -NoProfile -Command "$h = Start-Process -FilePath 'update\Living World\LivingWorld.console.exe' -ArgumentList '--headless','--','--host','--forget','--years','1','--port','24650' -PassThru -NoNewWindow -RedirectStandardOutput 'reviews\online-host.log' -RedirectStandardError 'reviews\online-host.err'; Start-Sleep 15; cmd /c reviews\run-online-client.cmd; Stop-Process -Id $h.Id -Force; Write-Output ('host stopped ' + $h.Id)"
