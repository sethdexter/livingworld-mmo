@echo off
cd /d "%~dp0.."
"update\Living World\LivingWorld.console.exe" --headless -- --net-check reviews > reviews\net-check.log 2>&1
echo exit %ERRORLEVEL% >> reviews\net-check.log
