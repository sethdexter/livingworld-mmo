# System 1: professions and the hire board

Patch: `01-professions-hire-board.patch`, against 4b3996f (`git am`). New files: `Professions.cs`, `HireBoard.cs`, `ProfessionsTests.cs`. Also `Errands.cs`. Two commits; all 98 tests pass. Hooks: `Trades.cs` (Settler is `partial`; `Weight` counts `LoadWeight`), `World.cs` (`CountCoins` counts `HeldCoins`; `StepHour` ends with `StepContracts()`; `Live` sends idle adults to `LookForErrand`), `Model.cs` (`Person.Errand`, `ErrandDay`), `Map.cs` (`WorkplaceOf` is the client's house while someone runs an errand).

## What the player gets

- One main profession out of eleven. The first choice is free; a change takes 3 days. Old experience is kept.
- A hire board of papers from people who really need the thing: firewood for a cold house, a day's work on a half-built one, grain for a baker or ore for a smith, letters to friends, someone to sit with the sick, and stone and masonry for the town wall.
- The pay leaves the client's purse when the job is taken and is held. It is paid on finishing, less the town's sixteenth when a household pays. Giving up or running out of time returns it, and that household will not hire you for 20 days.
- Grade 1 jobs are open to anyone. Grades 2 and 3 want level 2 and level 4 in that profession. Only finished jobs in your own profession give experience.

## What the town does by itself

- Adults whose trade has no work that day look at the board between 10:00 and 14:00 and take a job if it is worth the walk to someone as well off as they are. On a day the north bridge is held, that is mostly the woodcutters.
- The going rate for carrying, letters and firewood rises when papers are left hanging and falls when they are all taken (`GoingRate(kind)`; the first version stuck at its ceiling, see 05-wear.md for the fix).
- How big a job is comes from what the household lacks and can pay for. Letters go to friends not heard from in ten days. The town pays up to half as much again for its wall after an attack.
- You will see it with no change on your side: they walk to the client's door in that hour. They still wear their own trade's clothes and show its work clip on arrival, so please show `carry` or `idle` for `p.ErrandDay == world.Day && p.Place == Place.Work`.
- Over 480 days in three worlds nobody starved, and held bridges still raise prices: ore about 50 to 60% and wood about 80% above a world without trolls. A simulated day costs about the same as before.

## What the screen needs to call

| When | Call |
| --- | --- |
| Reading a notice board | `world.Board()` or `world.Board(profession)`: about 1 to 5 ms with 10,000 people, so call it on opening and once an hour, not every frame |
| Is a paper open to them | `world.WhyNot(settler, offer)`: null, or the reason in words |
| Taking one | `world.TakeJobFor(settler, offer)`: null if the need has passed since the board was read |
| Choosing a profession | `world.TakeUp(settler, profession)`; `Professions.HasWork(p)` says which have work so far (Transportation, Infrastructure, Communication, Resources, Medical) |
| Jobs in hand | `world.ContractsOf(settler)`: `Next` is the line to show, `Due` the hour it ends (`Day * 24 + Hour`) |
| Where to go | `world.PlaceOf(contract)`: a `Point`, null when it is over. It is the middle of a house plot, and 16 m from it counts as there |
| F at that place | `world.Work(contract, playerPoint)`: `Moved`, `Say`, `Finished`, `Paid`, `Experience`, `NewLevel`. Play your strokes first for RaiseHouse and WallWork, then call it once |
| Giving up | `world.GiveUp(contract)` |
| Saving | `settler.Career.Record(world.Day)` is a plain record for the JSON file; `settler.Career.Restore(record, world.Day)` reads it with care. Jobs in hand are not saved |

Every number is in `Professions` and `HireBoard` at the top of the two files.

## Known gaps

- Six professions have no work yet: Information, Food, Hospitality, Textiles, Making, Commerce.
- Giving up a carriage job returns the goods to the buyer. Stealing them waits for the law system.
- Not reviewed by Codex yet.
