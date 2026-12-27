# Play 10: work is heard of from people and agreed with whoever wants it, not asked of a well

One commit, made on top of play 09 (09-struck-down-check.patch, itself on 4e1daa1). Apply 09 first.

Why: odyssues, 27 Dec 2026, 08:20 UK, with a picture of "Work in Wethermere" opened by F at the well: "asking a well for work?". And 08:24: "cant place stall", with the build menu's stall refused on the market place.

- **The well is a well.** F beside it opens nothing (MainFolk.cs Look; `Hand.Board` is no longer set alone).
- **Anybody tells you what is wanted.** A person's page ("Ask what people here want done") and a household's page at its door ("Ask what their neighbours want done") open "What is wanted in X". Each thing a household wants is a line with what it pays and "Show me their door (42 m)": the arrow then leads to that door (`folk:seek`, kept in `_doorTold` though it is not on the list). Within 6 m the button knocks.
- **Agreed with whoever wants it.** On that page nothing a household wants can be ticked: `Said()` leaves those terms out of the village's box. At the household's own door the same line was in the trade box already (Realm.Terms with a family), and is agreed there. What the village itself wants (Client below 0), rewards, wolves' pay, marches, wanted people, guilds, fines and beds stay on the page as they were.
- **Words.** The list says "Ask anybody in X" or "Ask anybody there" where it said "Ask at the well" (RealmProspects.cs, four lines; MainWild.cs one). These four are the only change in the rules library, and are shown online too.
- **A stall on the market.** A building piece refused on a market place now adds: "A stall of your own there is had from the village: press J and take one (8 planks)." (RealmBuild.cs). The stall in the build menu stays what it was, scenery for one's own ground.
- The play-through helper `Agree("jobs", ...)` goes to the household's door and agrees there when the thing wanted is a household's.

Check (about 2 minutes, from the repository root):

    xvfb-run -a -s "-screen 0 1600x900x24" godot --path godot --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1600x900 --fixed-fps 20 -- --ask-shots <dir> --seed 2

Runs on the final code: --ask-shots lands 2 and 3 exit 0 (9 ok each; land 2 again after the last change); --down-shots land 3 exit 0; --folk-shots land 4 with --fixed-fps 30: 67 ok and 2 FAIL ("3 days from any water", "until the day's work is done"). The same two fail on the code before this patch (run on play 09 alone: 67 ok, the same 2), so they are not from it.

Not for the PC until odyssues says so: they may be playing the build that is there.

For the online client (Dealings.cs, not touched): `ByWell` still gives "F  ask at the well who needs work done" and `Village(Talk.Work)` still lets a household's work be ticked at the well. To match: drop the prompt, leave terms with `Job.Client >= 0` out of the village's Work box, and list them as lines with a way to the door.

Seen by the way, not changed: a weaver offers 3,233 coins for 9 wool (land 2, Whitmoor) and 628 in odyssues' picture, far above what wool goes for. The black spikes in odyssues' second picture look like tree trunks without crowns at night; that is the drawing's.

Not checked: any unit or online test, the other picture runs, Windows.
