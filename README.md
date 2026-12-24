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

## Run it from the code

You need [Godot 4.7.2 .NET](https://godotengine.org/download) and the [.NET 10 SDK](https://dotnet.microsoft.com/download). Open the `godot` folder in Godot and press F5, or from a terminal:

    cd godot
    dotnet build
    godot --path .
    godot --path . -- --seed 2            another world; the same seed always gives the same world
    godot --path . -- --selftest          presses every control, reports, and exits with 0 if all is well
    godot --path . -- --shots shots       saves 14 screenshots of set moments into a folder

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
| `godot/Scenery.cs` | The wall, bridges, market, mine, camp, houses and trees, all built in code |
| `godot/Crowd.cs` | Every person and troll in sight, drawn in a few batches each frame |
| `godot/Rig.cs` | Camera, sun and moon, rain and fog |
| `godot/Hud.cs` | The panels round the edge of the screen |
| `godot/ground.gdshader` | The whole land painted from position: moor, forest, fields, streets, roads, river |

## Known simplifications

- The land is flat. People keep to streets, gates, roads and bridges, but nothing steers round anything else.
- Buildings are whole shapes made in code. They are not yet put together from walls, doors and stairs.
- The town grows its own food but needs timber from the north woods and ore from the eastern hills, so a held bridge stops that trade.
- The outside world is one purse of coins that carters trade with.
- Fights are settled as groups when a warband arrives, then acted out.
- Trolls live, work and fight as individuals but have no families or moods yet.
- It always rains.
- One player, no server, and nothing is saved to disk.
