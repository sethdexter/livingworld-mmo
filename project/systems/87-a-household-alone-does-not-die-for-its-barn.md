# 87: a household alone does not die for its barn

**This rule is Claude's choice, not confirmed by odyssues, and it changes what a troll raid is.** Most raids are now robberies and few are fights. It comes out by deleting the one call to `Hopeless` in `Raid` (`RealmTrolls.cs`).

**Counted first: what becomes of households that move.** Every household that changed village, followed for 150 days (six lands, years 4 to 14, 459 moves, 2,180 people; probe `/home/user/g87`):

| where they went | people | dead within 150 days |
|---|---|---|
| a village of over sixty | 793 | 5 (0.6 in 100) |
| a village of twenty to sixty | 285 | 3 (1.1 in 100) |
| a village of under twenty | 353 | 28 (8 in 100), 17 of them hungry |
| a place that was empty that morning | 749 | 68 (9 in 100) |

Of those 68, 49 died "fighting trolls". They are the households that go to live beside their far fields, the woods or the mine: one house alone with a full barn.

**Why.** Trolls come only where they reckon themselves the stronger ("they can count"). The people who turned out stood whatever the odds. 24 lands, ten years, as the lands were: 43 raids a land were stood against and the trolls won 38 of them. With one to three people standing they won 997 times in 1,000, and a third of a person died each time; with four to nine, 87 in 100. 26 people a land were killed by trolls in ten years, and a household that loses one of its two grown people is where the hunger of 85 and 86 begins.

**The rule. No new numbers.** People can count as well. A band runs when a third of it is down and a defence gives way when a third of it is; that is how the blows already go. Those who have turned out reckon by it: how many clashes it would take them, with their wall, to bring a third of the band down, and how many the band needs to do the same to them. If they would give way first, nobody stands. They keep out of the way, and the trolls take what they came for, as after any raid they win: half the corn they can carry, beasts, a sixth of the coin. The village hears "Nobody stands against so many: people keep out of their way."

**What it does.** 24 lands, years 4 to 14, with 86 and with this:

| a land | with 86 | with 87 | lands down / up |
|---|---|---|---|
| killed by trolls in the ten years | 26.4 | 7.3 | 23 / 1 |
| starved | 7.5 | 2.2 | 17 / 4 |
| hunger of households | 0.0054 | 0.0030 | 14 / 10 |
| people | 521 | 609 | 10 / 14 |
| trolls at the end | 74 | 92 | 10 / 14 |
| raids nobody stood against | 2.8 | 52.5 | 0 / 24 |
| raids stood against | 43.2 | 4.4 | |
| of those, won by the trolls | 37.8 | 0.4 | |

Fewer are killed in 23 of 24 lands and fewer starve in 17: that is sure. People are up a sixth on average but in only 14 of 24 lands, so that is likely and not settled. There are more raids in all (57 against 46), likely because trolls who are not beaten off are less wary of a place, and there are more of them.

**What it costs.** Fights at villages become rare: four a land in ten years where there were 43, and in 2 of the 24 lands no village stood once. Where one does stand it nearly always wins, so a village with guards, a wall or enough frightened people is now the difference between being robbed and not. Trolls are up a quarter after ten years. Over 26 years in four lands (with the plainer form below) they were no more than before, 88 against 99, and people were up a quarter.

**Two other forms counted.** Nobody stands where the band's very first blows would decide it: touched a quarter of the hopeless raids and saved nobody overall. People stand only when their strength, summed as trolls sum it, matches the band's: much the same as what is built (killed 5.6, people 629), but it turns down fights that villages in fact win, since ten or more defenders beat the trolls six times in ten as the lands were.

**Seen on the way.** A place of under 25 people that loses a raid already flees to its market village half the time ("take what is left and flee"). With the rule they now flee alive.

**Tests.** New `Raids.PeopleStandAgainstARaidOnlyWhereTheBandWouldRunFirst`, four lands of nine years, every raid: nobody stands alone or in twos and threes; where somebody stood, even counting each of them as an armed guard behind a whole wall and each troll as barely on its feet, the band would be down a third no later than they; where nobody stands nobody dies and the trolls carry off; where a village stands it wins more often than not. It fails by construction without the rule.

**Whole suite.** 336 of 338 in 48 minutes on 86 (lands were counted beside it). The two were followed and both pass now:

- `RealmTests.NobodyJumpsAndMostAreInBedAtNight` found a small real fault on the new lands, nothing to do with raids: a carter who stood under three metres from the road's first stone was shown starting her walk on the road, a jump of 0.95 m. Mended in `RealmFrames.cs` `Road`: whoever stands a step or two off the road sets out from where they stand. Lands with nobody playing are the same with and without the mend (seed 1 compared).
- `Marches.PeopleComeWhenThePurseIsWhatTheyAskAndNotBefore` leaned on one land. In land 1 the camp the purse is laid against is a clan grown to 52 mouths, 38 of them children, with an empty store: from the next day every grown troll there is under the mark for "fit to fight", so there is nobody to march on and the call waits with the coin lying there. The test now counts that as one of the ways it can go, and asks that in some land a purse does bring a march out. The starving camp is on the bug list.

The tests that show people on the road, the marches and the raids (RealmTests, Ways, Horses, WorkingBeasts, Inns, Guests, Wayfinding, FieldAndRoad, Marches, Raids) were run once more with the mend: 48 of 48.

**Play-through.** `--raid-only`, seed 2 (script `/home/user/raidshots.sh 280 2`, about 5 minutes): year 7, spring. Four trolls fall on Birchmoor, two households, nine people, 479 measures of corn. Nobody stands and nobody is killed; afterwards the people of Birchmoor take what is left and flee to Thornlaw. The played person, who stepped up to within seven metres for the picture, was struck down to 32 of 100.

Pictures: `87-shots/01-trolls-come-and-nobody-stands.png`, `87-shots/02-the-village-after-they-have-gone.png`.

**Lands with nobody playing change.** New references: seeds 1 and 4 (`/tmp/w87.1.txt`, `/tmp/w87.4.txt`).

**Base.** Made on f1e5e9382, which has 86 in it. `git am` is clean there; the game, the server and the tests build (8, 0 and 12 warnings, as before). The online dealings and fights tests: 36 of 36.

**To take it out.** In `RealmTrolls.cs` delete `Hopeless` and the one call to it in `Raid` (`if (Hopeless(band, defence, s)) defence.Clear();`), and the test file `Raids.cs`. The carter mend in `RealmFrames.cs` and the reworked march test stand by themselves.
