# 74: beds at inns that nobody takes

From the bug list (70): beds were asked for five to seven times as often as taken.

## What I measured first

Four lands, years 8 to 20, every time a household on the road asked for a bed at a market:

- 8 to 15 asked a day in a land.
- 56 to 72% of the time there was **no bed on offer at that market at all**.
- 17 to 28% of the time the cheapest bed asked more than twice its worth, which is all a traveller gives.
- 10 to 14% got one. Only 1 or 2% were short of the coin.
- And yet the beds stood there. At Ravenbrook nearly five innkeeper households had 35 beds to let between them and put one night a day on offer. In a whole land, 2 to 4 nights a day were on offer.

So it was not the price, as the bug list guessed. It was that the beds never came on offer.

## The cause

Two things in the rules:

1. **A night's bed was made out of ale.** An innkeeper's day makes evenings of cheer and nights of lodging, and takes ale. With little ale the whole day shrank, beds and all, and with none the innkeeper did not keep the house at all. One innkeeper day in four is without ale. (`Work` in `RealmWork.cs`.)
2. **What a household serves at home was on offer only on days it went to market itself.** Goods are carried to market, so that is right for goods. But an inn is open whether or not its keeper goes to market that day, and so is a healer's or a priest's door. (`Trade` in `RealmMarket.cs`.)

## What changed

- A night's bed takes no ale. An innkeeper who has run dry still keeps the house and lets what beds stand empty. Cheer takes ale as before.
- What is served at home (a bed, an evening's cheer, healing, a blessing, a letter written) is to be had there every day. Builders are hired at the market as before.
- Beds to let are counted from the beds that stand (`House.Beds` from 73), not from the drawing.

No chance in it and no new numbers.

## Numbers

Four lands, years 8 to 20, the same lands before and after:

| | before | with 74 |
|---|---|---|
| Travellers who get a bed | 10 to 14% | 40 to 69% |
| No bed on offer | 56 to 72% | 9 to 44% |
| Too dear | 17 to 28% | 2 to 18% |
| Nights on offer in a land, a day | 2 to 4 | 14 to 39 |

24 lands, years 4 to 12, with and without:

| | before | with 74 |
|---|---|---|
| Travellers who get a bed | 11.5% | 43.4% |
| Lands where more get one | | 23 of 24 |
| No bed on offer | 79% | 47% |
| Too dear | 9.0% | 5.7% |
| Short of the coin | 0.9% | 3.9% |
| Nights on offer in a land, a day | 1.9 | 11.2 |
| Nights sold, a day | 0.6 | 2.4 |
| Evenings of cheer sold, a day | 2.4 | 2.8 |
| Innkeepers in a land | 7.3 | 7.2 |
| People at year 12, a land | 435 | 435 |

Four times as many nights are sold and a sixth more cheer, by the same number of innkeepers. Healing, blessings and letters sell as before: they were not short for want of an open door. In these younger lands half of those who ask still find no bed, mostly at markets where nobody keeps an inn yet.

**Lands with nobody playing change.**

## Left open

- Where no bed has been on offer for long, the worth of a night's bed sinks towards nothing (seen: a hundredth of a day's pay), because a market reckons the worth of one of two things made in a day from its own price. A traveller then gives next to nothing there. This is in how joint products are reckoned (`Market.Appraise`), and wants its own piece.
- A keeper raises the price by up to 7% on a day the beds sell out and lowers it by 1.2% on a day they do not, so with one or two beds the price sits at the most a traveller gives and is above it some of the time.
- Small markets with no innkeeper at all still have no bed.

## Tests

- New: `Inns.AnInnkeeperWhoHasRunDryStillLetsTheirBeds`: with every mug of ale taken out of the land each morning for twenty days, wherever an innkeeper with a bed to let keeps the house, beds are on offer; no cheer is; never more nights than beds.
- New: `Inns.AnInnIsOpenOnDaysItsKeepersDoNotGoToMarket`: over forty days, whenever a market's innkeepers kept the house and none of them went to market, something of theirs is to be had.
- Both fail on the build without the change.
- The whole suite once: 317 of 321 in 38 minutes. The four leaned on one land's history, none a fault in a rule, and are reworked and pass:
  - `Guests.InWinterALetBedWantsAFireAndItsLogsByIt`: the second guest came after winter was over, because the village's own inns take travellers too now. It waits less at the start, lets the beds at half the usual, and says so if winter runs out.
  - `EmptyHouses.SomebodyPlayedTakesOldTimberFromARuinForWhatTheVillageAsks`: no ruin stood its year in the one land it looked in; it looks in further lands. It also held the village's price against three times the market's plank price, which was 2 coins there.
  - `WhatPeopleNeed.WhatStandsHasToBeKeptUp`: the first building of the land was a well now, and a village sees to its well whoever dug it. It takes a building that is not a well and goes by the word of its fall.
  - `Water.CarryingWaterTakesMoreOfTheDayTheFartherItIs`: a family had come to the land that very day and draws its first water the day after. It looks at those who were there the day before.

## Played through

`--inn-only` in the land of seed 1: every check passes. Two beds let at Oldton at 72 a night, two travellers by the next week, 288 coins in the box, a host for 45 a day. Pictures in `74-shots/`.

In the land of seed 3 three checks fail: at Oakmoor a bed goes for 1 or 2 coins, so the played person's two beds at 2 a night get nobody and the box cannot pay the host. That is the first point under "Left open", and it is not new: over four lands, with and without 74, some markets have beds at about a third of a day's pay and others at next to nothing (without 74: Birchcrag, Salbeck, Micklemoor, Garwick, Crowfell; with 74: Yarton, Penwood, Oakmoor, Crowfell). Which markets it hits changes with the land's history. It is the next piece.

## For the other threads

- New public names: `Realm.OnOffer(Market, Ware)` (what stood on offer when the market last opened), `Realm.WentToMarket(Family)`.
- No new action for a played person, no view file touched, nothing new on screen. A played person who lets beds now has the village's own inns beside them every day.
- Comparison files for lands with nobody playing: `/tmp/w74.1.txt`, `/tmp/w74.4.txt`.
