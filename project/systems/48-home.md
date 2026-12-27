# 48: a bed and a hearth in a house of one's own

Patch `48-home.patch`, made on 77320c8 (47 merged). New: `Realm/RealmHome.cs`, `godot/MainHome.cs`, `tests/LivingWorld.Tests/Home.cs`. Touched: `RealmKeep.cs` (the night), `RealmChest.cs` (`Within` now asks `Walled`; `KeeperAbout`), `MainFolk.cs`, `MainChest.cs`.

## What it does
- **A bed** is made on a square the player has built on: 4 planks, a length of cloth for the tick, a tool, a quarter of the day. **A hearth**: 8 dressed blocks and a plank. One thing to a square (bed, hearth or chest).
- **Night**: who was last seen within 30 m of their own bed sleeps in it. Nobody is paid (a rented bed stands empty that night) and a wound mends as in any bed, unless they are hungry. Away from home all is as before: a rented bed, the sky, or a fire in the open.
- **Winter**: the bed is as warm as the room and the fire make it. A fire in the open takes 3 logs. Round a bed the walls spare some (the room reckoning of 47: how much of the way round the room is wall, a doorway open), and a hearth with no wall between it and the bed spares more: 3 logs on a bare floor, 2 in a walled hut, 1 with a hearth in it. Logs come from the pack, then from the player's chests within 6 m of the bed. With too few logs nothing is burnt, the cold takes health (8 on a bare floor, about 4 in a walled hut) and the bed does not mend.
- **The chest**: who slept at home last night counts as about, so night visitors think twice (as when seen by it that day).
- Water is not on the table at home as at an inn: the well has to be near, or the skin full.

## For the other threads
Every action is a Realm method taking the Settler and a Point, and checks floor, wares, day and nearness (3 m) itself:
`WhyNoBed`, `MakeBed`, `BreakUpBed`, `BedOf`, `WhyNoHearth`, `MakeHearth`, `BreakUpHearth`, `HearthOf`; to show: `OwnBeds`, `Hearths` (`Berth`, `Hearth` with `Keeper`, `At`, `LitOn`), `Walled(keeper, at)`, `HearthBy(bed)`, `LogsANight(bed)`, `LogsInReach(bed)`, `SleepsAt(who)`, `KeeperAbout(chest)`; on the Settler `SleptHomeOn` and `NightWord` (the morning's sentence). `Night` has two new values at the end, `Home` and `Cold`.
- Prototype thread: the build menu's `bed` and `fireplace_stone` pieces could call `MakeBed` and `MakeHearth` as `chest_ironbound` calls `MakeChest`. Until then they are made on page J, and `DrawHome` draws them with those two kit pieces.
- Online thread: beds and hearths are not in the frames; the view reads `OwnBeds` and `Hearths` from the land. Where a player sleeps follows `Settler.Stood`, which your `Drink` calls keep.

## Checked
- `Home` tests (4) pass, with Walls (4) and the quick Chests tests: 11 on 77320c8.
- Nobody playing, seeds 1 and 4, 30 years: identical to 45 to 47 (1,356 and 741 people).
- `--folk-shots <dir> --bed-only --seed 3` (script `/home/user/bedshots.sh`): a bed in the prototype's hut of 67 pieces by Penwood; 88% of the way round the room is wall; a summer night mends 25 and costs nothing; winter without logs takes 4 (8 out of doors); with logs 2 are burnt, with a hearth 1; a night 300 m off burns 3 in the open. Pictures in `48-shots/`.
- The same run ends with exit 1: the old fight part after it finds no troll warrior out in winter (in BUGS.md).

## Fixed numbers, chosen by Claude
30 m to sleep at home; 6 m to fetch logs; walls spare up to 35% of the logs with an open fire and 70% with a hearth, and keep off up to 60% of the cold; the costs above.

## Not done
- A roof: the land does not know of one, so walls alone count.
- Lodgers in a player's spare bed, and villagers building beds and hearths this way (their houses still count beds by design). Villagers already burn wood every day and fall sick when cold (RealmLives, Family.Cold), by a reckoning of their own, not this one.
- Doors that shut.
