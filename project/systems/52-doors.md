# 52: a door that shuts

Since patch 47 the land knew walls, but a doorway was open ground: anybody walked through, the wind too. The house kit has had door pieces all along (`wall_timber_door`, `wall_stone_door` and the others); the land now knows them.

## What it does

- **A door is a wall with a way through for those it opens to.** The builder says where doors stand, as it says where walls stand. To the weather and to everybody the land moves, a whole door is a wall: the room behind it counts as walled all round (`Realm.Walled`), villagers walk round the house and not through it, and a door across somebody's way to the well shuts them in exactly as a wall does (they are warned before, and pull it down).
- **A door alone keeps nobody out.** Anybody may lift the latch. It hides what is inside a little more, because the room is whole.
- **A lock.** A smith in the village fits one, out of a tool's worth of their own iron, for the same price as a chest's lock. With every door of a room locked, nobody gets to a chest inside without a tool: hungry neighbours, a household owed for a way, another player. Whoever gets through forces the lock, which is then gone; the door stays whole.
- **Broken in.** Trolls who break a chest open break the door in first. Another player can break a door in with a tool and a quarter of the day. A broken door is open ground again until its keeper mends it: one plank, a tool, a quarter of the day. A lock it had is gone.
- A door kept through a rebuild keeps its lock; a door taken out takes it along. Doors, locks and damage are saved with the land.

## Numbers

Fixed by me, easy to change: a lock on the door counts 0.4 against a night visit, the same as a lock on the chest, and both together never make a chest more than 95% safe; mending takes 1 plank and a quarter of the day; breaking in takes a quarter of the day.

Everything else comes from rules that were there: the smith's price (their tool's price plus their time), the room reckoning of 48, the ways of 45, the thieves and trolls of 46.

## For the other threads

New in `Realm` (file `Realm/RealmDoors.cs`), each taking the Settler and a spot and checking nearness itself (3 m):

- `Realm.DoorsIn(lots)` (static): the doors at ground level worked out from the pieces, in the shape `SetBuilt` wants. Outer door pieces only, not a partition's doorway.
- `SetBuilt(who, cells, shut, doors)` and `WouldBeInTheWay(who, more, shut, doors)`: a fourth argument. Left out, nothing changes.
- `DoorOf(who, at)`, `DoorAt(at)` (whoever's), `DoorsBefore(keeper, at)`, `LockedIn(keeper, at)`.
- `DoorLockOffer(who, at)`, `FitDoorLock(who, at)`, `WhyNotMend(who, at)`, `MendDoor(who, at)`, `BreakDoor(who, at)`.
- `Door`: `A`, `B`, `Middle`, `Locked`, `Broken`, `BrokenOn`, `Word`, `WordOn`. `Stead.Doors`. `Realm.DoorsBroken`.

**To switch it on in the game** one line each: where the view calls `SetBuilt(_self, middles, shut)` in `RealmBuild.TellBuilt`, and where the server does in `HostYards.TellLand`, pass `Realm.DoorsIn(lots)` as the fourth argument; the same for `WouldBeInTheWay`. Until then no door exists in a played land and everything is as before.

On screen (page J, `MainHome.cs`): standing at one's door shows it, the smith's offer, and mending when broken; at somebody else's door, breaking it in. Buttons `folk:doorlock`, `folk:doormend`, `folk:doorbreak`.

## Checked

- Tests `Doors.cs` (4): a door shuts the room and a lock makes the chest safer; a locked door is forced with a tool, a broken one stands open until mended; a door is a wall to the neighbours; doors are read off the pieces.
- With them the wall, home, chest, inn and bar tests it touches.
- Lands with nobody playing are unchanged (seeds 1 and 4).
- Play-through `--folk-shots <dir> --door-only --seed 3`, pictures in `52-shots/`.

## Not done

See BUGS.md, lines for 52.
