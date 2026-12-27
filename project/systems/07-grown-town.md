# Patch 07: the townsfolk use the grown town plan

On top of 06, and needs the new `TownPlan.cs`, which the patch does not contain. Touches `Days.cs`, `Map.cs`, `HireBoard.cs`.

- Guards' beats, builders at the wall, the wall yard and people standing by a gate use `InsideWall`, `Gates` and `InTown`.
- Shoppers stand before a real stall and face it, or stand in a group on the square clear of the stalls. Sociable people talk more and shop less.
- A settler's shop now opens at 8 whatever the clerk's own habits. The failing shop test was a clerk who gets up late.
- `Shopkeeping.RentAt` goes by distance from the market only, so it did not need the wall.

129 tests pass with the new plan. `LandmarkTests` was left out because this copy still has the version for the round plan.
