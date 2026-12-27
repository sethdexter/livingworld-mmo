# 14: the player in the wider land

Goes on top of 12 and 13. Only the sim library and tests change; the old town and its screens are untouched. New file: `Realm/RealmPlayer.cs`.

`var who = realm.Settle(coins)` makes a `Settler`, the same class as before, so pack, gear, wounds and career carry on. A world with no settler runs exactly as if this were not there, except that shoppers now notice the cheapest stall (see the end).

## What the screen calls (hold the simulation still while calling)

**Trade.** `realm.Dealing(who, family)` lists what a family sells and buys today with count and price. `BuyFrom` / `SellTo(who, family, ware, count)`. `Counter.Family` is the family behind a stall; `realm.FamilyIn(house)` the one in a house. All 26 goods can be carried: `who.Has(Ware)`, `Take`, `Spend`, `RoomFor`.
**Trees.** `CutTree(who, at, logs)` fells out of the same wood the townsfolk use.
**Jobs.** `Board(place)` → `RealmJob` (Text, Pay, At, Days). `WhyNot`, `TakeJob`, `Work(undertaking, at)` → `JobStep`, `GiveUp`. `realm.Tasks` holds them. `PlaceAt(point)` finds the place.
**A stall.** `OpenBooth(who, place)` (market towns only), `HireClerk`, `Shelve`, `Unshelve`, `SetAsk`, `MoveCoins`, `CloseBooth`. It is drawn from `Frame.Counters` like any other: `Counter.Family` is `-1 - booth.Id`, so do not look a negative one up in `Families`.
**Crime.** On `RealmFrames`, because it depends on who stands where: `Steal`, `Rob`, `Kill(who, victim, at, hourPart)` → `Deed`; `GuardsWhoKnow(who, at, hourPart)`; `Where(person, hourPart)`. On the realm: `LookedFor`, `FineOn(who, place)`, `Arrest(who, place)`, `Shuns(family, who)`.
**Trolls.** `realm.Slay(who, soul)` when the player strikes one down.

## Where jobs come from

None are made up. Planks and stone for whatever is being built and is short of them; days of building on it; goods a craftsman needs and cannot get in that place; herbs for somebody sick; letters to parents who live elsewhere; a road trolls are watching. The pay comes out of the purse of whoever asks, set aside when the job is taken.

## Crime

As before, a deed counts as far as it was seen. New: a place's guards know only what they were told, and the news reaches other places with traders who go there.

## Checks

20 tests of the wider land pass, 5 of them new. Three worlds ran 20 years: 417 to 436 people, hunger 0.02 or less. Eight worlds ran 12 years: every one grew, from 100 to 170 people after a year to between 206 and 420. Every coin is accounted for in each test. All 167 tests of the older suite pass.

## Choices that are easy to change

A clerk costs 90 a day; rent is 5 plus a twelfth of the people. A stall holds 1,500 kg and closes for the day without a clerk.

## Known

- Nothing spoils, in a stall or a pack.
- What does not fit in the pack when a stall closes is lost: empty it first.
- A stall sells but does not yet buy. No rented rooms in the wider land yet, and none of this is saved to disk.
- Shoppers now go by the cheapest stall that morning, not only by the usual price, for the townsfolk's stalls too. The same seed gives a different history than with 13.

## Also in here

12 had moved the old town's houses: a change in `Founding.Beside` took one draw fewer from the random numbers for the widest houses, so every house after it stood elsewhere. That is put right, and the old town's 3,320 houses are again exactly where they stood before 12. An hour of the old town costs the same as before 12 (28 s for a day), so "time runs" is not from the rules.

Putting that right also changed the new world's random numbers, so each seed has another history than in my first runs. Two tests that leaned on one seed's luck (150 people by year 6; 10 loaves sold in 3 days) failed because of it. They now judge growth over three lands, and check that a stall sells at a low price and not at an absurd one.

How much a stall sells depends on the place: in eight worlds, 60 loaves at 45 coins sold anywhere from 0 to 60 in five days, following what other food cost there.
