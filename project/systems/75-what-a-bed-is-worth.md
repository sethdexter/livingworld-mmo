# 75: a bed that goes for next to nothing

Left open by 74, and on the bug list since 69 from the other side ("cheer goes for 1 coin").

## What I measured first

Four lands, years 6 to 20, every market with an innkeeper, every day (on 74):

- A market is in one of two states and hardly ever between. Either a bed goes for a quarter to three quarters of a day's pay and an evening's cheer for next to nothing. Or cheer has a price and a bed goes for 1 or 2 coins.
- One of the four lands has beds under a fiftieth of a day's pay on 45% of its market-days, the others on 0 to 8%. Over 24 lands it is 35%.
- A market can sit in one state for years and then tip into the other.

## The cause

An innkeeper's day makes both: 24 evenings of cheer and 6 nights' beds. A market reckons what a thing is worth from the day that goes into it. Where one day makes two things, it gave each a share of the day **in proportion to its own price** (`Market.Appraise` in `Settlers.cs`).

Keepers will not go far under a thing's worth, and buyers will not go far over it. So when beds were the dearer of the two, they were reckoned to carry nearly the whole day and cheer to be worth nothing, and everybody went by that. When cheer was the dearer, the other way round. Each state held itself up.

## What changed

- What is served in one day's keeping is no longer reckoned from its own price. A bed and an evening's cheer each carry **an equal part of the keeper's day**: half the day over six beds, half over twenty-four evenings. The ale goes to the cheer, since a bed takes none (74).
- That makes a bed worth about a tenth of a day's pay, everywhere, and an evening's cheer about a fortieth of a day's pay and the ale in it. What either goes for still moves with how many want it and how many offer it.
- `Realm.GoesFor`, the price a played person's let bed starts at, is now what beds have lately gone for at that market, as its description always said, and never more than a bed's worth. It was the reckoned worth alone. Where a village has more inns than guests, beds go for well under their worth, and a played person who starts at the worth gets nobody. Where no bed has been let for long, the last price can be an old one that no traveller gives any more; there the worth holds.

Things made two to a day that are goods (wool and cheese, meat and hide and tallow, herbs and greens) are reckoned as before. I did not measure those.

The equal halves are my choice. Nothing in the land says how a keeper's day divides, and the old rule's own note says that of two things from one day's work neither has a cost of its own. One line to change if you see it differently.

## Numbers

24 lands, years 4 to 14, with and without:

| | 74 | with 75 |
|---|---|---|
| Market-days with a bed under a fiftieth of a day's pay | 35% | 0.4% |
| Lands where that is fewer | | 24 of 24 |
| What a bed goes for, in days' pay | 0.18 | 0.13 |
| What an evening's cheer goes for, in days' pay | 0.07 | 0.07 |
| Nights sold in ten years, a market | 1,043 | 948 |
| Evenings of cheer sold | 1,159 | 1,299 |
| Innkeepers in a land | 8.9 | 7.8 |
| People at year 14, a land | 503 | 526 |

Nights sold, innkeepers and people are within chance. Cheer sold is up in 17 of 24 lands.

A keeper takes less from beds than in the markets where beds carried everything, and more from cheer. In the four lands looked at longest, the two with the most innkeepers went from 28 each to 10 and 11 by year 20.

**Lands with nobody playing change.**

## Left open

- A village with more inns than guests (Ravenbrook in the land of seed 3: six innkeeper households, under two nights sold a day) has beds at a quarter of their worth for years. Keepers there do give it up, slowly.
- Half of the travellers who ask still find no bed in young lands (74).

## Tests

- New: `Inns.ABedAndAnEveningsCheerAreEachWorthTheirPartOfTheKeepersDayWhateverEitherGoesFor`: with beds given away for a month at every market, then cheer, each is still reckoned at its part of the keeper's day; two months on, keepers ask a fair part of it again. Fails on the build without the change (a bed reckoned at 120 with 326 a day's pay).
- The whole suite once: 320 of 322 in 32 minutes.
  - `WorkingBeasts.WithoutOxenLessIsSown` (seed 5) leaned on its land: with few oxen in it, taking them away cost 7% of all that is sown, and the test wanted 10%. It now counts the strips of the households that had oxen. Passes.
  - `TrollsOfTheRealm.EveryDoorInsideAWallCanBeReachedThroughAGate` **still fails, and is right to.** It found a fault that has nothing to do with beds and that this land's history brought out: Undermoor's only gate stands at a slant to the walking grid, the wall's posts on either side leave a gap one square wide, no way through it is found, and anybody going in or out is sent in a straight line through the wall. Not touched here. It is my next piece (76).
- The 18 tests on let beds, cheer and inns pass on the final code (`GoesFor` was changed once more after the suite ran; it only sets the price a played person's let bed starts at).

## Played through

`--inn-only` in the land of seed 3, where it failed with 74. It took three changes to the play-through itself (`godot/MainFolk.cs`), each a thing a played person would run into:

- With the starting price at the reckoned worth, nobody came at Ravenbrook: six inns there, and beds go for a quarter of their worth. With the starting price at what beds go for (the change to `GoesFor` above), two travellers came at 22 a night.
- The check with a hired host wanted a guest within the eleven days the played person's purse pays for. A friend with a purse now stands the host's pay for up to sixty days.
- It still got no guest in sixty days there, half of them winter. So the played person now opens the inn where travellers ask for a bed and find none, as somebody living by it would, not in the biggest market village.

With that every check passes: three beds in a hut at Oakmoor (17 people), two let at 68 a night, two travellers within three days, 204 coins in the box, a host for 135 a day and two more guests while away. Pictures in `75-shots/`.

In the land of seed 1 every check passes too: Salbeck (72 people), two beds at 38 a night, two travellers within two days, a host for 61 a day.

## For the other threads

- New public name: `Livelihood.Bare` (what of the things a trade makes takes none of what the day uses up).
- `Realm.GoesFor(Settlement)` answers with the going price or the worth, whichever is less. In godot only `MainFolk.cs` (my play-through); nothing on screen changes but the number a let bed starts at.
- Comparison files for lands with nobody playing: `/tmp/w75.1.txt`, `/tmp/w75.4.txt`.
