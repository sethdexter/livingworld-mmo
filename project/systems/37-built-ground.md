# 37: built ground is taken ground, and dressed stone

On top of 3beeccb.

## The two calls for Built.cs (under the gate)
- `void Realm.SetBuilt(Settler who, Point[] cells)`: the middles of all 2 m cells with a piece on the ground floor, the whole list each time. It returns at once when nothing changed. When something did, each village within about 400 m works its ways out again, which takes some milliseconds. An empty list clears it.
- `string? Realm.WhyNotBuild(Settler who, Point at)`: a sentence for the player, or null when the spot is free. It names: water, the edge of the land, another player's building, a ploughed strip (with the family), a shared field, a garden (with the family), a bridge, a gate, the palisade, the market place, a house plot, a well or other common building, a tent, somebody's workshop, and a way people walk every day (unless it leads to the builder's own walls).
- Also `Realm.BuiltBy(Point)`, `BuiltNear(Point, metres)` and `Realm.Steads`.
- It is saved with the land. Until you call SetBuilt, nothing changes.

## What the land does with it
- Families do not put houses, tents, strips or gardens on built cells. Fields and gardens keep 4 m off. People walk round them. A palisade begun later goes round what stands at the village edge.
- Strips, gardens and houses that are already there stay, so ask WhyNotBuild before a piece goes up.

## Dressed stone
- `Realm.DressStone(who)`: a spell (quarter day) of the player's own work. It needs rough stone and a tool, and a whole day dresses about ten blocks.
- `Realm.DressingOffer(who, at)` and `HaveDressed(who, at)`: somebody in the village leaves their own work for the day and dresses up to a day's worth, for what their day is worth to them. Blocks come at once, and that person does nothing else that day.
- Rough stone is bought from families who quarry, as before. On screen: the "You" page shows both buttons while rough stone is in the pack.

## Files
- New: RealmBuilt.cs, godot/MainStone.cs, tests BuiltGround.cs. Small hooks in Streets, RealmFields, RealmGardens, Rampart, RealmHire, MainFolk. None of yours.
- `--folk-shots <dir> --stone-only --seed 3` plays the stone part.

## Tested
- 4 new tests pass. One of them fails when the keeping off is switched off, as it should. Stone was played on screen in the cloud. Building itself was not played with these calls, because they are called from your side.
- With no player, two lands (seeds 2 and 5) come out the same after 30 years as with 36.

## Not in yet
- A player can wall somebody's door in: only the spot itself is checked, not the way round it.
- Nobody asks rent for built ground, and families do not buy or use what a player built.
