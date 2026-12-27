@echo off
cd /d H:\projects\livingworld-mmo\prototype
"Living World\LivingWorld.console.exe" --resolution 1600x900 --fixed-fps 30 -- --folk-shots H:\projects\livingworld-mmo\prototype\reviews\wall-gate --gate-only --seed 1 > reviews\wall-gate.log 2>&1
echo exit %errorlevel% >> reviews\wall-gate.log
