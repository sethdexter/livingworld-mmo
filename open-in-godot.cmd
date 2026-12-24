@echo off
rem Opens the Living World project in the Godot .NET editor kept in ..\tools.
rem It installs nothing: the .NET SDK in ..\tools\dotnet is only put on the path
rem of this one window. Godot and .NET keep their usual settings and package
rem caches in your Windows user folder, as they do on any PC.
rem   open-in-godot.cmd            opens the editor
rem   open-in-godot.cmd --check    only says what it found, and opens nothing
setlocal
for %%i in ("%~dp0..\tools") do set "TOOLS=%%~fi"
set "PROJECT=%~dp0godot"
set "GODOT=%TOOLS%\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe"
set "GODOT_CONSOLE=%TOOLS%\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"

if exist "%GODOT%" goto have_godot
echo The Godot 4.7.2 .NET editor was not found here:
echo   %GODOT%
echo Get the .NET build from https://godotengine.org/download/windows and unpack it into
echo   %TOOLS%
goto failed

:have_godot
if not exist "%TOOLS%\dotnet\dotnet.exe" goto find_sdk
set "DOTNET_ROOT=%TOOLS%\dotnet"
set "PATH=%TOOLS%\dotnet;%PATH%"

:find_sdk
rem For this window only: no usage reports, and none of the SDK's first-run extras
rem (it would otherwise make a web development certificate for this Windows user).
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_NOLOGO=1"
set "DOTNET_GENERATE_ASPNET_CERTIFICATE=false"
set "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=false"
set "SDK="
for /f "delims=" %%s in ('dotnet --list-sdks 2^>nul') do set "SDK=%%s"
if defined SDK goto have_sdk
echo No .NET SDK was found, and the editor needs one to build the C# code.
echo Install the .NET 10 SDK from https://dotnet.microsoft.com/download and run this again.
goto failed

:have_sdk
if /i "%~1"=="--check" goto check
echo Opening the project in Godot. The first time takes a minute or two while it reads the art,
echo and the first build fetches a few packages from nuget.org. Press F5 in the editor to play.
start "" "%GODOT%" --editor --path "%PROJECT%"
exit /b 0

:check
echo Editor:   %GODOT%
"%GODOT_CONSOLE%" --version
echo .NET SDK: %SDK%
echo Project:  %PROJECT%
if not exist "%PROJECT%\project.godot" echo The project was not found there.
if not exist "%PROJECT%\project.godot" exit /b 1
exit /b 0

:failed
if /i "%~1"=="--check" exit /b 1
pause
exit /b 1
