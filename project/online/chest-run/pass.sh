# A server in one place and a game in another, which finds it by itself and joins: bash found.sh
cd /home/user/livingworld; G=/home/user/tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64; O=/tmp/pass; rm -rf $O; mkdir -p $O/host $O/guest $O/g
XDG_DATA_HOME=$O/host $G --headless --path godot -- --host --years 3 --password blackthorn > $O/server.log 2>&1 & S=$!
for i in $(seq 90); do grep -aq Listening $O/server.log && break; sleep 1; done
XDG_DATA_HOME=$O/guest timeout 200 xvfb-run -a -s '-screen 0 1280x720x24' $G --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1280x720 --path godot -- --together $O/g --join found --password blackthorn > $O/g.log 2>&1; echo exit $?
kill $S; wait $S 2>/dev/null; grep -a "together:\|xception" $O/g.log; tail -3 $O/server.log; ls $O/g
