# 86: a household that cannot feed its children puts them out to a neighbour

**The direction was picked by the coordinator while odyssues was away, not by odyssues** ("a neighbour takes them in", 26 Dec, 04:07 UK). The form it took is Claude's choice from what the counts showed. It comes out by deleting `RealmService.cs` and `Service.cs`, the three fields on `Soul`, two lines in `RealmLives.cs`, one in `RealmFrames.cs` and `PlayService` in `godot/MainFolk.cs`.

**Counted first: three forms that were not built.**
- The whole household goes into service the first evening it is hungry enough to think of leaving, wherever a neighbour has grain for all. 14 lands: starved 9.4 to 5.0, but 23 households (123 people) a land taken in, and the richest farms grew to households of 24 on average and up to 41. A fifth of everybody in service is no village.
- The same, but only once somebody in the household is brought low by hunger (health under 0.3). 24 lands: two households a land, no gain. They walk away before anybody is that low.
- A host that takes one more than it has places to sleep. 60 lands: 73 put out a land, households up to 18, hunger down a third, and no fewer deaths than the form below. Left out.

**The rule. No new numbers.** A household that holds no ground, has a short pot this evening after all it found and bought, and is hungry by the leaving rule's own mark, puts one child out: the eldest, who is soonest a pair of hands. The child goes to a household of the same village that farms, lives under its own roof with a place to sleep free (two to a bed, as everywhere), and has grain beyond what it keeps till harvest for itself and one more. Kin first, then whoever has most lying. One an evening, for as long as the pot stays short, so the need itself says how many go: in the test's household one child of two went, and in forty more days with the larder emptied every morning nobody else had to.
The child is of that household from then on, eats from its pot, and at fourteen works its ground.
While a neighbour would still take one of theirs in, a hungry household does not walk away from the village (one line in the leaving rule). When no child is left at home and it is no better, the grown go into service together where there is room for all of them, with what they had.

**What it does.** 60 lands, years 4 to 14, with 85 and with this:

| a land | with 85 | with 86 | lands down / up |
|---|---|---|---|
| hunger of households | 0.0058 | 0.0044 | 52 / 8 |
| starved in the ten years | 7.8 | 5.9 | 33 / 26 |
| people | 536 | 565 | 28 / 32 |
| days grown people spend foraging, in 100 | 9.9 | 9.0 | 42 / 18 |
| farming households | 52.8 | 57.2 | 20 / 39 |
| put out to a neighbour in the ten years | 0 | 49 (up to 83) | |
| households that ended in service | 0 | 1.1 (up to 4) | |
| biggest household | | 9.8 (never over 12) | |

Hunger is down a quarter and lower in 52 of 60 lands: that is sure. A quarter fewer starve on average, but in 26 lands more did than without the rule, so that is likely and not settled. People are up 29 a land, which is within what lands swing by.

**What is left.** Four lands with the rule in, 28 who starved: 23 lived in a village of under twenty people, 24 had no neighbour who could keep them a season, 26 had lived elsewhere within 400 days, 17 had moved less than 150 days before. They are still the households that walked away from their ground while they held it (the rule only speaks to those without ground) to a small new village where nobody has anything to spare, and cannot move again for 150 days. That is the moving rule's doing and wants its own piece: a hungry household goes where the land is, not where the food is.

**On screen.** The child's page: "Has lived with Edric Reed's household for 2 days: their own, the Underhill family, could not feed them". The village hears: "The Underhill family of Whitmoor cannot feed their own: Maud Miller, 12, goes to live with the Reed family."

**For whoever reads the code.** `Realm.PutOut` (people who went), `Realm.TakenIn` (households that ended that way), `Soul.Service` (the household that took them in; they are in service while it is still their household), `Soul.ServiceFrom`, `Soul.ServiceDay`. Saved with the land like every field.

**Tests.** New `Service.AHouseholdWithoutGroundThatCannotFeedItsChildrenPutsThemOutOneAnEvening` (winter, a village with farms that have places free; the household is emptied each morning; the first evening the pot is short the eldest goes and nobody else, to a farm of the village with a place to sleep; never two in an evening, never a younger one before the eldest at home; the household does not leave the village while a place is free; the page and the telling) and `Service.AHouseholdOnGroundKeepsItsChildrenHoweverHungry`. The first fails by construction without the rule. The grown going into service together is not reached in the test's land.

**The whole suite** (lands with nobody playing change, so it was run once): 337 of 337 in 37 minutes. No older test had to be reworked.

**Play-through.** `--service-only`, seed 2 (script `/home/user/serviceshots.sh 292 2`, about 5 minutes): winter of year 7 at Whitmoor. The Underhill family, four people in a tent with no ground and no coin, put Maud Miller, 12, out to Edric Reed's household: six people, six places to sleep, 1,484 measures of corn, and its other head an Underhill by birth, so kin. In two years two children were put out in that land.

Pictures: `86-shots/01-a-child-put-out-to-a-neighbour.png`, `86-shots/02-the-household-that-took-them-in.png`, `86-shots/03-the-household-they-came-from.png`.

**Lands with nobody playing change.** New references: seeds 1 and 4 (`/tmp/w86.1.txt`, `/tmp/w86.4.txt`).

**Base.** Made on 58f2814eb, which has 85 in it. `git am` is clean there; the game, the server and the tests build (8, 0 and 12 warnings, as before). The online dealings and fights tests: 36 of 36.
