#!/bin/bash
# Exports the Windows game and packs it for sending: a zip of the folder "Living World",
# and the same zip cut into 20 MB parts. The source goes over by git.
# usage: tools/pack_windows.sh <godot binary>     (run from the prototype folder)
set -e
godot=$1
# Godot builds the C# with whichever .NET SDK is on the path; use the one kept in ../tools, as open-in-godot.cmd does.
[ -x ../tools/dotnet/dotnet.exe ] && export DOTNET_ROOT="$(cd ../tools/dotnet && pwd -W 2>/dev/null || pwd)" PATH="$(cd ../tools/dotnet && pwd):$PATH"
here=$(pwd)
rm -rf out/windows "out/Living World" out/pack out/LivingWorld-windows.zip
mkdir -p out/windows out/pack
"$godot" --headless --path godot --export-release "Windows Desktop" "$here/out/windows/LivingWorld.exe" > out/export.log 2>&1
test -s out/windows/LivingWorld.exe
# Without the .NET folder the game only says ".NET assemblies not found"; the export reports success anyway.
ls -d out/windows/data_*_windows_x86_64 >/dev/null 2>&1 || { echo "The C# was not built (see out/export.log). Nothing was packed." >&2; exit 1; }
# The figures from before they had elbows and knees, kept to switch back to with a double click.
printf '@echo off\r\nstart "" "%%~dp0LivingWorld.exe" -- --straight-limbs\r\n' > "out/windows/Straight limbs.cmd"
# Two players in one land on one computer: a server without a window, and two games that join it.
{
  printf '@echo off\r\n'
  printf 'start "Living World server - close this last" "%%~dp0LivingWorld.console.exe" --headless -- --host\r\n'
  printf 'start "" "%%~dp0LivingWorld.exe" -- --online\r\n'
  printf 'start "" "%%~dp0LivingWorld.exe" -- --online --as second\r\n'
} > "out/windows/Two players.cmd"
# Whether playing online works on this computer, said line by line; it needs no friend and touches no land of the player's.
printf '@echo off\r\n"%%~dp0LivingWorld.console.exe" --headless -- --net-check\r\npause\r\n' > "out/windows/Check playing online.cmd"
# How to get a friend in, for whoever opens the folder. Notepad wants its own kind of line ends.
sed 's/$/\r/' "tools/Play with friends.txt" > "out/windows/Play with friends.txt"
cp -r out/windows "out/Living World"
# Git for Windows has no zip; PowerShell does.
if command -v zip >/dev/null; then (cd out && zip -q -r LivingWorld-windows.zip "Living World")
else (cd out && powershell -NoProfile -Command "Add-Type -A System.IO.Compression.FileSystem; [IO.Compression.ZipFile]::CreateFromDirectory('Living World', 'LivingWorld-windows.zip', 'Optimal', \$true)" </dev/null); fi
(cd out && split -b 20m -d LivingWorld-windows.zip pack/LivingWorld-windows.zip.part)
(cd out && sha256sum LivingWorld-windows.zip | sed 's/ \*/  /' > sums.txt && cat sums.txt && ls -l pack)
