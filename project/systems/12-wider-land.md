# 12: the wider land

`git am 12-wider-land.patch` on f931bf9. Everything new is in `src/LivingWorld.Sim/Realm/`. The old `World` and its screen are untouched.

    var realm = new Realm(new RealmOptions { Seed = 1 });   // 16 km square, 4 places, 5 to 8 families each; a well and two houses, the rest in tents (FirstHouses)
    var frames = new RealmFrames(realm);
    var f = frames.Next();              // an hour, as before
    frames.Skip(24 * World.DaysPerYear) // a year; a year has 120 days, seasons of 30
    frames.Skip(hours, r => r.People > 500)   // stops at the end of the day it comes true

To start again from the beginning, make a new Realm. The seed decides the land and the lives.

Time to skip a year on 4 cores: about 0.7 s at 150 people, 1 to 1.5 s at 400 to 600, 2 to 2.5 s at 1,000. Thirty years take about 45 s, so skip on another thread, a month at a time, and show the world between. An hour's frame takes under 20 ms (midnight, when a day is worked out, up to 100 ms after a long skip).

## What is fixed for a world (`realm.Land`)
800 x 800 cells of 20 m from the north-west corner at (-8000, -8000): `Kind` (Terrain: Sea, River, Brook, Meadow, Forest, Heath, Marsh, Rock), `Soil`, `Rock`, `Height`, `Seams` (stone and ore). `Kind` can change where woods are felled or grow back.

## New in `Frame`
- `Places`: `Settled(Id, Name, Centre, Reach, People)`. Only places with people in them.
- `Wear`: `WearTile(X, Y, Version, Cells)`, 64 x 64 cells of 2 m, corner at (-8000 + 128 X, -8000 + 128 Y). An unchanged tile is the same object.
- `Trees`: a byte per land cell. A new array every few days at most.
- `Tents`, `Crossings` (bridges, bank to bank), `Works`, `Fields` (36 x 28 m, State 0 fallow, 1 ploughed, 2 growing, 3 ripe).
- `Works`: `Work(Id, Place, Plan, Standing, Pieces, Version)`. Plans in use: well, windmill, barn, inn, waystation, sawmill, market_hall, chapel, bridge. `Place` is the middle and the way the front looks. All but wells and bridges stand on ground kept clear for them, in cells of 2 m: windmill 3 x 3, barn 3 x 2, inn 4 x 4, waystation 4 x 2, sawmill 3 x 2, market hall 4 x 2, chapel 4 x 2. A bridge is also in `Crossings` once it can be used.
- `Counters`: `Counter(At, Facing, Sells, Family)`, the stalls standing this hour. I called it Counter because `Stall` exists already. `Sells` is a `Ware`.
- `WarePrices`: 32 prices by `Ware`, from the largest market. `Prices` is filled for the old six goods.
- `Homes`, `HouseStages`, `HouseWork`, `HouseLived` as before, by house number. `HouseLived` false means it stands empty.
- `Walkers` as before. `Look.Carter` is a trader with a cart, and can stand by the road all night when there is no inn. `Job` is what they are doing that day. Watch for `Works` true and hidden false: they work in the open, at a field, a wood, a wall or a stall.

`Bodies`, `Battles`, `Bands` and the bridges held are empty for now. Trolls and walls come next (13), then the player's jobs, premises, shops and law (14).

`frames.Describe(id)` and `frames.Follow` work as they do in FrameMaker. `realm.Events` holds the whole history (founding, arrival, wedding, trade, building, inn, market, mine, leaving, death), which would make a good chronicle beside the skip buttons.

## Also
- Eight work pieces from the kit are in the building list for new trades: butcher_block, tailor_table, brewing_vat, tanning_vat, bar_counter, writing_desk, candle_table, chest_ironbound.
- The path grid that was in Wayfinding.cs is now Grid.cs.
- 11 new tests in RealmTests.cs (9 s).

## Known
- Money is fixed: only newcomers bring coin, so prices sink as places grow.
- Many builders in fast-growing towns, 1 in 5 workers.
- Nobody goes to war, steals or governs here yet.
