#!/bin/bash
# Pictures from the running online game in one go: builds, grows a small land, joins it, takes the pictures, stops the land.
# usage: tools/shots.sh <godot binary> <folder for pictures> --<scenario> [more client words]     (run from the repository folder)
#   YEARS=16 for a grown town (about 90 s; 4 years has some 190 people and takes about 11 s), HOST="--outfit --benches" for words to the host, PORT= to run two at once.
set -e
godot=$1; to=$2; shift 2; port=${PORT:-24610}; mkdir -p "$to"
dotnet build godot/LivingWorldView.csproj -v q -clp:ErrorsOnly
[ -d godot/.godot/imported ] || "$godot" --headless --path godot --import > "$to/import.log" 2>&1
"$godot" --headless --path godot -- --host --seed "${SEED:-3}" --forget --years "${YEARS:-4}" --port "$port" $HOST > "$to/host.log" 2>&1 & host=$!
trap 'kill $host 2>/dev/null' EXIT
until grep -q Listening "$to/host.log"; do kill -0 $host || { cat "$to/host.log"; exit 1; }; sleep 0.5; done
timeout "${LIMIT:-300}" xvfb-run -a -s '-screen 0 1280x720x24' "$godot" --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1280x720 --path godot -- --online "127.0.0.1:$port" --online-shots "$to" "$@" > "$to/client.log" 2>&1 || echo "client ended with $?, see $to/client.log"
ls "$to"
