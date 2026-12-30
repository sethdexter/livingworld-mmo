@echo off
rem Fetches the newest game if there is one, then starts it. With no internet it starts the game you have.
(
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\update.ps1"
if errorlevel 4 if not errorlevel 5 (pause & exit /b 4)
if errorlevel 2 if not errorlevel 3 (pause & exit /b 2)
start "" "%~dp0Living World\LivingWorld.exe" %*
exit /b 0
)
