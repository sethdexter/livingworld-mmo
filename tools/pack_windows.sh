#!/bin/bash
# Exports the Windows game and packs it for sending: a zip of the folder "Living World",
# the same zip cut into 20 MB parts, and a zip of the source.
# usage: tools/pack_windows.sh <godot binary>     (run from the prototype folder)
set -e
godot=$1
here=$(pwd)
rm -rf out/windows "out/Living World" out/pack out/LivingWorld-windows.zip out/prototype-source.zip
mkdir -p out/windows out/pack
"$godot" --headless --path godot --export-release "Windows Desktop" "$here/out/windows/LivingWorld.exe" > out/export.log 2>&1
test -s out/windows/LivingWorld.exe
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
(cd out && zip -q -r LivingWorld-windows.zip "Living World")
(cd out && split -b 20m -d LivingWorld-windows.zip pack/LivingWorld-windows.zip.part)
git ls-files -z | xargs -0 zip -q out/prototype-source.zip
# The source goes over in parts too: a file sent to the PC may be 25 MB at most.
(cd out && split -b 20m -d prototype-source.zip pack/prototype-source.zip.part)
(cd out && sha256sum LivingWorld-windows.zip prototype-source.zip > sums.txt && cat sums.txt && ls -l pack)
