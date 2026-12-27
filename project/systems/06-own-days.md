# System 6: a nature of their own, own days, and places without spirals

Patch `06-own-days.patch`, on top of `05-wear` (d7d3bf7). New: `Nature.cs`, `Days.cs`, `Grown.cs`, `DaysTests.cs`. Changed: `World.cs`, `Map.cs`, `Economy.cs`, `Model.cs`, `Town.cs`, `Frames.cs`. Nothing in `TownPlan.cs` or `godot/`. Daily numbers are at the top of `Days.cs` in `Habits`.

## What happens by itself

- Everyone gets a random seed and seven lasting traits: early, diligent, sociable, restless, careful, steady, brisk. Children take after both parents. Traits decide when they rise and stop, how long they work, days off, who visits friends or sits in the inn, how full the larder is kept, how readily they change jobs, and how fast they walk.
- Each day is laid out separately. Work starts anywhere from 4 in the morning to 1 in the afternoon.
- Each wagon leaves, rests, trades and travels at its own pace. In a two-day sample the middle half of the wagons was usually 2 to 8 km apart.
- People on the square stand in loose groups. Tents, fields and mine workings grow unevenly instead of in a spiral.

## For the view

- `Place` has two new values: `Out` (strolling, standing about) and `Visit` (at a friend's house).
- `Walker.Facing` is now set for people standing still: toward their group on the square, otherwise a direction of their own.
- `Walker.Lane`: a lone walker keeps `Across` metres to one side, closing to nothing at doors.
- `Map.Scatter(n, centre, spacing)` keeps its signature and always gives the same place for the same number, but the places have moved.
- `world.Asleep(person)` replaces the fixed sleeping hours. The person panel's facts now include their nature in words.

## Checks

133 tests pass. The headless self-test fails only the two real-time checks. In 480-day worlds with three seeds nobody starved and coins balanced. A simulated day now takes about 42 to 46 ms, where it took 17 to 22 before.

## Still round

Streets, houses and the wall come from `TownPlan`, so people at home still stand in rings from above until that is redrawn. Guards' beats, wall building and `Shopkeeping.RentAt` still assume a round wall and will move to `InsideWall` when it exists. Shoppers will move to `TownPlan.Stalls` likewise.
