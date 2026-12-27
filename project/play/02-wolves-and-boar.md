# play 02: wolves and boar (made on 3a21b20)

What is new when playing alone:
- Wolf packs live in the woods on the same game that hunters and trolls take. They breed in spring, split when too many, starve where the game is gone. Winter hunting is poor, and then they take beasts at grass, those nobody minds first. A carcass lasts them days.
- A village that has lost beasts pays for dead wolves out of its treasury; its own hunters go after them too. "Worth doing here" names the pack and the pay, and the reward is taken at the well.
- On foot: a hungry pack, or one at night, comes for you, three at a time while the others go round. Fed wolves keep away by day. As they fall they lose heart. People near you put them off. You hear them at night.
- H in or near a wood finds boar tracks and an arrow follows them. Most boar charge, some bolt. Step aside and strike as it goes past. 7 meat, 2 hide, and it is that much less game. With no boar within 700 m, H is the old wait.
- Struck down by wolves: they have the meat and fish in the pack, nothing else.
- At night, whoever is on foot sees what is close about them (Rig.OnFoot, one light). Before, it was too black to fight.

Where: RealmWolves.cs (rules), MainWild.cs (view), `Breed` in Fray.cs (numbers for each kind; a troll's are the old ones). Small hooks in MainFolk.cs, RealmFray.cs, MainFeel.cs, RealmMain.cs, Rig.cs, RealmKeep.cs, Sounds.cs.
`RealmOptions.Wolves` is off by default, so servers and old tests have the same lands as before. RealmMain turns it on, also for a saved land, which gets its wolves the next day.

Checked: unattended run on lands 1 and 2 (exit 0), the play 01 run on land 2 (exit 0), 34 unit tests (Wild, Feel, Fighting, LivingOffTheLand, Keeping; one failed, was fixed, and it and the fight tests rerun), 120 online tests. With wolves, four lands had about 6% fewer people after 8 years, 7% after 10 (they vary as much as that by themselves).
Not checked: Windows, sound by ear, whole unit suite, the long play-through.
Known: the ground under trees is still nearly black after 21:00. All numbers are Claude's choices.

Run without a person, about 1 minute:
`xvfb-run -a -s "-screen 0 1600x900x24" godot --path godot --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1600x900 --fixed-fps 20 -- --wild-shots <dir> --seed 2`
