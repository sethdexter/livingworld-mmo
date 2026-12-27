# System 8: no roads, and people who decide on the way

Patch `08-own-ways.patch`, on top of 07 with the new `TownPlan.cs`. New: `Wayfinding.cs`, `Outings.cs`, `WayfindingTests.cs`. Changed: `World.cs`, `Map.cs`, `Days.cs`, `Frames.cs`. Numbers are in `Tread`, at the top of `Wayfinding.cs`.

## What happens by itself

- Nobody follows street lines. Each person finds a way round houses, walls, landmarks, stalls and the river, and leans toward ground others have worn. Rough ground is harder going, so tracks bend.
- Feet wear the grass down and it grows back. A new house closes the shortcut that ran over its plot. A town starts with paths its founders would have worn.
- Two people between the same doors may go different ways. People pick a gate for themselves and avoid one with a warband within 450 m.
- Careful shoppers look at other stalls first. Restless people wander on a stroll. Friends and couples who pass within 16 m of each other cross over and talk, for as long as both have time.
- What a player sees and what the rules use (thefts, witnesses) are the same positions.

## For the view

- `Frame.Ground`: one byte per cell, 0 for grass to 255 for bare earth, row by row. `Frame.GroundVersion` changes when it does, every second day. The array is the same object until then.
- The grid is in `Tread`: cells of 4 m, `Wide` 948 by `Deep` 924, the first cell's corner at (`West`, `North`) = (-1800, -1700), x along a row and y down the rows.
- `Walker.Halts`: where they stop and which way they face there. `Walker.At` already uses it and reports `moving` false during a stop.
- `Crowd.cs` works out stride from `Metres0/1`, `Start` and `Stop`. Use `w.Gone(part, out _)` for the metres and `w.Speed / hourSeconds` for the speed, or legs will slide around a stop.
- Solid for walking: plots in use as 9 m squares turned to `Plot.Facing`, landmarks by `Reach` (not the market hall), stalls 2 m round, the wall about 8 m thick with openings at `Gates`, the river except at the two bridges.
- `TownPlan.Route` is still used for estimating letter rounds on the hire board. Nobody walks by it.
- The trolls still march by `Map.MarchRoute`.

## Checks

135 tests pass (`LandmarkTests` left out: this copy still has the round-plan version). A simulated day takes about 55 ms, a watched hour at most 0.3 s to work out here on 4 cores. The first world of a given size takes about 1.4 s longer to start, once. About 0.3% of points along the walks clip the corner of something solid.
