# Patch 26: the land is kept

On top of 58dfaa1. Made with `git format-patch`, so `git am` takes it.

**What it does.** The wider land and the player are saved, and the game opens where it was left: hour, view, speed, the player's place, pack, job, stall, bed, crimes, everything. A saved land goes on exactly as it would have.

**Files**
- `src/LivingWorld.Sim/Keeping.cs` (new): `Kept` (land, frame on show, player, view), `Keeping.Write/Read/Save/Load/SetAside`. It follows what refers to what, so new things the simulation remembers are saved without listing them.
- `godot/RealmKeep.cs` (new): when to save and open. Hooks in `RealmMain.cs` (`_Ready`, `_Process`, "new", one button "Another of your lands") and `MainFolk.cs` (the play-through).

**When it saves.** On closing the window, on "A new land" and "Another of your lands", and every 3 minutes (`KeepEvery`). Each land has its own file, `user://lands/land-<seed>.land`. The last save before it is kept as `.older`.

**If a file is bad.** A checksum finds it. The older save is opened instead and the player is told. If neither can be read, both are renamed `.unreadable`, not deleted, and a new land with another seed begins.

**Later versions.** Added fields are fine: lists start empty, numbers at zero. If zero is wrong for a new field, or an old field changes its meaning or type, raise `Keeping.Version`: older saves are then set aside, not opened. New fields in the simulation may hold this library's own types, plain numbers, text, arrays, `List`, `Queue`, `HashSet`, `Dictionary` and tuples. Anything else (a delegate, a `SortedSet`) makes saving fail with a message that names it, and the tests catch it.

**For your runs.** `--folk-shots`, `--realm-shots` and `--realm-fps` neither open nor leave a save. Any other start does. With `--seed N` it opens land N if it was saved. For a clean start on the PC, move `user://lands` away.

**Not kept.** A fight in progress (the player is there, the trolls start from where the simulation has them), guards in mid-chase, an open page.

**Cost.** Land after 6 years: 6 MB, 0.17 s to take down, on the main thread, so a short hitch every 3 minutes; packing and writing run beside the game. After 20 years (1,527 people): 14 MB, about 0.25 s.

**Checked**
- New tests `KeepingTests.cs` (3): two seeds, saved with a bed, stall and theft in hand, then 60 days on each side, compared byte for byte three times; damaged, cut short and missing files.
- By hand: four seeds up to 20 years old, about 25 days on, byte for byte the same.
- The land, house and fighting tests: 77 pass. The older town's tests were not run.
- Whole play-through: exit 0, now with a save and reopening in it, 309 people in the same places 30 hours later.
- Real starts and exits, without a picture: save by the clock, close, reopen, new land, back to the first, one and both files damaged.
- Not tried: closing the window on the PC itself.
