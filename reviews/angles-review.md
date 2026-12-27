# Angles review

Coordinates are (x, z) in metres on floor 0 unless stated otherwise. Roof turns default to 0°.

1. **High** — `godot/Houses.cs:75–81,94–103`. A kit with `house_long`, `inn` and `shop` but no cottage variants leaves the cottage table empty. Hash 0 selects it and `among[^1]` throws. Fall back to `_long` when the table is empty.
2. **High** — `src/LivingWorld.Sim/Building.cs:137–175,226` and `tests/LivingWorld.Tests/BuildingTests.cs:436–444`. The local `godot/kit/kit.json` lacks 43 selectable parts and the mirrored gable. The catalog assertion fails and the view hides pieces such as `floor_plank_corner`. Ship the matching kit export with the change.
3. **Medium** — `src/LivingWorld.Sim/Building.cs:305–311`. Valleys at (3,3) then (1,1) put the second valley’s west edge at 5.2 m, but the ridge at (0,1) gets 2.6 m. Match both high edges of valleys, the single high edge of slopes and no edges of hips or spires.
4. **Medium** — `src/LivingWorld.Sim/Building.cs:355–361`. A valley at (3,3) has a level north edge at 2.6 m. A hip at (3,1) starts its south edge at 0 m, leaving a gap. Let either low edge of a hip step from a matching valley high edge, as slopes do.
5. **Medium** — `src/LivingWorld.Sim/Building.cs:317–324`. With a spire at (3,1) and low slopes at (1,3) then (1,1), the low gable at (2,1) follows the spire at 0 m facing west instead of the slope at 1.3 m facing east. Filter for a sloping shared edge inside `Find` before choosing a side.
6. **Medium** — `src/LivingWorld.Sim/Building.cs:299,308,318,328,351`. Eight steep slopes at x=1 from z=15 down to 1 place the eighth at 18.2 m, beyond the 15.7 m search limit. The next resets to 0 m and the eighth’s chimney lands at 0.79 m. Enforce the cap before placement or search all roofs on that floor.
7. **Medium** — `src/LivingWorld.Sim/Building.cs:387–395`. A ground-floor diagonal beam at 0° and an upper wall at 90° both sit at y=3. The upper corner floor copies the older beam and crosses the wall. Break equal-height ties in favour of the requested floor, then its wall.
8. **Medium** — `godot/Kit.cs:53–56,443–445` and `godot/Houses.cs:243`. A 0° corner floor at (1,1) marks (1.7,1.7) indoors despite being beyond the diagonal wall. Retain the turn and test the occupied triangle unless another floor fills that space.
9. **Low** — `godot/Houses.cs:237–243`. A wing cell centred at (9,7) covers (9.8,7.8), but the 12 m radius check skips it before `Covers` runs. Derive the rejection radius from the furthest measured cell corner plus slack.
10. **Low** — `src/LivingWorld.Sim/Building.cs:497–511`. With a corner floor at (1,1) and wall at (2,1), `Near(1.49999f, 2.2f, 0)` returns the wall just outside 1.3 m. Reject out-of-range candidates before applying the tie tolerance.
11. **Low** — `src/LivingWorld.Sim/Building.cs:223–230,320–323`. Reusing the west gable’s returned `gable_timber_low_r` at the east end of a south-facing slope keeps the twin at 90°, reversing the slant. Normalize the input to the plain gable before selecting the hand.

No further issues found in ordinary multi-tier hips, L and T valley chains, `OuterCorner` turns, the plain-input mirror rule, ledges, outside stairs, refusal, put, take, undo, save/load, plan back and top measurements, local shift and rotation, visit, spot, count or nonempty picks at unit 1. Floorless plans are explicitly rejected.

Verification used in-memory C# placement checks, a local kit manifest comparison and code review. Godot and the full test suite were not run.
