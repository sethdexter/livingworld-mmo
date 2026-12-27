# 16: fields that take their own shape

Applies on 711f48c + 15 (15 has been rebased onto 711f48c in the same folder, so both go in with `git am`).

- A family clears a small patch and widens it a strip at a time while it needs more grain. An edge stops at water, rock, a worn path, a house, the town wall or a neighbour's field.
- `RealmFrame` fields: `Field` has a new last member `Point[] Edge`: the outline in map coordinates, in order round the field. Every point can be seen from `At`. The array is a new object only when the outline changed, so it can be used to decide when to rebuild a mesh.
- `Facing` is the way the furrows run. **`Wide` is the most the field measures along `Facing`, `Deep` the most across it.** The current drawing uses them the other way round: strips should be spaced over Deep and be Wide long, each cut where it meets `Edge`.
- A field given up, or built over, disappears or shrinks from one day to the next.
- Also here: `WearTests.Clothes_that_want_mending...` failed on 711f48c because nobody happened to want mending on day 40. It now waits for a day when somebody does.

Checked: 29 Realm and Wear tests pass, the Godot project builds with 0 errors, three lands run for 20 years (370 to 441 people, hunger 0.03 or less). Not run: the rest of the older suite, and nothing has been looked at in Godot with Edge drawn.
