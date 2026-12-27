# 76: a gate nobody can walk through

Found by a test while 75 was run: `TrollsOfTheRealm.EveryDoorInsideAWallCanBeReachedThroughAGate` failed at Undermoor in the land of seed 2, "somebody walks through the wall".

## What I measured first

Twelve lands, at years 8, 14 and 20: 289 walled villages and 653 gates in all. From twelve metres outside each gate to the open ground in the middle of its village:

- At 5 gates there is no way in at all.
- Four villages have **every** gate shut. One of them, Dunlaw, has 23 people at year 14 and 52 at year 20.
- A way from outside a gate to one of the village's houses goes through the wall on 33 of 6,784 walks.

## The cause

Two things together (`Streets.cs`):

1. People walk on squares two metres across. A gate is five metres wide. The wall's posts take up every square they touch, a little to either side of the line as well. Where a gate stands square to the squares that leaves room. Where it stands at a slant, the posts on either side take the squares of the gateway too, down to the one the gate's own middle is in.
2. When no way is found between two spots, the answer is a straight line through whatever stands between. So nobody at such a village is stuck. They go through the wall.

## What changed

No post is set in the squares a gateway goes through: wherever one stretch of the wall does not join the next, the squares on a pace-wide strip through the middle of the gap, out and in, stay as they were. Water in a gap is still water.

The gateways are found from the wall's own stretches, so a land saved before this opens its gates too the next time its streets are laid out.

I did not change the second thing. What to do when there is truly no way is a wider question and is on the bug list.

## Numbers

The same count, twelve lands at years 8, 14 and 20:

| | before | with 76 |
|---|---|---|
| Gates with no way in | 5 of 653 | 0 of 620 |
| Villages with every gate shut | 4 | 0 |
| Walks from a gate to a house that go through the wall | 33 of 6,784 | 2 of 6,620 |
| Gates people go round by another | 16 | 13 |

The lands themselves, 24 of them over twelve years, with and without: 433 people a land at year 12 against 452 (11 lands up, 13 down, well within chance), hunger, sickness and building the same. Nine of the 24 are the same land to the last person at year 6: no wall had gone up in them yet.

**Lands with nobody playing change**, since who can walk where decides how far things are.

## Left open

- At 13 of 620 gates the village has grown houses and plots across the way in from that gate, and people go round by another gate (drawn out at Oakmoor in the land of seed 3). Nothing keeps a way open from a gate to the middle of the village.
- The 2 walks through a wall that are left go to a house whose door opens on a yard closed in by other houses. With no way found the answer is still a straight line.

## Tests

- New: `TrollsOfTheRealm.EveryGateCanBeWalkedThrough`: from outside every gate of every walled village to the middle of the village, on open ground at every step and through no stretch of wall.
- It and `EveryDoorInsideAWallCanBeReachedThroughAGate` both fail on the build without the change (Undermoor) and pass with it.
- The whole suite once: 322 of 323 pass in 33 minutes. The one that failed, `Marches.SomeMarchesAreLostAndTownsPayForSome`, wanted at least one march against the trolls lost in its four lands. People set out only when they reckon themselves strong enough, so about one march in a hundred is lost (4 of 294 over twenty lands with the change, 2 of 168 over eight without): the test leaned on its four lands. It no longer asks for a lost march there, and a new test, `AMarchThatThoseWhoSaidTheyWouldComeStayAwayFromIsThrownBack...`, loses one for a reason: sixty strangers say they will come and stay away. Thrown back in five lands of five tried. The four marches tests pass (3 minutes).

## Played through

A new play-through, `--gate-only` (`sh gateshots.sh`, land of seed 2): it picks the gate in the land that stands most askew to the squares, leaves out gates the village has grown houses across, and walks from twelve metres outside to the middle of the village.

It took the gate of Thornlaw (102 people), 44 degrees askew: 48 m to the middle of the village, no step through the wall, none off open ground, and within half a metre of the middle of the gateway. Pictures in `76-shots/`: outside the gate and in the gateway, side by side and enlarged, and in the middle of the village.

## For the other threads

- Sim: `Streets.cs` only. No new public name.
- godot: `MainFolk.cs` only, a new play-through `--gate-only`. Nothing in the view changes; villagers at such villages now come and go by the gate.
- Comparison files for lands with nobody playing: `/tmp/w76.1.txt`, `/tmp/w76.4.txt`.
