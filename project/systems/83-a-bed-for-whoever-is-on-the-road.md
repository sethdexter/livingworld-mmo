# 83: a bed for whoever is on the road

**What was wrong.** A villager who drives to a far market stays three nights and asks for a bed each night. They could only ever buy one from an inn. Measured in four lands, years 4 to 12, they asked in vain on 34 to 65 nights in 100, mostly where there is an inn but it is full or too dear. On nearly every one of those nights (97 to 100 in 100) a household in the same village had a bed standing empty. A played person may knock there and sleep for coin (`Realm.Beds`); a villager could not. And the night without a bed cost them nothing, so nothing in the land knew it had happened.

**The rule. No new numbers.**
- The inn first, as before, for up to twice what a bed is worth there.
- Where the inn has none, a household of the market village with a bed to spare takes them in, for what it would ask of a stranger who plays: less the more it could do with the coin, and nothing doing where it is well off. The one that asks least has them. The village takes its market dues of it as of any sale. (`RealmKeep.cs` `SpareBed` is now the one rule for both; `RealmTravel.cs` `Lodge`.)
- Failing that they sleep under the cart, and the evening reckons it like a night on the floor (73): they mend to nine tenths of their strength and no further.
- An ask that found no bed at an inn still counts as asked in vain at the market, so whoever thinks of keeping an inn still sees the custom.

**What it does.** Four lands, to year 12: of every 10 nights away 3 to 5 are at an inn, 3 to 6 with a household and about 2 under the cart (before: a third to two thirds at an inn and the rest with no bed, unfelt).

24 lands, years 4 to 14, with and without:

| a land | without | with | lands up / down |
|---|---|---|---|
| people | 503 | 491 | 12 / 12 |
| innkeepers | 8.1 | 7.8 | 12 / 9 |
| nights sold at inns | 2,741 | 2,878 | 12 / 12 |
| price of an inn's bed, in days' pay | 0.142 | 0.144 | 12 / 12 |
| starved | 14.8 | 12.0 | 6 / 18 |
| strength of those away | 0.991 | 0.990 | 10 / 14 |

Inns lose nothing. Fewer starve in 18 of 24 lands; my reading is that the coin goes to the households that most need it (they ask least), but that is a guess, not measured.

**On screen.** The hourly frames sent a trader at a far market to "an inn" that was any house picked by their number. Now they go where they sleep: the door of the household that took them in, an innkeeper's house, or a spot by the cart on the market (`RealmFrames.cs` `Night`). Anybody who looks at them is told: "Has a bed for the night with Perrin Barrow's household, for 32 coins", "Has a bed at the inn" or "Sleeps under the cart: no bed to be had for what they can give".

**Lands with nobody playing change.** New references: seeds 1 and 4 (`/tmp/w83.1.txt`, `/tmp/w83.4.txt`).

**Tests.** New `Inns.WhoeverIsAwayAtAFarMarketSleepsAtTheInnOrWithAHouseholdThatHasABedToSpareOrUnderTheCart`: two lands, two years, every night of everybody away: the host is a roofed household of the market village and no innkeeper, nobody lets more beds than they have, a night under the cart never rests anybody past nine tenths, the land's three counts are what can be seen, and no coin is made or lost on any day.

The whole suite on it: 328 of 331 in 28 minutes. The three, all passing now run by themselves:
- `Inns.ABedAndAnEveningsCheer...` looked for a free bed on one day of one land, when every bed was let. It looks on for up to a month.
- `Ways.AWayMadeLongerIsReckonedAskedForToldAndAtLastCleared` took the first household whose way a wall makes longer. In the new history a neighbour gives ground up days later, the way is short again and nothing is ever pulled down. It now takes a way that stays longer (the same land run on by itself says).
- `Crowded.WhoeverHasNoBedIsNeverQuiteRested` said whoever has a bed at home wakes rested. Somebody away under the cart does not; it follows the new rule.

**One test of online play fails on the lands as they grow now, and it is not mine to change.** `SharedDealings.TwoGoAlongAgainstTrollsAndShareAndOneWhoLeftDoesNot` (both hoards) asks about the first troll camp of each of ten lands at year eight, and in all ten nobody will go against that first camp ("nobody will go at any price"). The other 34 tests on shared dealings and fights pass. It is the pick, not the villages: over 24 lands at year eight somebody will go against 56 of 132 camps without 83 (42 in 100) and 67 of 141 with it (48 in 100); only the first camp of a land came out worse (8 of 19 without, 3 of 20 with). Nothing in who can march or how strong they are touches a traveller's bed (`Able`, `Strength`). The test wants to try every camp of a land, as `Marches` does, instead of the first. Probe `/home/user/g83m`.

**Play-through.** `--road-only`, seed 2 (script `/home/user/roadshots.sh`, 4 minutes): Edda Thatcher of Thornlaw is trading at Wethermere, where the one inn has no bed free and asks 70. Perrin Barrow's household, five people in a house with six places, takes her in for 32 coins. At eight in the evening she is indoors at their door. Col Fenn of Wethermere, at Whitmoor with no coin at all, beds down by his cart.

![The house that took her in](83-shots/01-the-house-that-took-them-in.png)
![What her page says next morning at her stall](83-shots/02-what-their-page-says.png)
![Under the cart](83-shots/03-under-the-cart.png)

**For the online thread.** New public names: `Journey.BedDay`, `Journey.Host`, `Journey.BedCost`; `Realm.NightsAtAnInn`, `NightsWithAHousehold`, `NightsUnderTheCart`. `Realm.Beds(who, place)` now leaves out a bed a villager off the road has tonight.

**Still open (in BUGS.md).**
- The one away still counts for a bed at home, so a crowded household does not gain one while they are gone.
- A carter with no coin sleeps under the cart however many beds stand empty; nobody takes them in for work or on trust.
- A household's bed is cheaper than the inn's (it asks under the inn's price), and travellers still go to the inn first. Whether they should go for the cheaper bed is a choice; this way inns keep their custom.
- Nights on the road between villages are as before (a waystation or under the cart, unfelt).
- The host's house is not shown with a guest in it; the traveller is only sent to its door and indoors.
