cd /home/user/livingworld; rm -rf /tmp/ownland /tmp/odata; mkdir -p /tmp/ownland /tmp/odata
XDG_DATA_HOME=/tmp/odata timeout 560 xvfb-run -a -s '-screen 0 1280x720x24' /home/user/tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64 --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1280x720 --path godot -- --together /tmp/ownland --own > /tmp/ownland/log 2>&1; echo exit $?
grep -a "together:\|ERROR\|xception\|   at Living\|^[0-9][0-9]:" /tmp/ownland/log | cut -c1-300 | tail -40; ls /tmp/ownland; ls /tmp/odata/godot/app_userdata/*/*
