cd /home/user/livingworld; G=/home/user/tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64; O=/tmp/guardshots; rm -rf $O; mkdir -p $O
dotnet /tmp/ruinsrv/bin/Release/net10.0/ruinsrv.dll 24850 guard > $O/s.log 2>&1 & S=$!
for i in $(seq 90); do grep -q Listening $O/s.log && break; sleep 1; done
timeout 170 xvfb-run -a -s '-screen 0 1280x720x24' $G --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 960x540 --path godot -- --online 127.0.0.1:24850 --as ruin --assault --guards --online-shots $O/g > $O/g.log 2>&1; kill $S; cat $O/s.log; grep -a "chest:\|xception" $O/g.log | cut -c1-900; ls $O/g
