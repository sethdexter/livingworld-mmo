# 15: on foot in the wider land

Goes on bfca89d (13 and 14 merged). New: `godot/MainFolk.cs` (RealmMain) and `godot/HudFolk.cs` (RealmHud). Hooks in `RealmMain.cs`: one call each in `_Ready`, `Present`, `Do`, `_UnhandledInput` and the HUD's `_Ready`, three arguments to `_crowd.Draw`, a button, and two panels given names so they can be put away on foot. `Hud.WayMark` is now internal.

**Controls.** Tab, or "Walk the land", steps down where the view is looking, or at the nearest place from high up. WASD or a click walks, Shift runs, F does what is nearest, J shows your things and jobs. On foot the panels for the view from above are put away.

**What F does.** Hand in a job; look over a stall; speak to somebody; knock at a door; ask at a well who needs work done; fell a tree. Speaking to somebody offers trade, and robbing, stealing from or killing them.

**Guards.** Those who know the player leave their round, run after them (5.6 m a second: faster than a walk, slower than a run), and take them. They give up at 45 m.

**In the rules.** The board now also offers building on families' own houses, firewood and food for a bare larder: 10 to 28 jobs a day across the land, against 0 to 7 before. One innkeeper no longer opens three inns in a day. `Steal`, `Rob`, `Kill`, `Where` and `GuardsWhoKnow` take the frame being shown, because the view asks for the next hour ahead of time.

**Checks.** The 20 tests of the wider land pass. `-- --folk-shots <dir>` plays through walking, buying, taking a job, felling, a stall, a robbery and an arrest, with eight pictures. In the last run every step passed except the check for the chase, which looked after the guard had already caught the player. I corrected that check and have not rerun it since. The older test suite was not run on 15.

**Choices.** A newcomer brings 500 coins. Rivers stop the player except at bridges; brooks can be waded.

**Known.** Guards in a chase run in a straight line, through houses. Trolls take no notice of the player, and the player cannot fight here yet. Trees and stalls do not stop the player. Nothing is saved to disk.
