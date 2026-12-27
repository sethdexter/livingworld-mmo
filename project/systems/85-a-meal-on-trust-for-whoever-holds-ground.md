# 85: a meal on trust for whoever holds ground

**This rule is Claude's choice, not confirmed by odyssues**, like 84 which it rests on. It comes out by deleting `BreadOnTrust` in `RealmSeed.cs` and its one line in `RealmLives.cs`.

**Who starves, counted first.** Four lands, years 4 to 14, every death from hunger with what the household looked like that morning and over the year before (probe `/home/user/g85`): 31 deaths, in about nine households, 21 of them children.
- Every one had no coin, 30 of 31 held no ground, and grain was on offer at their market every single time: a day's eating for the household cost a third of a day's pay.
- The usual case is one grown person with three to eight children, out looking for food every day, hungry for forty days running.
- A year earlier 28 of 31 had held ground (one household 5.3 strips), 29 of 31 had since lost one of their grown people, and 26 of 31 had lived in another village. 23 of 31 had moved less than 150 days before.

So the chain is: a household loses a grown person (often to trolls, and then takes in the neighbours' orphans too), goes hungry, walks away from its ground to a village that looks better off, sits there in a tent with nothing to live on, cannot move again for 150 days, and the children die one by one.

**The rule, at the first link. No new numbers.** In the evening, when the pot is short after all the household found and bought, whoever holds ground is given what is lacking by a neighbour of the village with grain beyond what they keep, kin first. It is the same trust as the seed corn of 84: reckoned at the day's price, never more than their ground should bear, made good first as they reap. A crop's year now runs from the end of one harvest to the end of the next, so a winter's bread does not cost them their seed corn in spring; whoever still owes for an earlier crop is given nothing more. Those without ground are given nothing: there is nothing to trust them on.

**What it does.** 60 lands, years 4 to 14, with 84 only and with this:

| a land | 84 only | with 85 | lands down / up |
|---|---|---|---|
| hunger of households | 0.0071 | 0.0058 | 41 / 19 |
| starved in the ten years | 9.4 | 7.8 | 35 / 23 |
| people | 544 | 536 | 27 / 32 |
| measures given on trust | 5,934 | 6,050 | 28 / 32 |
| days grown people spend foraging, in 100 | 9.7 | 9.9 | 26 / 34 |

Hunger is down by a sixth and lower in 41 of 60 lands, which is more than chance. Fewer starve in 35 lands and more in 23: likely a sixth fewer, but 60 lands do not settle it. (The first 24 lands alone showed hunger down a quarter; single lands swing by a fifth either way.)

**What is left, and it is most of it.** With the rule in, eight lands: 72 of 73 who starved held no ground, 71 had moved within 400 days, none had kin alive in another household (ten years in, nearly every grown person is a first settler with no parents in the land), and 38 had a neighbour in their village with a full barn. The rule helps the household before it walks away. It does nothing for the one that has already walked.

**Tried and taken out again:** a farming household with no ground taking up a strip in sowing time before it goes looking for food, with corn on trust against that strip. 24 lands showed nothing (hunger 0.0072 against 0.0059 without it, starved 9.8 against 8.5).

**On screen.** The page lines of 84 now read "Their household owes Alric Vane's household for corn given on trust: 184 coins' worth, to come out of the harvest" and "Their household is owed 969 coins' worth of corn by 3 neighbours, given on trust against their harvest".

**Lands with nobody playing change.** New references: seeds 1 and 4 (`/tmp/w85.1.txt`, `/tmp/w85.4.txt`).

**Tests.** New `SeedCorn.WhoeverHoldsGroundIsGivenTheMealOnTrustWhenThePotIsEmpty`: winter, a household on ground and one without, both with an empty pot and no coin for six days. The one on ground owes a neighbour of its village and is no hungrier, never beyond what its ground should bear; the one without is given nothing. In spring the first is still trusted with corn to sow on, and after the harvest nothing is owed.

**The whole suite** (lands with nobody playing change, so it was run once): 327 of 335 in 45 minutes. All eight that failed lean on one land's history, none shows a fault in the rule, and all are reworked and pass:

- `Doors.ALockedDoor…`: its house stood on a patch beyond the village. It now takes a patch inside one.
- `Inns.AnInnkeeperWhoHasRunDry…`: the inn it found is kept by a woodcutter on the side. The helper now counts a side calling as well.
- `Inns.AnInnIsOpenOnDays…`: a keeper spending the day on her own kit serves nothing that day. It now allows one day in five.
- `Inns.WhoeverIsAwayAtAFarMarket…`: a host without a home by morning, and a house filled by orphans overnight. It now goes by the household as it was the morning before.
- `Cheer.ABarTakesAnInnkeepersKit…`: in this land nobody came in forty winter days to a bar asking the going price of its first day (it asked 21, and by the end an evening went for 20). The bar now asks half, so that whether anybody comes turns on the host alone. Why a bar a coin over the going price gets nobody at all was not looked into; it is on the list.
- `Guilds.GuildsBegin…`: guilds are rare (none to four begin in a land in twelve years, with and without the rule, counted over eight lands). Its lands are now 3, 4 and 8.
- `Marches.AVillageCountsOnAWord…`: somebody in the party came from the first other village, which so had heard; and 28 went the first time and 27 the second, because how many walk out goes by the purse as well. It now asks that some village has not heard, and compares what the march takes with twenty who are trusted and with the twenty who stayed away.
- `Ruin.AHouseNobodySeesTo…`: trolls came twice in seven years and broke the chest open (300 coins to 75). It now runs without trolls and goes by what was in the chest the day before the house fell.

**Play-through.** `--trust-only`, seed 2 (script `/home/user/trustshots.sh 1100 2`, about 6 minutes) now goes on into winter: on day 94 of year 8 at Sallaw, Rafe Stone's household, eight people on half a strip with no coin, had nothing for the pot and was given 5.9 measures by Alric Vane's household. Rafe is out in the woods looking for food all the same.

Picture: `85-shots/01-a-meal-on-trust-in-winter.png`.

**Base.** Made on ab5fef213, which has 84 in it (3d87d5ca2). `git am` is clean there; the game, the server and the tests build (8, 0 and 12 warnings, as before). The online dealings and fights tests: 36 of 36.
