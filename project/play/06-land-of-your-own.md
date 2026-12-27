# Play 06: land of your own, from finding a strip to the harvest

Made on 23105ee. Found by playing that aim through as a new player.

- **Bug mended:** `GroundAt` offered strips beside a field that `TakeGround` then refused. In Birchcrag, land 1, all 94 spots on offer were refused. It now tries the strip on a sketch of the field (`Realm.RoomBeside`, `Draws`, `Lays`), and offers only what can be had.
- **Where land is:** `Realm.LandFor` finds the ground that is least trouble. The aim names its distance, price, seed, days and yield. With the heart set on land the arrow leads there.
- **Pegs and a line** round that ground, and round one's own until it is sown (`Pegs` in `godot/MainPlot.cs`).
- **F keeps working** the strip until the day or the work is done. When it wants nothing, F lets the days go by until `Realm.LooksUp` gives a reason: work on the land, food nearly gone, no water, poor health, a job due, or a new season. 45 days at most.
- **The field changes as it is worked**, within the hour (`RealmFrames.SeesFields`). A half-worked strip of a player's is sent as two `Strip` entries, online too.
- One's own field and one's own grain are in the list of what is worth doing.
- "The field can grow no further on this side" no longer shows as a prompt.
- "Past you. Strike now" and its bar are down by the health bar, off the other fighter's head. This is in `BodyMarks`, so online too.

Check (about 2 minutes, from the repository root):

    xvfb-run -a -s "-screen 0 1600x900x24" godot --path godot --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1600x900 --fixed-fps 20 -- --land-shots <dir> --seed 2

Runs on this head: --land-shots lands 2 and 3, --feel-shots and --wild-shots land 2, all exit 0. Land 1 passed on d3ed5a6, before the last changes. In the run the player walks by jumps, is given food (up to 60 grain) because 500 coins do not buy a strip, seed and food until autumn, and does not stop to look for more, so it goes hungry by the end.
Unit tests: 32 pass (Plots, FieldAndRoad, LandOfYourOwn, RealmTests, Longer).
Online tests: SharedLand 10 pass. SharedDealings 17 pass, 2 fail: AFineIsPaidOfOnesOwnAccord (line 350) and AGuildIsJoinedAndHelpsThroughTheBox (line 153). Both fail the same way on 23105ee without this patch.

Not checked: --roof-shots, --folk-shots, the other online tests, the whole unit suite, Windows, whether lands with nobody playing are exactly as before (they should be), and frame rate with the new check of ground on foot. Letting days go by and the pegs are for playing alone only.
