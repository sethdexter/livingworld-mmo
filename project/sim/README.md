# Living world simulation (step 1)

One town of 10,000 people, its farms, two bridges and a troll clan, simulated hour by hour with no graphics. Plain C#, no game engine, one continuous map.

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). From this folder:

    dotnet run -c Release --project src/LivingWorld.Run -- run 360       three years, a line every ten days
    dotnet run -c Release --project src/LivingWorld.Run -- follow 30     three days in one family's life, from day 30
    dotnet run -c Release --project src/LivingWorld.Run -- report 480 3  three worlds, each with and without trolls
    dotnet run -c Release --project src/LivingWorld.Run -- crowd 60      how many people a player would see, by hour
    dotnet test -c Release                                               the checks

A year is 120 days: four seasons of 30. The seed is the last number of `run` and `follow`; the same seed gives the same world.

| File | What it holds |
| --- | --- |
| `World.cs` | The hourly step, a person's day, memory |
| `Economy.cs` | Stalls, prices, work, carters, choosing a trade |
| `Town.cs` | Food, families, building, health, the town's purse |
| `Trolls.cs` | The clan's director, marches, fights, the town's response |
| `Map.cs` | Where everyone is, in metres, at any moment |

## Known simplifications

- People walk in straight lines. There is no terrain or pathfinding.
- The outside world is one purse of coins that carters trade with.
- Fights are resolved as groups at the moment of arrival.
- The town grows all its own food, so a held bridge raises prices only a little.
- Trolls live, work and fight as individuals but have no families or moods yet.
- Nothing is saved to disk.
