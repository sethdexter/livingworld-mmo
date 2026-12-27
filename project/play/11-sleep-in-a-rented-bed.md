# Play 11: a bed that is paid for is gone to and slept in

One commit, made on top of play 10 (which is on play 09, on 4e1daa1). Apply 09, 10, then this.

Why: odyssues, 27 Dec 2026, 09:11 UK: "you can rent a bed but cant sleep in it". Until now a rented bed worked by itself each night wherever the player stood; only a bed of one's own could be lain down in (F, MainRaise.LiesDown).

- At the door of the household whose bed the player pays for, the prompt says "F  knock at the X family's door, where your bed is", and their page has "Your bed is here, for N coins a night" with **Go in and sleep till morning**. From 16:00 to 05:00 that lets the hours pass until 06:00 (`folk:sleep`, the same hours as a bed of one's own); earlier it says it is too early.
- The page about oneself (J) and the page of beds say "Go to their door of an evening to sleep till morning", with "Show me the way": the arrow leads to that door.
- The words on taking a bed now end "Go to their door of an evening to sleep till morning." (RealmTerms.cs, the one change in the rules library; shown online too.)
- Nothing in the rules of a night is changed: the bed still counts wherever the player is at night, and costs the same.

Check (about 2 minutes, from the repository root):

    xvfb-run -a -s "-screen 0 1600x900x24" godot --path godot --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1600x900 --fixed-fps 20 -- --bed-shots <dir> --seed 2

Runs: lands 2 and 3, exit 0, 8 ok each (a bed taken at the door, the arrow from 47 m off, nobody lies down at noon, in at 19:00 and it is 6:00 the next day, health 87 to 100, the night paid for).

For the online client: nothing of this is online. To match, the trade page of the household with Me.Bed needs the same line and a knob that asks the server to let that player's night pass; how a night passes for one player among several is yours to settle.

Not for the PC until odyssues says so. Not checked: any unit or online test, the other picture runs, Windows.
