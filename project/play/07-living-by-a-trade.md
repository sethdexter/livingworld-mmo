# Play 07: living by a trade, from the first hired bench to a workshop of your own

Made on 0c62879. Found by playing that aim for 14 days as a new player who does only what the list says.

- **What pays:** `Realm.LivingsHere` works out what a day at each craft would leave the player in that village, from what the households there really ask and give. The list and the workshop page (K) say it, with whose bench is idle and what it costs. `RealmLivings.cs` is new.
- **Led all the way:** hire a bench, buy the stuff, work, sell; then buy the gear, set up, put it together, work. F keeps working at a bench as it does on land.
- **The next village:** when nobody here wants more of the goods, the list says who does and how far it is. The same for stuff nobody here can spare, and for work.
- **A workshop is suggested only when it can be paid for**, with food for the days it takes and the first day's stuff. It reckons with the price a thing settles back to, since a miller who set up on one dear day lost money.
- A tool is on the list for whoever has none and works land or a bench (bare hands get little more than half as much done).
- Systems 96: a troll raid on a village nearby stands on the list (`raid.<place>`, from `RaidOn`).
- The bug about long messages: they now stand between the left panel and whatever is open at the right (`HudFolk.Middle`, the online thread's). The bell's own message was not looked at.
- "1 tools", "1 logs" and "1 days" mended in the trade message, the list and the workshop page.

Check (2 to 4 minutes, from the repository root):

    xvfb-run -a -s "-screen 0 1600x900x24" godot --path godot --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1600x900 --fixed-fps 20 -- --trade-shots <dir> --seed 2

Runs on this head: --trade-shots lands 2 and 3, exit 0. 500 coins became 415 and 590. Just before the raid line and the message change, on 3a4f0e6, lands 1, 3 and 5 gave 1,332, 571 and 1,820. The run fails if it did no work or ended with 125 coins or fewer; ending below 500 is not a failure. Where a life begins varies between runs, so the figures do too. The player walks by jumps and takes no other jobs, so some days are idle.
Unit tests on this head: 9 pass (Livings, Ambitions, Feel). Earlier in this work, on 9ae3db0: 24 pass, also OwnShop, HiredBench, Plots, Workshops and Guilds; online SharedFights 24 pass; --land-shots land 2 exit 0. Those were not run again after the later changes.

Asking what to do takes 1 to 15 ms for the two lists together on the cloud machine (villages of 12 to 65 families, measured before the last changes; not compared with before this patch). Online the server does that for every player.

Not checked: --feel-shots, --wild-shots, --roof-shots, --folk-shots, the whole unit suite, the other online tests, Windows.
