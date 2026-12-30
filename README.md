# Living World

A medieval world shared by everybody in it. A land grows from a few families, whose needs make its villages, fields, trades and roads, and players live among them. The game is multiplayer only: a server runs the land, and every game is a guest of one, also when it opened the land itself.

## Work on it from any computer

    git clone https://github.com/sethdexter/livingworld-mmo.git

Then see [Run it from the code](#run-it-from-the-code). Pull before you start and push when you stop.

| Folder | Holds |
| --- | --- |
| `src`, `tests`, `godot`, `tools` | the game |
| `assets` | the art as it was made; `tools/sync_kit.sh` and `tools/sync_figures.sh` copy it into the game |
| `design` | the design decisions |
| `project` | patches, notes, test runs and screenshots from the work so far, kept as a record |

To play the newest built game on Windows, double-click `Play the game.cmd`: it pulls the code and the newest game from git if there is one, then starts it. `Update the game.cmd` does the same without starting it. The game is on its own branch, `game-build`, put there with `tools/pack_windows.sh` and then `tools/push_build.sh`. Every build also adds its entry to the top of `PATCHNOTES.md`, in plain words for players.

Not in git, because they can be fetched again: the Godot editor and the .NET SDK.

## Play it

Run `LivingWorld.exe` in the `Living World` folder. Nothing needs installing. It goes straight into a shared land: one that is open in the same house, else the one last open on this computer, else a new one, which grows for some minutes first. "Leave this land" leads to the page where you join a land by its address, open one of those kept here to others, or start another. F1 in the game tells how to play, and `tools/Play with friends.txt` how to play together.

## Buildings

Every house, shop and inn is put together from the art kit in `godot/kit`: walls, floors, posts, beams, doors, stairs and roof slopes on a grid of 2 m cells and 3 m storeys. `kit.json` lists the pieces and the plans as lists of pieces in the order they are built.

To take a newer kit or newer figures from the art folder, run `tools/sync_kit.sh <path to assets/v1/kit>`, `tools/sync_figures.sh <path to assets/v1/figures>` or `tools/sync_figures.sh <path to assets/v1/figures_v2>` and then open the project in Godot once, or run `godot --headless --path godot --import`.

## Run it from the code

You need [Godot 4.7.2 .NET](https://godotengine.org/download) and the [.NET 10 SDK](https://dotnet.microsoft.com/download). On Windows, `open-in-godot.cmd` opens the project with the editor and SDK it finds in a `tools` folder beside this one. Anywhere else:

    cd godot
    dotnet build
    godot --path .                                     as a player starts it
    godot --path . -- --new-land                       the same, in a land that has never been
    godot --headless --path . -- --host --seed 3       a server (more words in HostMain.cs)
    godot --path . -- --online 127.0.0.1 --as name     join a server, as somebody else from the same computer
    godot --headless --path . -- --net-check           whether online play works on this computer
    godot --path . -- --together folder                presses the buttons of the "Play with others" page and says what it saw

`tools/shots.sh` takes pictures from the running online game. From this folder, `dotnet test -c Release` runs the checks.

## Where things are

| Folder or file | What it holds |
| --- | --- |
| `src/LivingWorld.Sim/Realm` | The land and the rules of it, with no engine code |
| `src/LivingWorld.Sim` | What the land is built on, and the first walled town (`World.cs`), which only its tests and `src/LivingWorld.Run` still run |
| `src/LivingWorld.Net` | The server (`Host*.cs`), the pages it writes (`Dealings*.cs`), and what goes over the line (`Protocol.cs`, `Visit.cs`) |
| `src/LivingWorld.Server` | The server by itself, without Godot |
| `godot/Main.cs` | Where the game starts: the door, a server or a check |
| `godot/OnlineDoor.cs`, `godot/Sharing.cs` | The page "Play with others", and the server a game runs for others |
| `godot/Online*.cs` | The player in a shared land |
| `godot/Land*.cs`, `Houses*.cs`, `Built*.cs`, `Crowd.cs` | Drawing the ground, the houses, what players build, and people |
| `godot/RealmHud.cs`, `Hud*.cs` | What is written on the screen |

## Elbows and knees

People and trolls near the camera are the art thread's third set of figures (`godot/figures_v3`): forearms hang from
the arms and shins from the legs, and every movement bends them. The figure shader turns a forearm or shin about
its elbow or knee first and then with the limb above it. The set before, with straight limbs, is still there:
start the game with `-- --straight-limbs`, or double-click `Straight limbs.cmd` beside the game.
