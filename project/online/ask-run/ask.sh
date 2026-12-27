# ask.sh <port offset> <seed>: pictures of asking people, not the well, for work in /tmp/ask<offset>/g. Build /tmp/ask and godot first.
cd /home/user/livingworld; G=/home/user/tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64; O=/tmp/ask$1; rm -rf $O; mkdir -p $O; P=$((25200+$1))
dotnet /tmp/ask/bin/Release/net10.0/ask.dll $P $2 > $O/server.log 2>&1 & S=$!
XDG_DATA_HOME=$O/data timeout 200 xvfb-run -a -s '-screen 0 1280x720x24' $G --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1280x720 --path godot -- --online 127.0.0.1:$P --as hood$1 --ask --online-shots $O/g > $O/g.log 2>&1
kill $S; wait $S 2>/dev/null; cat $O/server.log; grep -a "ask:\|online:\|xception\|   at Living" $O/g.log | cut -c1-1800 | tail -6; ls $O/g
