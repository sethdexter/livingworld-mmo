cd /home/user/livingworld; G=/home/user/tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64; O=/tmp/chest$1; rm -rf $O; mkdir -p $O; P=$((24800+$1))
dotnet /tmp/coffer/bin/Release/net10.0/coffer.dll $P $1 $3 > $O/server.log 2>&1 & S=$!
timeout 175 xvfb-run -a -s '-screen 0 1280x720x24' $G --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 960x540 --path godot -- --online 127.0.0.1:$P --as chest$1 --chest $2 --online-shots $O/g > $O/g.log 2>&1
kill $S; wait $S 2>/dev/null; cat $O/server.log | grep -v waterskin | tail -30; grep -a "chest:\|door:\|tell:\|evening:\|xception\|   at Living" $O/g.log | cut -c1-900 | tail -9; ls $O/g
