# Play 09: a check that whoever is struck down comes round and can walk and act

Made on 4e1daa1, one commit. It changes nothing a player sees. It does NOT mend what odyssues reported on 26 Dec 2026, 21:39 UK ("cant move after you die"): that could not be had again here, alone, in any of the cases below. Waiting for odyssues to say what killed them and whether they played alone.

- New run `--down-shots` (godot/MainDownShots.cs): a new life is struck down by one troll, by wolves, and by a troll at its camp; each time it must come round, walk by the W key (keys are sent as a person presses them), walk to a click and open a page. Then it is set down beside the well of every living village and must walk off in some direction. Wolves that do not bring the player down in a minute print SKIP, not FAIL.
- Unattended plays begin in the same village every time: village `seed % fit`, or `--start n` (MainOpening.cs). Before, every `--*-shots` run began somewhere by chance, because `_shots` is null while "Begin a new life" is pressed.
- RealmFray.ComeRound and MainWild.ComeRoundFrom set the player down through one function, `SetDownBy`.

Check (about 3 minutes, from the repository root):

    xvfb-run -a -s "-screen 0 1600x900x24" godot --path godot --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1600x900 --fixed-fps 20 -- --down-shots <dir> --seed 3

Runs: lands 2, 3, 5 and 7, exit 0 (land 3 on the final commit but one line of wording; 20 ok). 44 villages in all, none holds the player fast.

Looked at and found sound alone: ComeRound when struck by a troll, wolf or boar; blows stop once the player is down; the spot by the well. Not tried: dying on a horse, with time paused, indoors, during a raid stood against with a village, and playing with others (there the server lets the player up, HostFray.Rise).

Seen by the way: alone, trolls take a share of the coins and the food, wolves the meat. odyssues' rule of 24 Dec is that a killed player drops everything they carry. Not changed here.

Not checked: the other picture runs, any unit or online test, Windows.
