# 88: a troll clan that outgrows its valley

**These two rules are Claude's choice, not confirmed by odyssues.** They change how troll clans live and die, not what they do to villages. Each comes out by itself (see the end).

**Why.** The suite for 87 showed a clan of 52 mouths, 38 of them children, with an empty store: every grown troll too weak to raid, and nobody could march on them either. So the clans were counted.

**Counted first: how a clan fares for food.** Twelve lands, years 4 to 14, every clan every day (probe `/home/user/g88`), and every clan of two lands followed through the years (probe `/home/user/g88s`). It was the same before 87 as after it.

The story is the same each time. Land 5, the clan Grukh:

| year | mouths | grown | store, days a mouth | strength |
|---|---|---|---|---|
| 3 | 27 | 21 | 60 | whole |
| 5 | 47 | 20 | 46 | whole |
| 6 | 57 | 20 | 23 | whole |
| 6.7 | 63 | 20 | 0 | 0.94 |
| 7.3 | 33 (31 had left for a camp of their own, as hungry) | 12 | 0 | 0.14, none fit |
| 7.7 | 6 | 2 | 1 | 0.30 |

About twenty grown trolls with a full store whelp for as long as any store is left. No whelp is old enough to forage within those years, and one forager brings in what two and a half mouths eat at best. So the store is lived down over a year or two. The day it is empty every troll alike lost strength, however little the pot was short. Within three weeks no grown troll was fit, so nobody raided and the clan died almost to the last: 65 to 6, 48 to 3, 49 to none. The half that left took its share of an empty store and died as well. Grukh starved sitting on 45,000 coin.

Over twelve lands: 100 trolls a land starve in ten years (65 to 138), three in four of them young. It is nearly their only way to die (113 deaths a land in all).

**The two rules.**

1. *A clan that is living its store down does not whelp.* Once a month a clan takes stock. If it has less food a mouth than a month before, no whelp is born until it has as much again. A clan at its full store, or one that a raid has filled, whelps as before. (`RealmTrolls.cs` `StepClan`, fields `Clan.Kept` and `Clan.Thrives`, the second public.)
2. *When the pot is short, those who bring the food in eat first.* The warriors, then the other grown, then the young from the eldest down. Who goes without loses strength as before; who eats keeps it. So a clan that has outgrown what it brings in loses its youngest, and those who could mend it by raiding, foraging or leaving stay on their feet. (`RealmTrolls.cs` `GoShort`.)

No new numbers: the same meal, the same loss of strength a day, the same death at none.

**Counted with them.** Twelve lands, years 4 to 14, the lands as they are (87) against the first rule alone and both:

| a land | as they are | whelping rule alone | both |
|---|---|---|---|
| trolls starved in ten years | 99.8 | 66.4 | 25.6 (fewer in 12 of 12) |
| of those, young | 74.9 | 46.3 | 25.4 |
| troll deaths in all | 112.8 | 83.8 | 44.6 |
| clan-days with grown trolls and none fit | 241 | 125 | 0 |
| the biggest clan | 68.9 | 56.8 | 59.5 |
| trolls at the end | 101.9 | 72.5 | 90.7 |
| raids on villages | 62.6 | 58.9 | 58.8 |
| people killed by trolls | 6.8 | 8.2 | 6.7 |
| people starved | 1.9 | 3.2 | 2.1 |
| hunger | 0.0029 | 0.0029 | 0.0028 |
| people at the end | 605 | 679 | 712 (more in 9 of 12) |

Sure: far fewer trolls starve, no clan lies down together any more, and those who do starve are the young. For the villages nothing is worse by these twelve lands: as many raids, as many killed, as much hunger. People are up in 9 of 12 lands, which is likely chance and not claimed. The whelping rule alone was not enough, so both are in.

**What it does not mend.** Clans still grow to about sixty mouths, since a full store and a good raid both let them whelp. A hungry clan still cannot buy corn to speak of with its hoard. A camp where no troll is fit can still not be marched on (it no longer happened in these twelve lands). These are on the bug list.

**To see it.** A troll looked at from within fourteen metres says so on its page: "Thin: the pot is short at the camp, and the youngest eat last", or for a grown one "The pot is short at the camp. Those who bring the food in eat first" (`RealmFrames.cs` `Describe`).

**Tests.** New `Clans.AClanThatOutgrowsWhatItBringsInGoesShortFromTheYoungestUpAndDoesNotLieDownTogether`, lands 5, 7 and 11, years 4 to 14, every clan every day: never a grown troll goes short while a young one eats, nor a young one while a younger eats; no whelp is born to a clan that has less a mouth than a month before; no clan with six or more grown has none fit; whelps are still born and the pot does run short; of those who starve at least nine in ten are young.

**Whole suite.** 338 of 339 in 49 minutes on 87. The one was followed and passes now: `Ways.AHouseholdShutInPullsItDownAndIsOwedForIt` leaned on one land. It walls a household in and expects the wall to come down the same day. In the new land 1 it picked the Crane family of Birchcrag, whose way had opened again overnight and was 2.5 m longer, which is no walling in, so nothing was pulled down. Its helper `Holds` now takes only a household that is still shut in the day after, or has pulled the wall down. All three tests of `Ways` pass.

**Play-through.** `--clan-only`, seed 2 (script `/home/user/clanshots.sh 900 2`, about 4 minutes): year 12, summer. The store at Morg's camp, 2,744 m from Salford, is empty: 43 mouths, all 12 grown fit, 10 of the 31 young grown thin. Bruni, a troll child of five, strength 70 of 100: "Thin: the pot is short at the camp, and the youngest eat last". Torva, a forager of 53, whole: "The pot is short at the camp. Those who bring the food in eat first". Sixty days on all 43 are alive and none is thin. Since year five 45 whelps were born in that land, none to a clan with less a mouth than a month before. A young troll makes for its hut when a stranger comes and its page shuts when it is in, so that picture is taken at once.

Pictures: `88-shots/01-a-thin-young-troll-at-a-hungry-camp.png`, `88-shots/02-a-grown-troll-of-the-same-camp.png`.

**Lands with nobody playing change.** New references: seeds 1 and 4 (`/tmp/w88.1.txt`, `/tmp/w88.4.txt`).

**Base.** Made on 83ab071aa (87 in). `git am` is clean on the bundle's head 2d7c3b0 (the trade box in); the game, the server and the tests build there (8, 0 and 12 warnings, as before). The online dealings and fights tests: 38 of 38.

**To take it out.** The whelping rule: delete `clan.Thrives &&` in the line that calls `Whelp` in `StepClan`. Who eats first: in `StepClan` make every troll lose strength when the clan starves, as it was (`starving ? -0.02 : 0.015`), and delete `GoShort`. The test file `Clans.cs` goes with either.
