# swap.sh <port offset> villager|player|well|hired <seed>: pictures of the trade box in /tmp/swap<offset>/g. Build /tmp/swap and godot first.
cd /home/user/livingworld; G=/home/user/tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64; O=/tmp/raise$1; rm -rf $O; mkdir -p $O; P=$((24900+$1))
dotnet /tmp/raise/bin/Release/net10.0/raise.dll $P $2 $3 > $O/server.log 2>&1 & S=$!
XDG_DATA_HOME=$O/data timeout 160 xvfb-run -a -s '-screen 0 1280x720x24' $G --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1280x720 --path godot -- --online 127.0.0.1:$P --as hood$1 --raising ${4:-} --online-shots $O/g > $O/g.log 2>&1
kill $S; wait $S 2>/dev/null; cat $O/server.log; grep -a "raise:\|hired:\|guide:\|online:\|xception\|   at Living" $O/g.log | cut -c1-700 | tail -6; ls $O/g
