# System 2: premises and crafts

Patch `02-premises-crafts.patch`, on top of 01. New: `Premises.cs`, `Crafts.cs`, `PremisesTests.cs`. Hooks in `Trades.cs` (`Stuff` gains Grain, Bread and Tool), `Economy.cs`, `World.cs`, `Model.cs`, `Map.cs`, and one line in `godot/Hud.cs`: the pack panel's names, which would otherwise run out of range.

## What happens by itself

- Bakers, smiths and healers get about half as much again done in a proper room as at home. Those without one rent a place by the day, choosing by price and walk.
- Someone in a trade who can spare the coins fits out a room when it would pay for itself in about 70 days: they buy the timber and pay a real builder. A full room grows. One that stays empty is given up.
- Fees move with how full each room is. In a test world where trolls kept taking the ore bridge, smithies fell from 53 to 4 and later recovered, and infirmaries rose after fighting.
- A room in a burnt house is shut until the house is rebuilt. A room whose family is gone falls to the town, which sells it.
- The hire board gains loaves for a family (Food) and a new tool for a worker (Making).

## What the screen calls

| When | Call |
| --- | --- |
| Player builds an oven, forge or healer's cot by hand | `world.OpenRoom(settler, Fitting, point)`; `CloseRoom` when it is taken down; `SetFee` for its price. Rooms are not saved, so open them again on load |
| F near one | `world.RoomAt(fitting, point)` finds it, `MayUse` says if it is theirs or paid for, `RentRoom` pays for today (`room.Fee`) |
| Baking or forging | after each stroke, `world.Make(settler, Craft.Bake or Craft.Forge, point, 1)`: how many were made, and words to show. `Craft.Seconds` is the time for one. Baking works anywhere but wastes a third of the grain; forging needs a smithy |
| The stall panel | `OfferAt`, `BuyFrom` and `SellTo` now also take Grain, Bread and Tool |

`world.Premises` lists every room with its place, for signs and smoke. Numbers are in `Workrooms`.
