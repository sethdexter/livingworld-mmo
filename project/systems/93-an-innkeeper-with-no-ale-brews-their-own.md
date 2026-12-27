# 93: an innkeeper with no ale to be had brews their own

Picked by the coordinator from the bug list (26 Dec 11:48 UK: "inns running out of ale about one day in four if that still happens"). Not asked for by odyssues in these words. Made on d3ed5a6 (play 01 to 05 and online 76 are in); `git am` applies it cleanly there.

## What was wrong

Measured on 32 lands, years 4 to 12: an innkeeper's household has less than one mug of ale in the house at day's end on 47 in 100 of its days. What a customer feels: in markets that have an innkeeper, 1.6 evenings a day are asked for and not had, of about 6 asked.

It is not the brewing. Ale sells at two thirds of its worth and a brewer's house holds about 200 mugs. Two kinds of innkeeper are dry:

- **those whose market has no brewer** (dry 40 to 60 days in 100, even with thousands of coins in the house), and
- **those with an empty purse** (under 30 coins: dry 60 to 100 days in 100; a fifth to two fifths of all innkeeper households).

## The rule now

`src/LivingWorld.Sim/Realm/RealmWork.cs`, `BrewsOwn` (called from `Toil`); `src/LivingWorld.Sim/Realm/RealmMarket.cs`, one line after the craft inputs.

Nothing is handed out. An innkeeper who starts the day with less ale than the day's custom takes does what an alehouse keeper did:

- **They brew their own out of spare grain**: grain beyond three days' eating for the household, at a brewer's rate of grain to ale (10 grain to 42 mugs), up to a quarter of what a brewer makes in a day, and no more than three days of their custom. The time comes off the evenings they can serve that day, not off the beds they let.
- **With no spare grain, they buy grain** at the market for three days' brewing, as they would have bought the ale.
- Whoever can get ale at the market still buys it: the brewing only begins when the house is short.

To change it: `OwnBrewADay` (a quarter of a brewer's day) and the "three days" in both places. To take it out: delete the `BrewsOwn` line in `Toil` and the innkeeper line in `RealmMarket.cs`.

## Measured (32 lands, years 4 to 12, each land with and without the rule)

| a day, on average | without | with | lower in |
|---|---|---|---|
| evenings asked for and not had, markets with an innkeeper | 1.6 | 0.8 | 31 of 32 lands |
| innkeeper households without ale at day's end, in 100 | 47 | 36 | 26 |
| evenings sold | 3.9 | 4.2 | (higher in 24) |
| brewer households | 2.3 | 2.2 | 22 |
| innkeeper households | 8.8 | 9.5 | 12 |
| people at year 12 | 524 | 512 | 18 (within chance) |
| starved over the years | 2.6 | 2.5 | 13 |
| households that left | 30.4 | 24.4 | 18 |

So about half of the evenings that were not to be had are now served. The rest is the deeper cause, left open: there are more innkeepers than there is custom for, and the broke ones have neither coin nor grain.

## Three older faults found on the way, and mended

The changed lands made 17 older tests fail. Fourteen leaned on what one household or village did on one land (below). Three were real:

1. **A new village wall could come within a metre of a field.** Where a field ends at a slant, the clearing for a wall measured along the furrows and missed the corner (land 3, Penwood, year 4: 0.96 m). The wall now clears by how far the field's edge really is (`RealmFields.cs`, `MakeWay`). On three lands the nearest field corner to a wall post is now 3.0 m.
2. **An innkeeper who brewed all day let no beds that night** (my own rule, first form). Brewing now comes off the evenings only.
3. **A clerk hired for a player's stall stood at their own family's stall instead**, and the player's stall was not there to be seen, though it sold (`RealmFrames.cs`, `Dawn`). The stall that hired them is now set up first.

## Tests reworked (they no longer lean on one land's history)

- `Service`: the household that goes short is found by asking up to six, one after another (one that finds a day's work every day keeps its children, rightly); children put out by other households of the land are not counted; a child already in service with a farm stays in it.
- `SeedCorn` (the meal on trust): a household without ground is given nothing; whether it then goes hungry or lives on the day's work is its own doing.
- `Chests` (rent): the chest is put on ground the village charges for. `Marches`: a camp with something in its hoard. `Water`: wells are counted against the most people a place ever had. `Cheer` (a player's bar): a keeper with an empty house asks less. `Inns`: a land without ale now also needs the innkeepers without grain; the sick are left out when a night under the cart is compared.
- New: `Inns.AnInnkeeperWithNoAleToBeHadBrewsTheirOwnOutOfSpareGrain`.

## Tested

- **Whole suite: 347 of 347** (1 h 5 m beside other runs; run on 3a21b20 with this patch. The merges since then leave lands with nobody playing unchanged: reference land 1 is the same to the last figure with and without play 02, and wolves are off in the tests' lands).
- On the newest game, the 39 tests this touches and the play thread's new `Wild` tests pass (on 074cac1); the tests nearest the change were run once more on d3ed5a6 (31 of 31: Inns, Stalls, Home, the stall and the fields).
- **Online tests (SharedDealings, SharedFights): 39 of 41.** The two that fail pass without this patch and are the online thread's own; it has the causes:
  - `AFineIsPaidOfOnesOwnAccord`: "use" one step from the well of the biggest village now opens the Stone family's stall, which stands there on the changed land, and not the village's page.
  - `AGuildIsJoinedAndHelpsThroughTheBox`: on lands 3, 4 and 8 a guild is joined, but none has help to give in the 31 days after.
- **Play-throughs** on the final game, land 1: an evening at a village inn (`--cheer-only`, 20 good steps) and the long run (73 good steps, none failing). Earlier on 3a21b20: a player's bar (`--bar-only`) and the water steps, clean. The water step now walks to the nearest well when the village it stands in has none.
- Builds from the applied patch: view 9 warnings (none in files of this patch), server 0, tests 12.
- Single lands swing widely with any rule that touches every village: over the 32 lands the people at year 12 change by +0.3 in 100 on average, with a spread of 20 in 100 from land to land (from 32 fewer to 55 more). Reference land 1 at year 30 has 1617 people (2407 before), land 4 has 1228 (1092 before).

## Pictures (93-shots/)

1. `01-at-a-village-inn.png`: land 1, Salbeck. The Thorn family keep an inn; an evening among people is to be had.
2. `02-an-evening-agreed-with-the-innkeeper.png`: agreed in the trade box and paid; "You sit down among people for the evening. It does you good."
3. `03-a-players-bar-serves.png`: a player's own bar with ale laid by in the chest.

## Files

- `src/LivingWorld.Sim/Realm/RealmWork.cs`, `RealmMarket.cs` (the rule), `RealmFields.cs` (walls and fields), `RealmFrames.cs` (the clerk's stall)
- `godot/MainFolk.cs` (one line: the water play-through's well)
- `tests/LivingWorld.Tests/Inns.cs`, `Service.cs`, `SeedCorn.cs`, `Chests.cs`, `Marches.cs`, `Water.cs`, `Cheer.cs`

## Left open (in BUGS.md)

- Too many innkeepers for the custom: a household does not see that it cannot fund its ale, so a broke innkeeper stays one.
- A field's slanted end can still lie about 1.5 m from a wall between two posts.
- A guild could be begun in 0 of 77 askings on six lands in one run of the suite: a player may hardly ever be able to found one.
- A bar that keeps the first price can stand empty for two months beside village inns that have ale.
