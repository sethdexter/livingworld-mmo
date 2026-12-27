# 47: the land tells a wall from a floor

Until now the land knew only which squares a player had built on. A plank floor stood in people's way like a wall, a doorway was no way in, and a chest counted as walled in by anything at all standing round it. Now whoever builds can say where the walls are.

## The call

`Realm.SetBuilt(Settler who, Point[] cells, (Point A, Point B)[]? shut = null)`, as agreed with the online thread.

- Each pair is the middles of two squares side by side with a wall between them at ground level. Doors, gates and gaps are left out; fences are in. `Lots.Shut(lots)` in Building.cs (online patch 18) works the pairs out of the pieces.
- **Left out (null):** nobody has said. Every square counts as a wall, exactly as before.
- **An empty list:** floors only. People walk over them.
- Either way round, and not exactly on the middle, is understood. A pair that is not two squares side by side is dropped. A pair may name a square that is not in `cells` (a wall at the edge of a yard).
- Kept on the stead (`Stead.Shut`, `Stead.Said`) and saved with the land.

## What changes

- **People walk over a floor, go round a wall and through a doorway.** The village's ground (Streets, on 2 m squares, the same squares as building) now has walls between squares as well as things standing on them (`Grid.East`, `Grid.South`). A step, a slanting step past a corner and a straight line all stop at them.
- **Only walls are in anybody's way** (patch 45). A household's walk to the well is reckoned over floors and through doorways. What they pull down, when it comes to that, is the squares on either side of the walls their old way went through, not every square of floor on it.
- **The squares are taken ground all the same:** ground rent, `WhyNotBuild`, ploughs, tents and new houses keep off a floor as before.
- **A chest is walled in by its room** (patch 46, `Realm.Within`). The room is the squares of the keeper's one can walk to from the chest without stepping through a wall or out to the rim. What counts is how much of the way round that room is wall. In a two-by-two hut with one doorway that is seven parts in eight; with floor only it is nothing; a lean-to with one wall behind it is a quarter. The page (J) says "walled in on every side", "walls stand round it, with a way in", "a wall or two by it", or "in the open".
- `Realm.WouldBeInTheWay(who, squares, shut = null)` takes the walls that would stand, in the same way.

## For the screen (prototype thread)

- In `TellBuilt`: `_realm.SetBuilt(_self, middles, Lots.Shut(_built.Lots.All))`. That is all that is needed.
- Where you flash `WouldBeInTheWay` after a piece goes up, pass the walls the new piece would add (or `Lots.Shut` of everything with the piece in it) as the third argument. Without it a new floor square is still warned about as if it were a wall.
- `--folk-shots <dir> --walls-only --seed 3` plays it with your `Hut` (script `/home/user/wallshots.sh` here), about 3 minutes.

## For online play

Pass `Lots.Shut(...)` as the third argument where HostYards calls `SetBuilt`, and to `WouldBeInTheWay`. Your own rule that another player must have no built wall between them and a chest stands beside this and is not replaced by it.

## Choices Claude made, easy to change

A slanting step past a corner is refused if any wall touches that corner. A doorway is open ground: a door that shuts, or locks, is not in the rules yet. A square of the keeper's with open ground beside it and no wall between counts as outside when a chest's room is reckoned.

## Measured (play-through, seed 3, year 7, a hut of 67 real pieces 35 m from the well of Penwood)

| 10 m straight across where the hut stands | walked |
|---|---|
| before it was built | 10.0 m |
| built, nobody has said where the walls are | 15.7 m, round the whole of it |
| told it is floor only | 10.0 m, straight over |
| told its seven walls and the doorway | 10.8 m, round the walled room |

From outside to the far corner inside, by the doorway: 7.3 m.

## Checked

- Four new tests (`tests/LivingWorld.Tests/Walls.cs`): squares that shut a household in as walls are in nobody's way as floor, and with a wall along them the household pulls down only squares beside a wall; people walk 4 m over a floor, more than 12 m round a wall of nine squares and 4 m again through a doorway in it; a chest's room; saved with the land.
- The tests it touches pass: ways (3), the chest tests but the ten-year one (6), building on ground (4), ground rent (3), saving a land (3).
- With nobody playing a land comes out the same as with 46, line for line (seeds 1 and 4, 30 years: 1,356 and 741 people).
- Pictures in `47-shots/`.
