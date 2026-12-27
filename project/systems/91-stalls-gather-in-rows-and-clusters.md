# 91: stalls gather in rows and clusters, the way houses do

Asked by odyssues, 26 Dec 12:00 UK: "stalls shoudl gather like house is line and clusters".

## What was wrong

Each stall took a free spot on the square by itself: at least 4.2 m from the next, turned roughly towards the well, wherever the grass was least trodden. On four lands the markets were a sprinkle of single stalls, each at its own angle (top half of `91-shots/04-from-above-before-and-after.png`). Houses stand wall to wall along the lanes; the stalls beside them did not.

## The rule now (src/LivingWorld.Sim/Realm/RealmFrames.cs, `SetUp`, `StallFits`, `Beside`, `Corner`)

Nothing is laid out. Each morning the sellers come one after another and each decides for itself:

- **Whoever has a usual place takes it again** if it is free and a neighbour is selling today too (next to them, one place along, or facing them across the way). The usual places of those who are on their way this morning count as taken: everybody knows whose they are.
- **Everybody else goes where the buyers are**: beside a stall, at either end of its row (2.6 m on, the same way round), across the way from it front to front (5.2 m), or behind it back to back (3.2 m). Of the places that fit they take the one off the trodden way with its front on it, nearest the thick of the stalls and the well, each household with its own leaning.
- **Nobody keeps a place for a neighbour who stayed at home.** Their place is free to whoever comes.
- **The first of the day**, with nowhere of their own, goes to the edge of the ground people tread and faces it.
- **About one household in eight keeps to itself** in a corner of its own, at least 7.8 m from anybody. Others may join it there, and so a second cluster begins.
- A stall fits only on open ground: off house plots, out of water, 4 m clear of the well, not before another stall's counter where its buyers stand, and not on top of whoever minds the next one.

So rows grow outward from the first stall, double up across the way and back to back, and break where a house or the well is in the way. A stall a played person keeps follows the same rule.

To change it: the three distances are `RealmFrames.StallApart`, `StallAcross`, `StallBehind`. To have fewer loners, lower the 0.12 in `SetUp`. To take it out, put back the old `SetUp` from 598b7f5.

## Measured

Six lands, year 8, every market at 11 in the morning for three weeks (probe `/home/user/g91b`):

| | before | now |
|---|---|---|
| stalls beside, behind or across from another | none by the rule (all at least 4.2 m apart) | 91 to 95 in 100 |
| the closest two | 4.2 m | 2.45 m, never closer |
| same place as the day before | all (places were kept 25 days whether used or not) | 84 to 93 in 100 |
| longest row in a market on a day | 1 | 2.4 to 3.3 on average, 10 at most |

The same lands with nobody playing are unchanged (land 1 compared line for line with the reference of 88): only where a stall is drawn and stood at has changed, not who sells what.

## Tested

- New test `Stalls.StallsGatherInRowsAndKeepTheirPlaces` (land 2, year 6, two weeks): no stall on a plot, in water or within 4 m of the well; no two under 2.4 m; of markets with four stalls or more, 85 in 100 stand with another and half side by side in a row; 70 in 100 of those who come again stand where they stood.
- Older tests that look at stalls or frames: 21 of 21 (`RealmTests`, `Shops`, `Booth`).
- Online tests `SharedDealings` and `SharedFights`: 41 of 41.
- Played in the game, `--stalls-only` (new), lands 1 and 2: at Marley 12 stalls on market day, all 12 with another, the closest 2.5 m; the day after 18 stand, 10 of them from the day before and 8 of those in the same place. At Birchcrag 4 stalls, then 21 the day after, all 4 from the day before in the same place.
- `git am` clean on 598b7f5; view, server and tests build (8, 0, 12 warnings as before).

## Pictures (91-shots/)

1. `01-a-market-in-rows.png`: Birchcrag, a row of five with a second row behind it and clusters by the well.
2. `02-rows-by-the-well.png`: Marley, a row beside the well and pairs round it.
3. `03-among-the-stalls.png`: down among them.
4. `04-from-above-before-and-after.png`: two markets drawn from above, before (top) and now (bottom).

## Files

- `src/LivingWorld.Sim/Realm/RealmFrames.cs`: the rule.
- `tests/LivingWorld.Tests/Stalls.cs`: the test.
- `godot/MainFolk.cs`: `PlayStalls`, flag `--stalls-only` (about 3 minutes).

## Left open (in BUGS.md)

- Which stalls come on which day is the land's own doing and not touched here: on land 1 Birchcrag had 4 stalls on its busiest day and 21 the day after.
- People still walk through stalls on their way across the square, as before; with rows it shows more.
- Sellers of the same ware do not seek each other out (a butchers' row). Not asked for; easy to add as one more leaning in `Beside`.
- A stall with no cloth over it is the "plain" stall of the kit, not a fault.
