# 21: fighting trolls on foot

Apply on 67b94bf (`git am`). New files `Realm/RealmFray.cs` and `godot/RealmFray.cs`; changes in `RealmPlayer.cs`, `RealmTrolls.cs`, `godot/MainFolk.cs`, `godot/HudFolk.cs`. Nothing in `RealmMain.cs`.

## What it does
- The blows are the ones in `Fray.cs`, unchanged: reach, timing, the shield, no mending in a fight.
- **Each troll decides for itself** (`Realm.Nerve`): its clan's hunger, its own nature, its wounds, how many mates are by it, how strong the player looks, guards near by, what the player visibly carries, and how many of its clan the player has killed. At its own camp it has nowhere else to go. Wounded or left alone, it may break off. One closer than 3.4 m always fights back.
- **Dead trolls**: a killed troll leaves its clan for good and gives up its share of the clan's coin. Places within reach of that clan pay for it at the well, more the more afraid they are, never more than is in the chest.
- **Beaten**: trolls take food as they are hungry, and some coin. The player comes round by the nearest place's well with 20 health. Wounds mend by the hour.
- **Arms**: everybody has a felling axe. A family with a smith makes a spear, hammer, pick, maul, or sword and shield out of its own iron and wood, priced from those and the smith's time.
- Keys: G takes up the next thing, V or a click strikes toward the pointer, right mouse or Ctrl raises the shield. J also lists what is in hand.

## Limits
- Only troll warriors fight on foot; foragers go about their day.
- Townspeople do not yet join in beside the player blow by blow. Guards near by only count in the odds.
- A raid's outcome is settled at dawn, so killing raiders during it does not change what the rest carry off.

## Also: guards go round houses
A guard giving chase runs straight only if nothing solid stands between, and otherwise by the lanes (`Realm.Way`). They cannot take hold of the player through a wall.

## Checked
The 26 tests of the grown land pass, one of them new; the older town's tests were not rerun, because none of their files changed. Godot builds with 0 errors. The whole folk play-through passed before the guard change, and the fight-and-chase part passed after it: the guard took no step inside the house. `--fight-only` after `--folk-shots <dir>` plays just that part, in about half a minute. In one run the player won with a spear at 32 health, in the others the trolls won. Seen from above in pictures at the camp, not on the PC.
