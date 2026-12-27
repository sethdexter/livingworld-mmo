# 57: a roof the land knows of

Until now the land knew the squares, walls and doors of a house built by hand, but not its roof. Four walls open to the sky were as warm in winter, and as safe for a chest, as a finished house. Villagers already feel their roofs: a leaking one burns more wood and makes them ill in winter (`Leaks` in RealmStuff.cs). Now a played person's house does too.

## What it does

- **What is over each square is read off the pieces:** `Realm.RoofsIn(lots)` gives the squares with a roof piece at any height, or a floor upstairs, over them.
- **It is told to the land with the rest:** `Realm.SetBuilt(who, cells, shut, doors, roofed)`. Left out, nothing is asked about roofs and everything is as before.
- **A roof is one more side of a room.** A room was as shut as the share of the way round it that is wall. Where roofs are told, the sky over each square of the room is one more side, shut where something is over it. So walls with no roof keep the wind off a small room and little off a big one. `Realm.Walled` gives the share as before; `Realm.RoofOver(keeper, at)` gives how much of the room is covered.
- Everything that asked how shut a room is follows without more rules:
  - **Winter nights:** the logs a night by the bed takes, and how deep the cold bites without them.
  - **A chest:** how hard it is to come at by night.
  - **A locked door:** it only stands in the way while the room has a roof. Over a wall with none, nobody needs the door.
- The page by the bed says whether it stands under a roof or open to the sky, and a cold night without one says so.

## Numbers

None new. The roof counts as sides of the room, square for square.

Measured in the play-through (seed 3, the prototype's two-storey hut with a hearth): under its roof the room is 92% shut and a winter night takes 1 log; with no roof the same walls make 58% and 2 logs. Without logs the cold takes 4 under the roof and 5 without.

## For the other threads

- **Prototype thread:** `TellBuilt` in RealmBuild.cs passes `Realm.RoofsIn(_built.Lots.All)` as the fifth argument of `SetBuilt`. Until it does, nothing changes on screen.
- **Online thread:** the same in `HostYards.TellLand`.
- `Stead.Covered`, `Stead.RoofSaid`.
- The play-through is the bed one: `--folk-shots <dir> --bed-only --seed 3` (script /home/user/bedshots.sh). It tells the land the hut's roof, then says it is gone; the hut on screen stays as it is, so the two pictures differ only in the words.

## Pictures

- `57-shots/01o-under-a-roof.png`
- `57-shots/01p-open-to-the-sky.png`

## Checked

- Two new tests in Home.cs (the rule, and reading roofs off pieces). With the home, door, wall, chest, guest and saving tests: 35 pass.
- Lands with nobody playing are unchanged (seeds 1 and 4).
- The bed play-through, seed 3. Its fight part at the end fails as before after a piece that ends in winter (in BUGS.md).

## Not done

See BUGS.md, lines for 57.
