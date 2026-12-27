# 72: more people than beds

From the bug list (71): a third of household-days were spent with more people in the house than its beds hold.

## What I measured first

Twelve lands, twenty years, before any change:

- 34% of household-days under a roof were crowded (more people than two to a bed). 15% of all people under a roof had no bed.
- A household stayed crowded for four to six months at a time at the median (a year has 120 days), a quarter of them for 320 to 460 days, the longest for 2,142 days.
- On a crowded day, why the household had not added to its house:
  - 67%: less than ten days' pay in coin, which the rule asks for before a household even thinks of it. Half of those had ten days' food in the larder.
  - 11%: one of them was away with the cart, and then nobody at home thought about the house.
  - 8%: no larger drawing made room.
  - 8%: the house was already being worked on. 6%: they would add to it the next time they thought of it (once in sixty days).
- The cost of a larger house never stopped anybody: their means count their own hands, which is right, since they build it themselves.

## The cause

Three things in the rules (`Settle` in `RealmLives.cs`, `Architect.Larger`):

1. **Ten days' living was counted in coin only.** The ten days' pay stands for what a household lives on while its hands are on the house. But village households live off their larder. A farmer with grain for two months and forty coins could not add a room.
2. **Nobody thought about the house while the trader was away.** The household's whole thinking stopped for the trip, though those at home do the building.
3. **Only one step at a time was tried.** A house can grow by a floor, a bay, or something behind. A low house two bays wide with a workbench in it gains no bed from a floor alone (the bench takes the new room) nor from a bay alone (beds are upstairs). It needs both, and that was never tried.

## What changed

- A crowded household adds to its house once ten days' living is laid by, in coin or in food.
- It does so whether or not one of them is away.
- Where no single step makes room for a bed, two together are tried: a floor with a bay, or a floor with a lean-to or a wing behind.

No chance, no new numbers: the ten days were there, and are now counted in kind as well.

## Numbers

Twelve lands, twenty years, with and without:

| | before | with 72 |
|---|---|---|
| Crowded household-days under a roof | 34.2% | 15.4% |
| By land | 30 to 41% | 13 to 18% |
| People under a roof with no bed | 15.2% | 6.6% |
| A spell of crowding, median by land | 131 to 198 days | 51 to 76 days |
| Houses with one bed at year 20 | 670 | 321 |
| Houses with two beds | 701 | 620 |
| Houses with three beds or more | 855 | 1,135 |
| Roofed houses being worked on at year 20 | 65 | 135 |
| People at year 20 | 10,003 | 9,118 |
| Starved in twenty years | 183 | 200 |

People: five lands came out higher and seven lower, by 27 to 577 either way. The mean difference is a fifth of a land's usual swing, so I cannot tell it from chance.

Because the figure kept coming out lower, I counted 24 more lands over twelve years, with and without:

| | before | with 72 |
|---|---|---|
| People at year 6, a land | 322 | 318 |
| People at year 12, a land | 519 | 482 |
| Lands higher, lower | | 12, 12 |
| Births in twelve years | 144 | 134 |
| Starved | 9.5 | 12.7 |
| Of everybody's days, spent building | 1.25% | 1.42% |
| Of everybody's days, sick | 0.80% | 0.78% |

Again about 7% fewer on average and again within chance (the difference is one standard error). Only the building days differ for certain. So adding to houses may cost a few people in a hundred, through the days and timber it takes, or nothing: these lands swing too widely to say. Sickness and hunger are the same. It is the figure to watch.

What is left crowded: households with neither coin nor food laid by (46% of crowded days now), and houses being worked on (21%).

**Lands with nobody playing change.**

## Left open

- Nobody feels sleeping without a bed. Beds only say when a household adds to its house and how many beds it can let. If crowding should be a need like cold or a leaking roof, it has to cost something: that is a choice for a later piece.
- A household adds to its house in any season, also in winter.
- Half of crowded days are households with nothing laid by at all.

## Tests

- New: `Crowded.ACrowdedHouseholdWithFoodLaidByAndNoCoinToSpeakOfAddsToItsHouse`: crowded households with neither coin nor food are given a month's food; within sixty days they have drawn their house again with more beds, or are crowded no longer, or nothing larger is within their means.
- New: `Homes.A_low_house_with_a_bench_grows_by_two_steps_at_once_where_one_makes_no_room`: such a house grows to two floors and three bays or something behind, can be built so piece by piece while lived in, and on ground with no room it stays as it is.
- Both fail on the build without the change.
- The whole suite once: 308 of 318 passed (46 minutes, other runs shared the machine). The ten that failed leaned on one land's history and are reworked to stand on what they set up; all pass by themselves:
  - `Doors` (three): the helper gave the smith's house one tool for two locks, used up the day in a village without a smith, and one test wanted twenty grown people in the village.
  - `NeedsTests.VillagesFillInFields…`: a strip in the woods was looked for only every tenth day.
  - `Cheer.TheWantOfCheerGrows…`: villagers drank at the test's bar at ten times the going price, once cheer had come to be worth more. Now a hundred times.
  - `EmptyHouses` (two): in seed 1's land every ruin now stands in a village nobody lives in, so the test takes the first of three lands where a ruin is carried from and one is gone, and leaves builders beside an old ruin short of planks. A house left behind was taken by another roofless household the same day. Going to another village for a house happens once in ten or twenty years, with or without 72, so the test gives a land twenty.
  - `GroundRent` (two): the widest village of seed 3 had no free patch; the first village with room serves.
  - `Walls.AFloorIsInNobodysWay…`: found a fault in a rule, below.

## A fault in an older rule, found by the suite

`WaysDay` in `RealmWays.cs`: a household shut in by a played person's walls pulls down what is in its way the same day. It did nothing when a second household was also hindered, had not yet been told, and what the two were owed came to more than the pulling down would cost. Now whoever is shut in always clears their own way. One line. Lands with nobody playing are not touched by it.
- Play-through: `--folk-shots <dir> --crowded-only --seed 3` (script `/home/user/crowdshots.sh`, about seven minutes). In year 7 the Sedge family at Ravenbrook, five of them in a house with one bed, had 401 coins (ten days' pay there is 3,480) and 49 days of food. They drew their house again from two bays to three, for two beds, went on living in it, and 69 days on it was done. Ten of that land's 53 households under a roof were crowded that day.

## Pictures

- [Before, during and after, close up](72-shots/02-before-during-after.png): the house at the palisade is a bay longer at the end.
- The whole view from the same standing point: [before](72-shots/01a-more-of-them-than-beds.png), [while they add to it](72-shots/01b-while-they-add-to-it.png), [done](72-shots/01c-the-house-as-it-stands-now.png).

## For the other threads

- Nothing new in the public names. No new action for a played person.
- `RealmWays.cs` changes by one line (above): a played person's walls come down in one more case.
- `godot/MainFolk.cs` has the new play-through part `PlayCrowded`.
- Comparison files for lands with nobody playing: `/tmp/w72.1.txt`, `/tmp/w72.4.txt`.
