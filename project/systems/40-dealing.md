# 40: dealing between those who play, and beds to let

Asked for by the online thread on 24 Dec, for when more than one person plays in a land. All of it is in `Realm/RealmDeal.cs`, with tests in `Dealing.cs`.

## At somebody else's stall

- `bool Serves(Booth stall, Settler who)`: the stall stands, a helper minds it, it is not their own, and the helper's family does not shun them.
- `List<Bargain> DealingAt(Settler who, Booth stall)`: what it sells (what is on it, at its ask) and what it buys (up to what it wants, at its bid, as far as the till goes once the helper's wage is put by). Same `Bargain` as `Dealing` gives for a family.
- `(int Count, long Cost) BuyAt(Settler who, Booth stall, Ware what, int count)`: as `BuyFrom`. The buyer pays the ask, the market town's dues come off what the stall takes.
- `(int Count, long Paid) SellAt(Settler who, Booth stall, Ware what, int count)`: as `SellTo`. The till pays the bid, the seller gets it less the dues.
- Both show in the market's sold and paid figures, so they move prices like any other sale, and they touch the keeper so their screen can refresh. `Realm.Booths[id]` finds a stall by its number.

## From hand to hand

- `bool Beside(Settler one, Settler other)`: both are in this land, both are being played, and they stand within `Realm.HandsReach` (5 m). Where the land has not been told where one of them stands (no `Drink` or `Water` call yet), it takes the caller's word.
- `int Give(Settler from, Settler to, Ware what, int count)`: goods out of one pack into the other, no more than the other can carry. Returns how many.
- `long GiveCoins(Settler from, Settler to, long coins)`: returns how many.
- No dues are paid on this. So two players can trade outside the market and keep the dues, at the risk that one of them does not pay: there is no swap in one step, on purpose.

## Beds to let

- `int BedsToLet(Family f)`: the beds under a family's roof that nobody of theirs or lodging with them sleeps in, and 12 more (`Realm.InnBeds`) if they own a finished inn or waystation.
- An innkeeper now lets no more beds a night than that, reckons only on those when weighing the trade, and offers whoever plays a bed only while one is free. Before, every innkeeper had six beds whatever their house.

## The innkeepers, from BUGS.md

Looked into, not solved. After 20 years 26 to 54 of about 400 grown people in a land are innkeepers. What I found:
- In most markets no plain work pays: the best of it is reckoned at 1 to 60 coins a day where a day's pay is 150 to 600. So anything that brings a few coins beats doing nothing, and letting a bed does.
- Most have been at it for under half a year, so it is the same people going in and out.
- A night's bed stays at 80 to 300 coins although five times more beds are offered than wanted. Probably because a buyer looks at three stalls only and whoever sells their one bed puts the price up, but I have not shown that.
- Two changes (liking and know-how counted only for the trade's own days, and unsold services going cheap) made no difference in four lands, so they are not in this patch.
The real fix is in how prices of services settle and in what an idle person's day is reckoned at. That belongs with the bug round.

## Choices Claude made, easy to change

5 m to hand something over; a stall with nobody behind it serves no player; no dues from hand to hand; an inn building has 12 beds.

## Checked

- Applies to 7d8192d with `git am`, same tree as here. The game and the server build.
- 9 tests pass: 2 new in Dealing.cs, 2 new in Inns.cs, and the 5 older ones about food and beds (LivingOffTheLand). No full suite, no play-through: nothing on screen changed.
- Six lands after 30 years: 8,450 people (914, 1,314, 1,557, 1,350, 1,573, 1,742), against 9,221 with 39 and 8,578 with 36. Hunger about 0.005, coins balance.
- Not seen: two players actually dealing. The rules are only tried by tests until the online thread calls them.
