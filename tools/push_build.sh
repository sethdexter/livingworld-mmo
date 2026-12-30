#!/bin/bash
# Puts the packed game on the branch game-build, which "Update the game.cmd" fetches from.
# That branch only ever holds the newest build: one commit with no history, replaced each time.
# It goes up in parts because GitHub refuses files over 100 MB.
# usage: tools/push_build.sh [folder with the parts and sums.txt]     (after tools/pack_windows.sh)
# Add this build's entry to PATCHNOTES.md too.
set -e
root=$(cd "$(dirname "$0")/.." && pwd)
from=${1:-$root/out/pack}
sums=$from/sums.txt; [ -f "$sums" ] || sums=$root/out/sums.txt
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
cp "$from"/LivingWorld-windows.zip.part* "$tmp/"
grep ' LivingWorld-windows.zip$' "$sums" > "$tmp/sums.txt"
want=$(cut -d' ' -f1 "$tmp/sums.txt")
have=$(cat "$tmp"/LivingWorld-windows.zip.part* | sha256sum | cut -d' ' -f1)
[ "$want" = "$have" ] || { echo "the parts do not match sums.txt" >&2; exit 1; }
echo '* -text' > "$tmp/.gitattributes"
export GIT_INDEX_FILE=$tmp.index; trap 'rm -rf "$tmp" "$tmp.index"' EXIT
cd "$root"
git --work-tree="$tmp" add -A -f "$tmp"
commit=$(git commit-tree "$(git write-tree)" -m "The built game (code at $(git rev-parse --short HEAD) when pushed)")
git push --force origin "$commit:refs/heads/game-build"
