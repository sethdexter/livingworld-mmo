# Play 04: what to work towards

Made on 643ab05 (base.bundle head at 16:10 UK, 26 Dec 2026).

**Longer aims.** Key I, or a click on "In the long run" under "Worth doing here", opens a page with six things a life can come to: a roof, a field, a trade and workshop, a business, a name in a village, being feared by trolls. Each shows what is done, the next step with real numbers, and what follows. Clicking one keeps it in sight. A finished step is told once, with a sound.
- `src/LivingWorld.Sim/Realm/RealmAmbitions.cs`: `Realm.Ambitions(who, at)` reads it off what the player has and has done. No reward is given and no rule of the land changes. New on Settler: BoarKilled, WolvesKilled, TrollsKilled, Done, HeartOn (kept in saves; older saves start at none).
- View: `godot/HudAims.cs`, `godot/MainAims.cs`; small hooks in HudFeel, MainFeel, MainFolk.Open, HudFolk (help line), RealmFray and RealmWolves (counting).

**Trunks.** `solid.gdshader` has a `sight` uniform, set only on the trees' own material (`Land.Sees`). A trunk between the walker and the camera thins out there; foot and shade stay. Also set in OnlineMain.

Check (about 2 minutes each, from the repository root):

    xvfb-run -a -s "-screen 0 1600x900x24" godot --path godot --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1600x900 --fixed-fps 20 -- --feel-shots <dir> --seed 2

and the same with `--wild-shots`. Both: exit 0, nothing failing on land 2. (Feel ran before two last wording changes on the page.) 28 unit tests pass (Longer, WildBeasts, Fighting, Feel). The online tests build but were not run.

Not checked: Windows, the online view, whole unit suite, playing an aim right through.
