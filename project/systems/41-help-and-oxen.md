# 41: help at your own workshop, and your own oxen drink

On top of 7c109a3 (40 and the online thread's fourth patch are in it). New file `Realm/RealmHelp.cs`, hooks in RealmHire.cs, RealmBench.cs, RealmWater.cs, RealmHolding.cs, RealmPlayer.cs; screen in godot/MainShop.cs, MainLand.cs, MainFolk.cs (play-through). New tests `Help.cs`.

## Help at the bench (K page)

The player leaves stuff by the bench and wages in a till, and says what a day of help is worth to them. In the morning's hiring (the same round in which families hire each other) whoever would leave their own work for that comes: the one who wants least for what they can do at the craft. They work with what lies there, at their own skill, wear the gear, learn the craft, and what they make stays by the bench. Nobody comes where nothing lies to work with, where the till does not hold a day's pay, or for less than they ask. Nothing is fixed: the ask is each person's own (`Asks`), and the pay lands between their ask and the offer.

New Realm methods, each taking the Settler and plain values and checking for itself that they stand at their own bench (`ShopAt`, 2.6 m):

- `int LayBy(Settler who, Point at, Ware what, int count)`: stuff from the pack to the bench.
- `long FillTill(Settler who, Point at, long coins)`: coins into the till, or out again if below 0. Returns what moved.
- `bool SeekHand(Settler who, Point at, long most)`: the most a day may cost. 0 asks for nobody.
- `long HandAsks(Bench x)`: about what the readiest would want.
- `double WorkLaidBy(Bench x)`: days of work lying there for a skilled hand.
- `ClearBench(Bench x)` (from 34) takes what was made.

New on `Bench`: `Till`, `Most`, `Hand` (soul id of who came last), `HandOn` (day), `HandPaid`, `Word` (what there is to say about this morning: who came and what they made, or why nobody did). The till goes back to the keeper when they leave or sell the workshop. `CountCoins` counts tills. A hired bench (38, `Lent >= 0`) takes no help.

Page buttons: `folk:layby`, `folk:benchtill:<n>`, `folk:benchtillout`, `folk:seekhand:<most>`.

## The player's oxen drink (L page)

Oxen at a player's holding want 35 kg a day like a family's and count against the same wells. They are led to the nearest well, brook or river morning and evening. If the player has been about that day (`Drink` told the land where they stand, within `Realm.WatersWithin` = 400 m of the holding) and has that much of the day left, it comes off their day. If not, a neighbour leads them for what that part of a day's pay is, put on `Holding.Owes` with the hay. With no water in reach they go dry and die after some days, as families' do.

New on `Holding`: `Watering` (part of a day), `Led` (did it themselves today), `WaterFrom`, `WaterFar`, `OxenDry`. The L page says where they drink and how long it takes.

## Checked

- 39 tests pass: 2 new (Help) and 37 older in OwnShop, HiredBench, LandOfYourOwn, Water, GardensAndTeams, WorkingBeasts, FieldAndRoad. One older test, GardensAndTeams.AnOxIsNotAtTwoPloughsAtOnce, fails with and without this patch (in BUGS.md).
- With nobody playing, seeds 1 and 4 are exactly as with 40 after 30 years (same people, hunger, wells, coins). Game and server build on 7c109a3; 10 tests (Help, OwnShop, HiredBench) pass there.
- Workshop play-through (`--folk-shots <dir> --shop-only --seed 1`): pictures 00d, 00e and 00f in systems/41-shots/.

## Left out

- No roof over the workshop: gear wears only by use, so there is nothing for a roof to keep off yet.
- Going dry is written but untested. Herds at grass and an ox on the road need no water. More in BUGS.md.
