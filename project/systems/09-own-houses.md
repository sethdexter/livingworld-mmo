# 09: families choose where to build, and build piece by piece

Goes on top of 08. New files: Founding.cs, Architect.cs, Homes.cs, HomesTests.cs. `TownPlan.Plots` is now used only for the inns (the first `InnPlots`).

## What the view needs
- **Where a house stands:** `World.PlotOf(house)` or `Frame.Homes[id].Place`. Never `TownPlan.Plots` by index: that is no longer where the houses are.
- **What a house is made of:** `Frame.Homes[id]` is a `Home(Place, Design, Standing, Version, Livable)`.
  - `Standing == null`: the house is complete. Its pieces are `Architect.Draw(Design, out _)`. The same Design always gives the same pieces, so meshes can be cached by Design.
  - `Standing != null`: it is being built, extended or mended. Those are exactly the pieces up now.
  - `Version` goes up with every piece. `Frame.Homes` is the same array until some house changes, and unchanged entries keep their `Standing` array.
- **Pieces** are `Laid` in Building.cs's terms, metres from the middle of the plot, front toward +z. In Godot, where map Y is -z, turn the house by `Facing + Pi / 2` about y, as the chapel already is. A house fills at most 8 x 8 m.
- Furniture is in the same list, so interiors are the real rooms. Homes have beds, table, benches, hearth, stairs, and a workbench, anvil or herb rack by trade.
- The list has pieces the art thread's plans do not use together, such as a lean-to or wing behind a two-storey house.

## What happens
- A family looks at about nine places near people it knows, and weighs the walk to market and work, company, elbow room and a good path at the door by its own nature. The house faces the path.
- The founding town is grown the same way from the market outward, with walking and wear between each wave. It takes about 4 s once per town size, then a copy takes about 5 ms.
- The house is the shape that suits the family's purse, size and taste. Builders bring planks and lay pieces in order, every one placed through `Lots`.
- A crowded family with the money adds a storey, width, a lean-to or a wing, and lives there meanwhile. Troll fires take pieces, and builders put back only what is gone.
- Players on a house job (`RaiseHouse`) lay pieces of the same house.

## Checks
- 142 of 142 tests pass, with LandmarkTests left out because my copy of it still tests the round plan.
- 480 days on three seeds, with and without trolls: nobody starved, coins balance, 80 to 90 ms a day (as before).
- godot/ was not built against this.

## Known
- The founding town uses one fixed seed, so every world starts with the same town shape.
- New plots are rare: free houses go first, so most building is extensions and repairs (about 45 to 85 houses at a time).
- The wear grid is 4 m, so paths want smoothing when drawn.
