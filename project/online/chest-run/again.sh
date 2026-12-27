# Joins a land, then another at the same address, then where the game can write nothing. Argument: this computer's network address.
cd /home/user/livingworld; G=/home/user/tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64; A=$1:24650; rm -rf /tmp/again; mkdir -p /tmp/again/data; touch /tmp/again/nodir
go() { # name, seed, data folder, what to do
  XDG_DATA_HOME=/tmp/again/srv $G --headless --path godot -- --host --forget --years 1 --seed $2 --port 24650 > /tmp/again/$1.server 2>&1 & S=$!; sleep 8
  XDG_DATA_HOME=$3 timeout 170 xvfb-run -a -s '-screen 0 1280x720x24' $G --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1280x720 --path godot -- ${4:---together /tmp/again/$1 --join $A} > /tmp/again/$1.log 2>&1; echo "$1: exit $?"
  kill $S; wait $S 2>/dev/null; grep -a "together:\|xception\|   at Living" /tmp/again/$1.log | cut -c1-260; ls /tmp/again/$1
}
go one 1 /tmp/again/data; go two 2 /tmp/again/data; go shut 1 /tmp/again/nodir "--online $A --blunder --online-shots /tmp/again/shut"; ls /tmp/again/data/godot/app_userdata/*/online
