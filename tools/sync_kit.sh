#!/bin/bash
# Copies the building kit from the art folder into the Godot project: pieces, props, far-away stand-ins,
# textures and kit.json. Previews, baked example houses and the generator script stay behind.
# usage: tools/sync_kit.sh <path to assets/v1/kit>
set -e
src="${1:?give the path to the kit in the art folder}"; src="${src%/}/"
dst="$(cd "$(dirname "$0")/.." && pwd)/godot/kit"
mkdir -p "$dst/textures"
for f in "$src"*.gltf; do
  name="$(basename "$f")"
  case "$name" in plan_*|example_*) continue;; esac
  cp "$f" "$dst/"
done
cp "$src"kit.json "$src"vehicles.json "$dst/"
cp "$src"textures/*.png "$dst/textures/"
echo "kit: $(ls "$dst"/*.gltf | wc -l) models, $(ls "$dst"/textures/*.png | wc -l) textures"
