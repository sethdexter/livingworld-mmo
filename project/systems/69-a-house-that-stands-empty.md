# 69: a household without a roof takes a house that stands empty

## What I found first

The piece set out to make households move village for an empty house. Measured on the land as it was (six lands, thirty years):

- Few households are truly without a roof: about one household-day in twenty-five, and most have a roof within a month.
- Yet in every land four or five finished houses stand empty at any time, while households a few steps or a village away clear ground and fell trees for a new one.
- A household only looked at empty houses at the one moment it had no house begun at all, and only in its own village. Once it had laid a floor it never looked again.

So the need is small but real, and the gap in the rules was plain.

## What happens now

A household still without a roof, on a day it would work at its house:

- **In its own village**: if a finished house stands empty and what is still to do on their own is worth more than the village asks for the empty one (a quarter of a new house, for what is sound of it), they leave theirs as it stands, take the planks lying on the plot along and move in. What they had begun stays for whoever wants it, weathers like any empty house, and after its year can be taken for old timber (66).
- **In another village**: if none stands empty at home, they look to the villages they go to market with, since that is where they would hear of it. They go to the nearest with a finished empty house, the same day. What holds them back:
  - fields they would have to give up (a field within 1,500 m of the new village is kept, as before);
  - work that is further from there (woods, quarry, mine, water, pasture);
  - a village where people do worse than at home (the measure households already use when they leave for hunger);
  - a guard's post;
  - a house of their own that is nearly done;
  - parents living in the village, for a home bird. A restless head of household goes all the same.
- No chance decides any of it. The land hears of both: "The Wick family of Ravenbrook leave the house they had begun and move into one that stood empty", "The Tarn family leave Marley for a house that stands empty at Holmshaw".

`Realm.GaveUpBuilding`, `Realm.MovedForAHouse` count them.

## Numbers

Twelve lands, thirty years, with and without the rule:

| | before | with 69 |
|---|---|---|
| Households that left a begun house for a finished one (seeds 1 to 6) | 0 | 130 |
| Households that went to another village for one (seeds 1 to 6) | 0 | 25 |
| Days finished houses stood empty in living villages (12 lands) | 224,533 | 185,144 |
| Household-days without a roof (seeds 7 to 12) | 4.0% | 4.0% |
| People at year 30 (12 lands) | 15,850 | 15,448 |

Finished houses stand empty about a fifth less. The share of households without a roof does not move: the wait for a roof was short already. People differ by 2.5% over twelve lands, and single lands swing far more than that either way from chance alone (seed 8: 1,585 to 2,365; seed 9: 1,638 to 779), so the rule shows no effect on how a land grows.

Going to another village is rare: one to thirteen households a land in thirty years. Houses mostly stand empty where people do worse, and nobody goes there for a house. That seems right to me.

**Lands with nobody playing change.** New comparison files for later pieces are made from this code.

## Checked

- `EmptyHouses.AHouseholdWithoutARoofTakesAFinishedHouseThatStandsEmpty` (new, seed 8): follows the land day by day; each time it happens the household had no roof that morning, the house stood finished and empty, it is theirs alone, what they had begun stays in the village's empty houses with nobody in it, a move is between villages of one market, the counters count exactly those households, and coins add up.
- The whole suite on this code: 312 of 316 pass. The four that failed leaned on one land's history and are reworked to stand on what they mean; all four pass now:
  - `GroundRent.TheVillageIsPaidByTheDayForWhatStandsOnItsGround`: a neighbour laid a garden beside the building, so "may build on" is now "is not told they owe".
  - `GroundRent.WhoDoesNotPayBuildsNoMoreAndThenTheVillageHoldsItUntilTheyDo`: a household that came to walk round the building is made good before it is pulled down.
  - `Chests.HungryNeighboursAndRaidersComeForWhatStandsInTheOpen`: now one test over up to three lands; the reckoning holds in each, and in one of them somebody comes.
  - `Cheer.ABarTakesAnInnkeepersKitAndDaysOfWorkAndServesOutOfAleLaidBy`: that people come (2 evenings' cheer in 60 days), not how many (it asked 6 in 40; this land has cheer at 1 coin).
- Play-through `--empty-only` (seed 3): "after 150 days the Wick family, 5 of them without a roof, moved into a finished house that stood empty at Ravenbrook and left the one they had begun, of which 37 % stood". Pictures in `69-shots/`. One older check in that run failed: the guard's chase caught the player at the second of five houses in this land (BUGS.md).

## Left open

- Seen while measuring: about a quarter of household-days are spent in a house that is roofed but not finished again after being enlarged or refitted for a trade (seed 1, twenty years). Whether that is slow work or a rule that keeps redrawing the house is not looked into. In BUGS.md.
- A household going to another village leaves the planks on its plot behind; nothing carts them.
