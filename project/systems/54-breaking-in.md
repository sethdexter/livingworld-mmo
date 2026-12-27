# 54: breaking in is a wrong

Asked by the online thread: breaking in somebody's door was no crime, even if seen, because the law knew only theft, robbery and killing.

## What it does

- **A fourth kind of wrong:** `CrimeKind.BreakingIn` ("breaking in"). It covers a door broken in (`BreakDoor`) and a lock forced on a door or a chest that is somebody else's (inside `Rifle`). A keeper breaking their own door does no wrong.
- **Worth what the damage costs to make good,** reckoned by the land at the prices of the nearest village: a lock is a tool's worth of iron and the smith's quarter day (`Realm.LockWorth`), a broken door the plank and the quarter day of mending (`Realm.MendWorth`), a locked door broken in both.
- **Seen, told and known like a theft.** The land remembers the damage on the door or chest (`HarmedBy`, `Harm`) until the caller reports it with whoever could see: `Realm.BrokeIn(who, at, saw)`. From there it is a `Wrong` like any other: those who saw may tell, a guard who saw tells at once, the news travels with carts, households that saw shun, guards look for the face or the clothes.
- **Made good the same way.** When the guards have them (`Arrest`) they pay the fine; the keeper gets what the damage costs, the village the rest.

## Numbers

Fixed by me: the town's fine for breaking in is 50 on top of twice the damage (a theft's is 100 on top of twice what was taken), and to those who saw it weighs as a theft does (`Justice.Weighs`), so they tell as readily and the news goes as far.

The telling and news rules used the kind's place in the list as its weight (theft 0, robbery 1, killing 2); they now read `Justice.Weighs`, which gives the same three numbers, so nothing changes for the old kinds.

## For the other threads

- `CrimeKind.BreakingIn` is the fourth value (3). `Justice.Names[3]`, `Justice.Fine[3]`, `Justice.Weighs`.
- `Realm.BrokeIn(who, at, saw)` returns `Deed?`: null if they did nothing of the kind within 30 m that is not told yet. Call it after `BreakDoor`, or after a `Rifle` that went through a lock, beside the `Wronged(CrimeKind.Theft, ...)` for what was taken. `Deed.Coins` is 0; `Say` is "A guard saw you." and the like. One wrong per keeper harmed.
- `Realm.HarmDone(who, at)`: what is remembered and not yet told, by keeper. `Door.HarmedBy`, `Door.Harm`, `Chest.HarmedBy`, `Chest.Harm`.
- `Realm.Wronged(CrimeKind.BreakingIn, who, keeper, at, value, saw)` also works directly, if a caller reckons the value itself.
- `RealmFrames.Onlookers(at, hourPart, shown)`: who of the land could see a spot, for wrongs done to nobody of the land's own. The view's "Break it in" button on somebody else's door now reports the wrong with it.

## Checked

- New test in `Doors.cs`: forcing the lock on the way to a chest and breaking the door in are two wrongs worth the lock and the mending; told once only; the fines paid on arrest, the keeper made good, no coin made or lost; a keeper's own door is no wrong.
- With it the other door tests, the quick chest tests, the law, guise and saving tests: 14 pass.
- Lands with nobody playing are unchanged (seeds 1 and 4).
- No play-through and no pictures: nothing on the screen changes for somebody playing alone, since there is no other player's door to break.

## Not done

See BUGS.md, lines for 54.
