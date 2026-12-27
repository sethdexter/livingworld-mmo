# 23: things take resources

Apply on 95cdabe (`git am`). New file `Realm/RealmStuff.cs`; small changes across `Realm/`, `Homes.cs` (`House.Timber`), `Trades.cs`, `godot/MainFolk.cs` and `godot/RealmFray.cs`. Nothing in `RealmMain.cs`.

odyssues, 14:59: "so tjongs yake resources", read as "so things take resources".

## What takes materials now
- **Upkeep.** Houses and public buildings lose about 4% of their timber a year, and a little stone. A family mends its own roof with planks or logs and a day's work; careful people do it early. A leaking roof burns more firewood and brings sickness in winter. The chest or the owner pays for the rest. A building that has lost 30% falls into ruin (`Structure.Done` turns false) and has to be made good.
- **Seed.** Sowing uses grain: 30 for each measure of land. Families keep it back, or buy it before spring.
- **Guards** need iron and planks for a spear and shield, bought by the place. Until then they have a stave and count for less.
- **Stalls.** Yours takes 8 planks, which you get back when you give it up. Villagers' take two logs.
- **Carts** wear out after about 500 km. A trader then needs 10 planks and a tool, and goes with a pack until they have them. `Look.Carter` is only used for those with a cart.
- **Troll huts** take trees near the camp. **New wells** are dug by everybody out of field stones and logs. **Scribes** use hides.
- **The player eats** a day's food from the pack each day. Hungry, no wound mends, and after two days they weaken, never below 15 health. While the view is from above they look after themselves.

## Stays as it was
What newcomers bring on their carts, the first villages' two houses and well, and fish, game, clay, stone and herds, which take a day's work but do not run out.

## What it costs
Six lands grown for 20 years had 2,658 people, against 3,300 with patch 22. Hunger rose a little, to between 0.003 and 0.008. In each land 13 to 28 public buildings fell into ruin over the 20 years.

## Checked
The tests of the grown land, houses and fighting pass (three new). The older town's other tests were not rerun here; `Homes.cs` and `Trades.cs` are shared with it, so please run the whole suite. The whole folk play-through passes: no stall without planks, a stall with them, and a guard who gives chase and makes the arrest. In an earlier run nobody would help a player they knew for a robber, which is as it should be. Not seen on screen: a building falling into ruin, or a hungry player.
