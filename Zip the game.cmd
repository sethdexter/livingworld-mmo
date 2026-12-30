@echo off
rem Makes "Living World.zip", a copy of the game folder to send to a friend. Replaces the zip from last time.
cd /d "%~dp0"
if not exist "Living World\LivingWorld.exe" (echo There is no game here yet. Run "Update the game.cmd" first. & pause & exit /b 1)
echo Zipping the game, this takes a moment...
"%SystemRoot%\System32\tar.exe" -a -cf "Living World.zip" "Living World"
if errorlevel 1 (echo The zip failed, do not send it. & del "Living World.zip" & pause & exit /b 1)
echo Done: "%~dp0Living World.zip"
pause
