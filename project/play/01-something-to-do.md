# play 01: something to do (made on 89d14de)

Apply with `git am --3way play/01-something-to-do.patch`.

What is new for the player
- The game opens with a card: go on, begin a new life, play with others, or watch from the first day. A new life grows a land for 8 years (20 to 60 s) and sets the player down on foot in a village of 25 or more that has work going, chosen by chance.
- A list of what is worth doing near by (click a line, or O, for an arrow). `Realm.Prospects` reads it off needs the land already has: nothing is made for the player, and a test shows the land goes on the same whether it is read or not. Jobs are still agreed in the trade box.
- Space springs aside (it paused before; on foot P pauses now). A club that comes down on the spot leaves an opening: 1.5 s in which a blow does 1.7 times the harm. Blows and springs cost breath.
- Everybody can get better by doing: fighting, felling, hunting, fishing, gathering (`Mastery`, levels 1 to 10, shown on the J page).
- Felling is one real tree, stroke by stroke. F as the axe bites counts double. The tree falls and is gone.
- Sound, for the first time: 16 noises and rain, all worked out in code. No files, no licence, 0 MB. F9 turns it off.

What others should know
- `Fray.Winds` is off unless set, so fights online are as they were. Online, only finding food changes: those who practise find a little more.
- `Settler.Arms` is a new field: old saves open (it starts empty), but an older game and a newer server refuse each other as usual.
- MainFolk.cs, HudFolk.cs, RealmFray.cs, RealmMain.cs, RealmKeep.cs and Player.cs have small hooks only. The rest is in new files: MainFeel, MainFelling, MainOpening, HudFeel, Sounds, LandTrees, RealmMastery, RealmProspects.
- The play-through runs now draw only when they take a picture. `--fight-only` takes 1 minute here instead of over 9. They need `--fixed-fps`.

Checks
- Unattended run: `xvfb-run -a -s "-screen 0 1600x900x24" godot --path godot --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1600x900 --fixed-fps 20 -- --feel-shots <dir> --seed 2` (`--fixed-fps` must stand before the `--`) (about 2 minutes, about 1 of it growing the land). It presses the card's own buttons, fells two trees, fights one troll, and writes all sounds to sounds.wav.
- Passed here: that run on lands 1 and 2, `--fight-only` on land 1, the unit tests for fights, saving, living off the land and the new ones, all 120 online tests. Not run: the whole unit suite, the full long play-through, anything on Windows. Nobody has listened to the sounds: only their shape and loudness were checked.
