# 38: a day at somebody's bench, and calling a craft together

On top of 708d08f.

## In play (K, the workshop page)
- With no workshop where you stand, the page lists benches in the village that stand idle today and what their owners want for the day. "Hire it for today" pays them. The bench is at their door, and F works at it like your own. The next day you pay again, if they still do not need it.
- The price is what families pay each other: the wear, and part of what the bench saves over making shift. Fellows of your guild ask only the wear. Somebody of the same craft refuses while more is made than sold.
- At a finished workshop of your own, in a craft with no guild around that market: "Call them together". Each family of the craft reckons as it would anyway, with you counted in. It begins if two or more families would join. Otherwise you are told how many would.

## Rules
- `Realm.BenchesToHire(who, at)`, `HireBench(who, at, family, job)`: a `Bench` with `Lent` set to the family and `PaidOn` to the day. Its `Gear` is the family's own set, so it wears, and they cannot use it that day. It cannot be sold, does not count for joining a guild, and goes back when the family is gone or sells it. `LeaveShop` gives it back.
- `Realm.CallGuild(who, at)` returns (guild or null, families who would join, families in the craft). You must stand at your own finished workshop.
- `BenchFor` now uses the same `LendsFor` reckoning. Families behave as before.

## Files
- RealmGuild.cs, RealmBench.cs, RealmPlayer.cs (one line), godot/MainShop.cs, MainFolk.cs (play-through), tests HiredBench.cs. None of yours, and no new keys.
- `--folk-shots <dir> --guild-only --seed 3` plays hiring a bench too.

## Tested
- 8 tests pass (2 new, 6 on workshops and guilds). Over six lands some calls begin a guild and some are refused. Hiring and standing at the bench were played on screen in the cloud. Working a whole day there on screen was not.
- With no player, one land (seed 2) comes out the same after 30 years as with 37.

## Not in yet
- A hired bench is drawn at the owner's door, where the player works at it. Water for oxen and people comes next.
