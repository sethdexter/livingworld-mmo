# 84: corn on trust in spring

**This rule is Claude's choice, not confirmed by odyssues.** It comes out by deleting `RealmSeed.cs`, `SeedCorn.cs`, three lines in `RealmWork.cs`, two in `RealmFrames.cs` and `PlayTrust` in `godot/MainFolk.cs`.

**What was measured first** (four lands, years 8 to 16; nothing was changed for the first two).
- Nights on the road between villages: wayside inns come up by themselves (1 to 7 a land), and by year 20 six to eight road nights in ten are near one. No fault.
- The sick and healers: healing is on offer on 15 to 46 market-days in 100 and a twentieth of it sells, but only 3 to 11 people a land die sick in ten years. Left alone.
- Food: 400 to 800 measures of grain lie unsold at a market every evening while as many asks again go unmet. The asks are households with no coin. (`Market.Unmet` counts them like any buyer.)
- Coin: 30 to 48 households in 100 hold under one day's pay; the richest tenth hold 55 to 83 in 100 of all household coin.
- Who the coinless are: one household in seven has had no coin for over a month. Its grown people forage on 47 days in 100 (others 5 to 7) and it holds 0.6 to 0.7 strips (others 1.6 to 1.8). Of farming households a quarter hold no ground and a quarter under three quarters of a strip. Those start spring with 10 to 60 measures of grain and only half have the seed for the little they hold, while households on over a strip and a half start spring with 800 to 980 measures.

So the poor farmer's trouble in spring is corn, and the corn is lying in the next barn. Nothing in the land let one household give another anything except for coin on the day.

**The rule. No new numbers, and no coin in it.**
- In sowing time a household with ground still unsown and under about a day's food in the house (all its grown people would be out looking for food) asks for what it will eat until its ground is sown by its own hands. A household that comes to the plough without the seed for the strip asks for the seed. (`RealmSeed.cs` `CornToSowOn`, `SeedOnTrust`.)
- A neighbour of the same village gives it who has grain beyond what they keep to eat and to sow themselves (`Keep`, as when they sell): kin first, then whoever has most lying.
- It is reckoned as if sold at the day's price, and nobody is trusted with more than their ground should bear in an ordinary year.
- As the corn is reaped the giver has their part first, worth for worth at the price of that day (`MakeGoodSeed`).
- Whoever still owes for an earlier year is given nothing more until that is made good.
- What is owed dies with either household.

**What it does.** 24 lands, years 4 to 14, with and without:

| a land | without | with | lands up / down |
|---|---|---|---|
| ground held by households, strips | 169 | 191 | 17 / 7 |
| farming households on under three quarters of a strip, in 100 | 41 | 35 | 5 / 16 |
| the middle farming household's ground, strips | 1.20 | 1.49 | 16 / 8 |
| days grown people spend foraging, in 100 | 11.3 | 10.2 | 8 / 16 |
| people | 491 | 503 | 15 / 9 |
| starved in the ten years | 10.2 | 10.5 | 10 / 14 |
| hunger of households | 0.0075 | 0.0079 | 12 / 12 |
| households under a day's pay in coin, in 100 | 37.3 | 36.5 | 12 / 12 |
| price of grain over its worth | 0.73 | 0.78 | 12 / 12 |
| measures given on trust | none | 5,477 | |
| measures given back | none | 5,133 | |

**It does not cure hunger.** More ground comes under the plough and fewer farmers are stuck on a scrap, but as many starve and households are as hungry as before. A trial by hand beforehand (a lump of corn handed out in spring) had hunger down by a fifth to a third; the rule as built, where only what the ground should bear is trusted and the giver is first at harvest, does not show that. I left it in because it is how a village would deal with the measured fault and it is easy to take out; say if it should go.

**On screen.** Anybody who looks at them is told: "Their household owes Tam Brook's household for corn given on trust in spring: 328 coins' worth, to come out of the harvest", and of the giver: "Their household is owed 352 coins' worth of corn by 2 neighbours, given on trust in spring". `Realm.SeedDebts`, `SeedOwedBy`, `SeedOwedTo`, `SeedLent`, `SeedMadeGood` are there for a page.

**Lands with nobody playing change.** New references: seeds 1 and 4 (`/tmp/w84.1.txt`, `/tmp/w84.4.txt`).

**Tests.** New file `SeedCorn.cs`, three tests:
- one household with ground and nothing in the house on the first day of spring is given corn that day by a household of its own village, at the day's price; its people are at the plough and not in the woods; both pages say so; it never owes more than its ground should bear; nine tenths of its ground is sown by summer; a land kept and opened again remembers who owes whom; by winter it is made good, and no coin was made or lost;
- the same household, with its corn failed and nothing reaped, still owes next spring and is given nothing more;
- two lands over seven years: over 500 measures given, over seven tenths come back, nobody owes themselves or a household that is gone.

The whole suite on it: 329 of 334 in 34 minutes. All five leaned on one land's history and none showed a fault in the rules; all pass now, run by themselves:
- `Marches.AMarchThatThoseWhoSaidTheyWouldComeStayAway...` took any fight a marcher was in for a blow at the camp. In the new history trolls fall on Dunton, the home of one of the four, the day before the march. It now looks only at fights at the camp.
- `TrollsOfTheRealm.AFightIsSeenFromTheMarchToTheFallen` waited 260 days after the first strike in one land for the trolls to come back. It looks at up to four lands.
- `EmptyHouses.ARuinNobodyBuildsUp...` said less of a ruin means somebody has timber. A ruin comes down from the top, stone first, so a household's day at it can bring down only pieces with no planks in them.
- `EmptyHouses.SomebodyPlayedTakesOldTimber...` said there is no ruin where the one taken apart stood; another house beside it had fallen in the meantime.
- `EmptyHouses.AHouseholdWithoutARoofTakesAFinishedHouse...` counted only houses empty in the morning. A household's last three people died fighting trolls and a roofless household moved into their house the same evening.

**Play-through.** `--trust-only`, seed 2 (script `/home/user/trustshots.sh 900 2`, about 5 minutes): spring of year 8 at Marley. Quill and Edric Dyer's household, six people on a third of a strip with no coin, is given 30 measures by Tam Brook's household, which has 925 in the barn. Edric is at the plough on day 2. By day 62 the corn is made good and they have 15 measures in the house. That year in that land 430 measures were given and 294 given back (fewer measures make the same worth where grain is dearer at harvest; that this is why here is a guess, not looked into), and one household still owed as winter ended.

Pictures: `84-shots/01-sowing-on-trust.png`, `02-the-neighbour-who-gave-it.png`, `03-made-good-at-harvest.png`.
