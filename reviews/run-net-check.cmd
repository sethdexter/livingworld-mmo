@echo off
cd /d H:\projects\livingworld-mmo\prototype
"update\Living World\LivingWorld.console.exe" --headless -- --net-check reviews > reviews\net-check.log 2>&1
echo exit %ERRORLEVEL% >> reviews\net-check.log
