# 29: land and beasts of your own

On top of 93996af. `git am 29-land-and-beasts.patch`. Nothing in RealmMain.cs changes.

**Sim** (`Realm/RealmHolding.cs`): `Holding` is what a played person has in one village: `Strips`, `Beasts`, `Oxen`, a heap (`At`, `Has`), a purse for hired hands.
- `GroundAt` / `TakeGround` / `LeaveGround`: a free strip, one more at the side of a field, or new ground. Those who plough there refuse somebody they shun, or who has more than a spring's ploughing. A family that wanted the ground asks to be paid.
- `TillHere`: a spell is a quarter of a day; four and the day is done. Clearing, ploughing with real seed, weeding, reaping, by the same numbers as families. Two springs unploughed and the strip is lost.
- `Lends` / `Borrow`: neighbours' oxen for a day. Each asks for the wear and their own delay, less what the borrower's oxen save them.
- `TurnOut`, `Lead`, `BreakIn`, `Unyoke`, `Butcher`, `Mind`: beasts on the village's grass. Whole beasts are born, stray and die. When hay is short the village asks for what each costs the others, and takes a beast if it is not paid.
- `MakeCart`, `Hitch`, `Unhitch`: 600 kg more. `Settler.Limit` replaces `Labour.CarryLimit` for the pack. Beasts walk on a rope (up to 4) and weigh nothing in the pack.
- `SeekHands`, `FillPurse`: in the morning people choose this work or somebody else's by what it pays.
- `Croft.Holder` is set and `Family` stays -1 on a played person's strip: use `Croft.Free` to ask whether anybody has it.

**Frame**: `Strip.Family` is -2 for a played person's strip; `Herd.Family` is -2 for their oxen and the beasts they mind.

**Screen** (`MainLand.cs`, hooks in `MainFolk.cs`): L opens land and beasts, F works the strip or minds the herd. Beasts on the rope, ox and cart, and the heap are drawn by `Train`.

**Checked**: the 94 land tests, 8 of them new. Two lands nobody plays in are identical to 28 after 12 years. Saves from 27 and 28 open and go on. Play-through passes.
**Not run**: the older town's tests. After the play-through only three texts on the land page changed.
**Known**: ploughing shows on the field the next morning. Hungry neighbours do not steal from the heap yet (trolls do). Hired people do not weed.
