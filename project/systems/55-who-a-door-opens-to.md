# 55: who a locked door opens to

Since 52 a locked door opened to its keeper only. Online, where a locked door really stops feet, a guest who had paid for a let bed behind one could not get to it, and nobody could walk into a bar behind one.

## What it does

One rule, `Realm.OpensTo(door, who)`. A door that is not locked, or is broken in, opens to anybody. A locked one opens to:

- **its keeper;**
- **a guest who has paid for a bed behind it tonight** (from paying until the night is over, also if the keeper has gone out since);
- **whoever comes while the house is open** (`Realm.OpenHouse(door)`): there is a bed let or a bar serving in the room behind it, and somebody keeps the door, the keeper about or a host hired for it. That is the same "somebody at the door" that already decides whether travellers and villagers come at all.

Nobody else. They force the lock or break the door in, which is a wrong (54).

What follows from it:

- **An open house is open.** Somebody who is let in takes what lies in an unlocked chest without forcing anything (`Realm.LockedOut(who, keeper, at)` is what `Rifle` now asks). What a keeper would keep from their guests wants a lock of its own, or a room of its own behind a second door.
- Night thieves from the village are as before: they come when the house is shut, and a locked door wants a tool.

## Why no key

A key as a thing made by the smith and handed over was the other way. The host at the door is the truer rule for an inn, it needed nothing new to make or carry, and the server already lets in those who may build in a yard. A key to give to a friend is listed in BUGS.md.

## For the other threads

- `Realm.OpensTo(Door d, Settler who)`: true or false, for somebody coming from outside. From within anybody gets out; that stays the caller's rule, as the server has it.
- `Realm.OpenHouse(Door d)`, `Realm.KeeperOf(Door d)`, `Realm.LockedOut(who, keeper, at)` (true if every way to a spot is a locked door that does not open to them).
- No new numbers.
- On screen (page J): the keeper's locked door says who it opens to; somebody else's locked door says when it opens to you.

## Checked

- New test in `Doors.cs`; with it the other door tests, the inn, bar and quick chest tests: 16 pass.
- Lands with nobody playing are unchanged (seeds 1 and 4).
- Play-through `--folk-shots <dir> --door-only --seed 3` with a bed let behind the locked door; pictures in `55-shots/`.

## Not done

See BUGS.md, lines for 55.
