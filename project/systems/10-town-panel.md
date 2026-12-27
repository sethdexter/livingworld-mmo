# 10: the town panel

The screen side of systems 1, 2, 3 and 5. New files: `godot/MainTown.cs` and `godot/HudTown.cs`. Small hooks in `Main.cs`, `MainLabour.cs` and `Hud.cs`, and one new part, `bread_oven`, in `Building.cs`. Made and tested on 06 (the round town), not yet on 08 and 09. The new files only use `World.PlaceOf`, `Premise.At` and `Shop.At`, so they should work there unchanged.

## What the player gets
- **Notice board** on the market square (F): the day's papers, by profession, with the reason when a job is not open to them.
- **An arrow** at the top of the screen with the job, the distance and the time left. F at the place does the job. Building, sewing and tending take a few seconds.
- **J** opens three pages: jobs in hand, your trade, and gear, with patching up or putting in a new one. The axe, pick and hammer now wear with use, and a dull one works slower.
- **Workrooms:** F at a baker's, smith's or healer's door to rent a place for the day. At a smithy you can forge tools or have gear mended. Your own oven, forge or herb rack can be opened as a room that townsfolk pay for.
- **A stall of your own:** put one up in build mode, then F to open it, stock it, set prices and fill the till.
- **At the market:** a button for grain, bread, tools and cloth.
- The save file now keeps your trade and the state of your gear. Jobs in hand, rooms and shops are still not saved.

## Checks
- All 133 unit tests pass on 06 with this patch.
- Headless self-test: 108 checks pass, 20 of them new (`TownTest`). The two that need real time fail, as they always do there.
- Pictures: `-- --shots <dir> --only town-panel` makes five.
- Not run on Windows.

## Please check when merging
- `SettleTown` stands the notice board at (5.5, 3.5) from the middle of the market. The new square may need another spot.
- `DoorReach` is 8.5 m and `JobReach` 11 m from the middle of a plot.
