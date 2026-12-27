# 79: a way in from every gate

**What was wrong.** A village behind a wall could build houses across the way in from one of its own gates. The gate stayed open, but whoever came in by it stood in a pocket between the wall and a row of houses and had to walk on to another gate or a long way round. Now and then a gate was even put, on the day the wall was drawn, at a spot from which no way led on in.

**Measured first.** Twelve lands, every gate of every walled village looked at each half year from year 3 to year 20, from 12 m outside the gate to open ground at the middle of the village. "No fair way" means no way at all, or a walk of more than twice the straight line and 10 m.

| | before | now |
|---|---|---|
| gates seen | 567 | 519 |
| no fair way in on the day the wall is drawn | 4 | 0 |
| had a fair way in and lost it later | 19 | 6 |
| looks at a gate that found no fair way in | 141 of 6,156 (2.3%) | 18 of 6,129 (0.3%) |

**The cause.** A household that picks a plot asks that its neighbours' doors stay within reach and that nobody near is sent a long way round. Nobody asked the same for a gate. And a gate was put where the ring of the wall is most worn, whether or not one could walk on in to the well from there.

**The change, at the cause. No chance in it.**
- `Streets.LeavesWaysOpen`: a plot is no good if, with it built, a gate within sight (48 m) is cut off from the well or its way to the well is more than 70 m longer as felt. That is the same 70 m (`GoesRound`) a household already asks for its neighbours. Looked at: the step inside the gate, the step outside it, and 12 m out where people come up to it.
- `Rampart.Around`: a gate is put only where the walk on in to the well is at most twice the straight line and 10 m. Only if that leaves fewer than two gates is one put at the most worn spot regardless.

**What it does to the lands.** 24 lands, twelve years, with and without: people 10,381 to 10,407, households that left 1,293 to 1,063, days spent building, sickness, crowding, health the same. A village gets about one gate in twelve fewer (519 for 567), since a worn spot with houses across it no longer gets one.

**Lands with nobody playing change.** New references from the g39 probe: seeds 1 and 4 differ from 76's.

**Tests.** New `Gates.AGateKeepsItsWayInWhileTheVillageGrowsRoundIt` (two lands, each half year to year twelve, at most 3 in 100 looks at a gate without a fair way in): without the change 31 of 333 and it fails, with it it passes in 47 s. Whole suite: 327 of 327 pass (33 minutes). The 33 tests of online play on shared dealings and fights pass too.

**Play-through.** `--gate-only` (seed 2) now also looks at every gate in the land and stands at the gate with most built round it: 10 of 10 gates have a fair way in; at Marley 14 plots stand within 24 m of the way in and the walk to the middle is 54 m for 53 m.

![The way in between the houses](79-shots/04-the-way-in-between-the-houses.png)
![The same from close by](79-shots/05-the-same-from-close-by.png)

**For the other threads.** No new public names. Files: `src/LivingWorld.Sim/Realm/Streets.cs`, `Rampart.cs`, `tests/LivingWorld.Tests/Gates.cs` (new), `godot/MainFolk.cs`.

**Still open (in BUGS.md).**
- 6 gates in twelve lands still lose a fair way in over 17 years. Three of them are one gate at Kirkshaw going back and forth at the mark (107 m for 48 m: a long house stands in the middle of the village, far from the gate). A plot further than 48 m from a gate is not asked about it.
- A played person's building: measured after this piece in four lands at year ten. At 53 of 56 gates every row of squares across the way in is refused by rules that were there already (the worn way, a house, the palisade, the gate itself), at 2 a household would hold the builder to it, at 1 it can be done. Households hold a builder only to their own way to the well, and nobody who lives inside goes to the well through a gate.
- Nothing in the rules knows that people go out to their fields through a gate: only the way to the well counts.
