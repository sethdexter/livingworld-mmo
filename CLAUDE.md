# Rules for work on this game

- Owner's rule, 28 Dec 2026: "everything needs to be visible from now on as part of the implementation". A feature is not done until it shows on screen in the online game: the pose, the thing in the hand or on the map, for the player and for other players. Rules that show only as text or pages are unfinished and are reported as unfinished.
- Prove it with a picture from the running online game before calling it done: `tools/shots.sh <godot> <dir> --<scenario>` (about a minute; `YEARS=16` for a grown town). Scenarios live in godot/Online*.cs; drawing is off except while `snap` takes a picture, so do not switch it on yourself.
- The game is multiplayer only: new work goes into src/LivingWorld.Net and godot/Online*.cs. There is no play-alone side any more.
- `enum Does` (src/LivingWorld.Net/Folk.cs) is sent in 6 bits: the first 32 values in the first byte, from Sneak on with a bit in the byte that follows (up to 64). Any change to what is sent needs a new Protocol.Version.
