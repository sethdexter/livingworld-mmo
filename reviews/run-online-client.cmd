@echo off
cd /d H:\projects\livingworld-mmo\prototype
"update\Living World\LivingWorld.console.exe" -- --online 127.0.0.1:24650 --blunder --online-shots reviews\online > reviews\online.log 2>&1
echo exit %ERRORLEVEL% >> reviews\online.log
