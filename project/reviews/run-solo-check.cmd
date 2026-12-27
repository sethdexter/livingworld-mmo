@echo off
cd /d H:\projects\livingworld-mmo\prototype
"Living World\LivingWorld.console.exe" --resolution 1600x900 --fixed-fps 20 -- --feel-shots H:\projects\livingworld-mmo\prototype\reviews\solo-feel --seed 2 > reviews\solo-feel.log 2>&1
echo exit %errorlevel% >> reviews\solo-feel.log
"Living World\LivingWorld.console.exe" --resolution 1600x900 --fixed-fps 20 -- --roof-shots H:\projects\livingworld-mmo\prototype\reviews\solo-roof --seed 1 > reviews\solo-roof.log 2>&1
echo exit %errorlevel% >> reviews\solo-roof.log
