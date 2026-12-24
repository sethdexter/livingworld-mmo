#!/bin/bash
# Copies the people and trolls from the art folder into the Godot project.
# usage: tools/sync_figures.sh <path to assets/v1/figures>
set -e
src="${1:?give the path to the figures in the art folder}"; src="${src%/}/"
dst="$(cd "$(dirname "$0")/.." && pwd)/godot/figures"
mkdir -p "$dst"
cp "$src"figure_*.gltf "$src"figures_atlas.png "$dst/"
echo "figures: $(ls "$dst"/*.gltf | wc -l) models"
