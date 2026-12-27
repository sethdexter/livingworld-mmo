# 64: settled between them

Since 56 a player who was robbed, struck down or broken in on by another player can tell a village, and the other is then looked for, fined and kept away from there. Nothing ever took that back but an arrest. Two players had no way to make it good between themselves.

## What it does

- **The one it was done to, standing by the one who did it, calls it settled** (`Realm.Forgive(harmed, by)`). Only the harmed can say it, and only hand to hand.
- **What passes between them first is theirs to agree:** coins or goods from hand to hand, as much or as little as the harmed will take. `Realm.HarmDoneTo(harmed, by)` says what was taken or broken, as a measure.
- **What the land knew of only through the harmed is over.** No village looks for the other for it any more, fines them or keeps away from them.
- **What people of the land saw with their own eyes stays their village's matter.** Its own fine for the peace broken stands and those who saw still keep away, but nothing is owed for the loss any more, and an arrest pays nothing back to the harmed, who has settled.
- A killing can be forgiven like anything else where nobody of the land saw it.

## Numbers

None new. A village's fine is `Justice.Fine` as before; forgiven, twice the value of the harm is no longer added to it.

## Choices Claude made

- The price is not fixed by the land. The harmed decides what is enough, so a player can also forgive for nothing, or take the coins and not forgive: that is between the two of them.
- It is over everywhere at once, as after an arrest. Word of it does not travel from village to village.

## For the other threads

- **Online: this needs you.** Nothing shows until a player can do it: an action for the harmed when they stand by another player, calling `Realm.Forgive(harmed, by)`, which returns `(Over, Stays, Say)` with words for the harmed; `Realm.HarmDoneTo(harmed, by)` for a line that says what was taken. `Wrong.Forgiven` is new; `WrongsDoneTo` leaves forgiven wrongs out, so `TellOf` no longer tells of them. Both players are touched.
- **Prototype:** nothing to wire; alone on the PC there is no second player.

## Checked

- New test in Complaint.cs: a robbery nobody of the land saw, told to the village, paid back and forgiven, is gone; the robber cannot forgive themselves, nor the harmed from afar; a theft a villager saw as well keeps the village's fine of 100 without the 100 for the loss, stays through saving, and an arrest then pays the village and not the harmed; no coin made or lost. With the law, disguise and breaking-in tests: 7 pass.
- Lands with nobody playing are unchanged (seeds 1 and 4).
- No play-through: nothing on the screen changes.

## Not done

See BUGS.md, lines for 64.
