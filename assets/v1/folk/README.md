# The people of the game, in the manner of sprites/townsperson.png

- `sculpt.py` the kit: distance-function layers, meshing, unwrap, paint from the full sculpt. `shapes.py` faces, hands, cloaks, hoods. `people.py` who wears what (tables MEN and WOMEN), hats, beards, bodies, tools, and the writer.
- Needs: numpy, scipy, scikit-image, pillow, numba, xatlas, fast-simplification. `PAINTING` (environment) is the path of `sprites/townsperson.png`.
- `python3 people.py <out>` writes `<out>/folk` (about 8,000 triangles each) and `<out>/folk_far` (about 2,500) for `godot/`. Parts already made are kept in `$FOLK_CACHE`; name parts to make again: `python3 people.py out smith/head,tool/axe`, or `all` (about 4 minutes).
- `figures_mask.png` says where the cloth is dyed: red the wearer's colour, green the town's livery. Dyed cloth is painted neutral.
- Same part names and joints as `godot/figures_v3`, whose `animations.json` moves them. Beasts and trolls are still figures_v3.
- After changing the files in `godot/`, run Godot once with `--headless --import`.
