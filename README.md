# Living world prototype

One town of 10,000 people, its farms, two bridges and a troll clan, simulated hour by hour and shown in Godot. It is one continuous map with no zones. The simulation is plain C# with no engine code in it, so the same library can later run on a server.

## See it on Windows

Unzip `LivingWorld-windows.zip` and run `LivingWorld.exe` in the `Living World` folder. Nothing needs installing.

| Do this | To |
| --- | --- |
| WASD or the arrow keys, or drag with the middle mouse button | move over the land |
| Mouse wheel | zoom |
| Q and E | turn |
| T | switch to the tactical view from high above |
| Click a person, or press R | follow them and read about their life (right click or Esc stops) |
| Space, and 1 to 4 | pause, and set the pace (1 is real pace: 15 minutes to the hour) |
| N | skip ahead to the next troll attack |
| B, H, C | find a warband on the march, go to the town, go to the troll camp |
| F11 | full screen |

Nobody has a name over their head. You tell people apart by size, shape, clothes and what they are doing.

## Walk the town

Press Tab, or the Walk the town button, to step down into the town as a person in an ochre tunic. Tab again takes you back up.

| Do this | To |
| --- | --- |
| WASD or the arrow keys | walk, as seen through the camera |
| Shift | run |
| Click the ground | walk there |
| Mouse wheel, Q and E, or drag with the middle mouse button | zoom and turn the camera |
| Click a person | see who they are |

Walls, furniture, the town wall and the market stalls stop you. Doors are open to walk through and stairs can be climbed. When you are inside a house its walls are drawn only waist high so you can see the room, and whatever stands between you and the camera gets a hole in it.

## Build by hand

On foot, press B, or the Build button, to take a building piece in hand. A panel on the right lists the pieces: walls of timber, stone and brick with windows, doors and shop fronts, floors, posts, beams, two kinds of stairs, thatch and slate roofs with ridges, gables and chimneys, fences, and furniture. The piece shows as a pale shape where it would go, and turns red where it cannot.

| Do this | To |
| --- | --- |
| Click a piece in the panel | take it in hand |
| Move the mouse | choose where it goes: it jumps to the grid of 2 m cells |
| Click | put it up |
| Right click | take down the piece nearest the mouse, on the floor you are building on |
| R | turn it: a quarter turn for floors, stairs and roofs, the other face for a wall |
| PgUp and PgDn | build on the floor above or below; everything higher is hidden while you do |
| Ctrl+Z | take back the last piece |
| B or Esc | put the piece away |

A wall turns its face away from the room. A beam goes outside its wall. A roof slope put one cell further in than another sits one step higher, and a ridge, gable or chimney finds its height from the roof beside it, so a roof goes up by clicking along it. What you build is crooked in the same way as the town's houses, solid in the same way, and has doors and stairs you can use. It is saved, and is there the next time you open the game.

You can build on any open ground within 14 m of where you stand: the square, the streets, the empty plots at the edge of town and the land outside the walls. You cannot build on a house of the town or on the next plots it will build on. Pieces cost nothing yet.

## Buildings

Every house, shop and inn is put together from the art kit in `godot/kit`: walls, floors, posts, beams, doors, stairs and roof slopes on a grid of 2 m cells and 3 m storeys. `kit.json` lists the pieces and the plans (cottage, small house, long house, brick house, shop, inn) as lists of pieces in the order they are built. The pieces are straight. A shader bends each building as a whole from its own seed, so no two lean the same way and the pieces still meet. Close to the camera a house is all of its pieces. Further off than 260 m it is a stand-in of a few dozen triangles with the same outline. A house being built shows the pieces the builders have put up so far.

The people and trolls are the art files in `godot/figures`: a body, a head, two arms and two legs each, with no skeleton. `Figures.cs` bakes each into one mesh and `figure.gdshader` swings the limbs about their joints, so thousands walk at once.

To take a newer kit or newer figures from the art folder, run `tools/sync_kit.sh <path to assets/v1/kit>` or `tools/sync_figures.sh <path to assets/v1/figures>` and then open the project in Godot once, or run `godot --headless --path godot --import`.

## Run it from the code

