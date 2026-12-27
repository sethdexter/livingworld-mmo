# Play 05: a roof of your own, from the first plank to the first morning

Made on 1c363f3. Found by playing that aim through as a new player.

- **Plans** (B): "A hut" (25 planks) and "A small house" (67). One click marks it out, R turns it, and the player walks up and hammers it together piece by piece while the planks last. It stays marked out until the land is closed; F there goes on. Same pieces, rules and cost as building by hand. `src/LivingWorld.Sim/HousePlans.cs`, `godot/BuiltPlan.cs`, `godot/MainRaise.cs`.
- **U splits logs into planks**: one plank a log (a sawyer gets two), 12 a day at most, out of the day's strength. Some villages have no planks for sale. `RealmCleave.cs`.
- **Bed**: F in one's own room makes it, F from 16:00 lies down until 06:00. A hide will do instead of cloth (`Berth.Hide`), since cloth was for sale in none of the villages tried.
- The aim now says which household sells what is lacking, and at what price.
- Bug mended on the way: a stall close by took F from whoever stood in their own room.
- The aims page sits a little higher, off the line underneath.

Check (about 2 minutes, from the repository root):

    xvfb-run -a -s "-screen 0 1600x900x24" godot --path godot --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1600x900 --fixed-fps 20 -- --roof-shots <dir> --seed 1

Runs: --roof-shots on lands 1, 2 and 3 exit 0 (land 2 before log splitting was in, land 3 before the last change to the panel), --feel-shots land 2 exit 0. In the run the player walks by jumps, is given a hide, and is given the last planks after splitting five logs. Where a new life begins differs from run to run even on one land.
Unit tests: Longer, ByHand, Home, Ruin, Doors, Guests and Keeping pass (Home to Keeping before log splitting). Online tests build, not run. Playing alone only: the online panel shows no plans.

Not checked: Windows, whole unit suite, --folk-shots, sound by ear.
