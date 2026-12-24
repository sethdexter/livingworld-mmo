#!/bin/bash
# Copies people and trolls from the art folder into the Godot project, into a folder of the same name:
# figures holds the first, blocky set, which is drawn far off; figures_v2 the rounder set; figures_v3 the same
# with elbows and knees, and the movements for all of them.
# usage: tools/sync_figures.sh <path to assets/v1/figures, assets/v1/figures_v2 or assets/v1/figures_v3>
set -e
src="${1:?give the path to the figures in the art folder}"; src="${src%/}/"
name="$(basename "$src")"
dst="$(cd "$(dirname "$0")/.." && pwd)/godot/$name"
mkdir -p "$dst"
cp "$src"figure_*.gltf "$src"figures_atlas.png "$dst/"
if [ -f "${src}animations.json" ]; then cp "${src}animations.json" "$dst/"; fi
echo "$name: $(ls "$dst"/*.gltf | wc -l) models"