You need [Godot 4.7.2 .NET](https://godotengine.org/download) and the [.NET 10 SDK](https://dotnet.microsoft.com/download). Open the `godot` folder in Godot and press F5, or from a terminal:

    cd godot
    dotnet build
    godot --path .
    godot --path . -- --seed 2            another world; the same seed always gives the same world
    godot --path . -- --selftest          presses every control, reports, and exits with 0 if all is well
    godot --path . -- --shots shots       saves 30 screenshots of set moments into a folder (add --only world, town, walk or build for one group)

The simulation alone, with no graphics, from this folder:

    dotnet run -c Release --project src/LivingWorld.Run -- run 360       three years, a line every ten days
    dotnet run -c Release --project src/LivingWorld.Run -- follow 30     three days in one family's life, from day 30
    dotnet run -c Release --project src/LivingWorld.Run -- report 480 3  three worlds, each with and without trolls
    dotnet run -c Release --project src/LivingWorld.Run -- crowd 60      how many people a player would see, by hour
    dotnet test -c Release                                               the checks

A year is 120 days: four seasons of 30.

## Where things are

| File | What it holds |
| --- | --- |
| `src/LivingWorld.Sim/World.cs` | The hourly step, a person's day, memory |
| `src/LivingWorld.Sim/Economy.cs` | Stalls, prices, work, carters, choosing a trade |
| `src/LivingWorld.Sim/Town.cs` | Food, families, building, health, the town's purse |
| `src/LivingWorld.Sim/Trolls.cs` | The clan's director, marches, fights, the town's response |
| `src/LivingWorld.Sim/TownPlan.cs` | Streets, house plots, gates, and routes along them |
| `src/LivingWorld.Sim/Map.cs` | Where everyone is, in metres, at any moment |
| `src/LivingWorld.Sim/Frames.cs` | Turns each simulated hour into paths a view can play back smoothly |
| `godot/Main.cs` | Runs the simulation an hour ahead on another thread and plays it back; keys and mouse; the self-test |
| `src/LivingWorld.Sim/Wonk.cs` | The rule that makes a building crooked, shared with the kit shader |
| `godot/Kit.cs` | Reads the building kit: pieces, plans, materials |
| `godot/Houses.cs` | The town's houses from the kit: full pieces near the camera, stand-ins far away, building sites piece by piece |
| `godot/kit.gdshader` | Stands each piece in its place and bends the whole building |
| `godot/Scenery.cs` | The wall, bridges, market, mine, camp and trees, built in code |
| `godot/Player.cs` | The player on foot: a body that walls stop, and feet that find floors and stairs |
| `src/LivingWorld.Sim/Building.cs` | Building by hand: the pieces to choose from, how each jumps to the grid, what may stand where, saving |
| `godot/Built.cs` | Draws what is built by hand, makes it solid, and shows the piece in the builder's hand |
| `godot/Figures.cs`, `godot/figure.gdshader` | The art thread's people and trolls, and how their limbs swing |
| `godot/Crowd.cs` | Every person and troll in sight, drawn in a few batches each frame |
| `godot/Rig.cs` | Camera, sun and moon, rain and fog |
| `godot/Hud.cs` | The panels round the edge of the screen |
| `godot/ground.gdshader` | The whole land painted from position: moor, forest, fields, streets, roads, river |

## Choices that are easy to change

- Buildings are drawn at their true size, so a door is 2 m high. House plots were narrowed from 15 m to 9 m to suit (`PlotWidth`, `StreetGap` and `HouseSetback` in `TownPlan.cs`). The wall still stands 780 m out, which leaves common land between the last street and the stones.
- Which plan stands on which plot is `PlanOf` in `Houses.cs`: shops and tall houses near the market, cottages toward the edge.
- The town starts with about one household in sixty still building its house and with no empty houses, so there is always building to watch (`HomesUnderWay` in `Town.cs`).
- Houses are drawn in full within 260 m of the camera and up to 3.2 million triangles (`DetailDistance` and `TriangleBudget` in `Houses.cs`).

- On foot the player walks at 4.2 m/s and runs at 7.5 (`WalkSpeed` and `RunSpeed` in `Player.cs`), climbs anything up to 0.6 m without help, and is solid only from knee to shoulder, so low things are stepped onto and the head can pass through a low beam.
- Stairs never block the way: you can step onto a flight from the side where it is low and walk under it where it is high.
- Houses within 20 m of the player are solid (`SolidWithin` in `Houses.cs`). Indoors the walls are cut 1.3 m above your floor (`CutAbove`).
- Building by hand uses one grid for the whole world, lined up with north, not with the nearest street. Pieces within 10 m of each other join into one lot, which leans as one building (`Lot.Reach` in `Building.cs`); anything further off starts its own.
- A builder reaches 14 m (`ArmsReach` in `Built.cs`). The town keeps its houses and the next 150 plots it will build on (`PlotsKeptFree`). Building goes up to the fourth floor (`TopFloor`).
- Nothing checks that a piece is held up, so a floor can hang in the air. Each piece already has a price in planks and cut stone in `Building.cs`, which nothing charges yet.
- What is built is kept in `built.json` in the game's own data folder. Delete that file to start with clear ground.

## Known simplifications

- The land is flat. People keep to streets, gates, roads and bridges, but nothing steers round anything else.
- The wall, bridges, market stalls, mine and troll camp are still whole shapes made in code. Only houses, shops and inns come from the kit so far.
- The town grows its own food but needs timber from the north woods and ore from the eastern hills, so a held bridge stops that trade.
- The outside world is one purse of coins that carters trade with.
- Fights are settled as groups when a warband arrives, then acted out.
- Trolls live, work and fight as individuals but have no families or moods yet.
- It always rains.
- The player is a visitor: the simulated people do not see, avoid or talk to them yet, and the player walks through them.
- Doors stand ajar and do not swing.
- The townsfolk do not know about hand-built things yet: they walk through them, and the town's builders could one day reach a plot the player has built on.
- A hand-built building has no far-away stand-in: it is drawn in full at any distance.
- One player and no server. Only what is built by hand is saved; the town starts again on day 1 each time.
