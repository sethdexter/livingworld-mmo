# 97: words in the middle keep clear of the panels, and a march is gone on together

Two things from the bug list that a player meets when they deal with trolls. My own pick; not asked for by odyssues in these words. Made on 8c4ca85, `git am` clean on 0c62879 (online 82 is in).

## 1. Words said in the middle could not be read beside the trade box

Found again with 96 by the thread that builds for the PC: the bell's words were drawn across the top-left panel and its speed buttons whenever a page with the trade box was open. The line was 620 wide and was centred in the 740 left of the page, so it began at 60, under the panel.

Now (`godot/HudFolk.cs`, `Middle`): beside a wide page the line keeps to the land between the column of panels on the left and the page, as wide as that gap (never under 240) and as long as it needs. With no page open nothing changes. Picture `97-shots/01-the-bell-beside-the-open-page.png`.

## 2. Whoever goes on a march went alone and was struck down

From 77: a player who had said they would go was shown the way to the trolls from the first moment, with only the hour of the fight. They got there hours before the others and were struck down waiting.

Now:
- The arrow points to the village until the others leave: "They set out from here about 8:15. Go with them" in the village, "7.3 km · Elmham: they set out about 8:15" elsewhere, and "They go from here in the morning. Be here" the day before. Once they have left it points to the trolls: "7.6 km · the trolls, at 12:00. Keep with the others".
- The page about trolls says it too: "They set out from here about 8:15 and mean to be there at 12:00."
- Whoever comes within 350 m of the trolls more than a quarter of an hour early is told once that day: "The others are not here yet. They mean to be here at 12:00: keep off until they come."

The hour they leave is not a new rule. It is read from what the land already does (`Realm.LeavesAt` in `RealmMuster.cs`): the hour of the fight less the walk from the village, as the day's walks are laid. Lands with nobody playing are untouched; it is words and an arrow.

## Played and tested

- `--muster-only`, land 1, twice, exit 0, no step failing. Elmham, 96 go against 22 trolls 7.6 km off: "in Elmham at 7:30 the arrow's line says 'They set out from here about 8:15. Go with them'", "300 m from the trolls at 7:30: 'The others are not here yet. They mean to be here at 12:00: keep off until they come.'", "once they have left, at 11:30: '7.6 km · the trolls, at 12:00. Keep with the others'". The rest of that run (fight, smith, guard, saving and opening the land) is as before.
- `--stand-only`, land 4, exit 0, for the picture of the bell beside the page.
- `Marches.TakingOnesWordBackOnceTheOthersAreOnTheRoadIsBreakingIt` with a new check that they leave after the day has begun and in time for the walk: passes.
- On 0c62879 with the patch: the game (9 warnings, none in these files), the server (0), the tests (12) and the online tests (2) build. No whole suite and no online tests: no rule changed.

## Files

- `godot/HudFolk.cs` (the line's place; `WayText` and `FlashText` for play-throughs to read)
- `godot/MainMuster.cs` (`PointToFight`, `Leaves`, `About`, the page's line)
- `godot/MainFolk.cs` (three steps in `PlayMuster`)
- `src/LivingWorld.Sim/Realm/RealmMuster.cs` (`LeavesAt`)
- `tests/LivingWorld.Tests/Marches.cs`

## Left open (in BUGS.md)

- The players' own walk is not laid with the party's: they have to keep up by themselves, and those who go leave one by one from their own doors, not from one spot.
- Online the arrow and the warning are the online thread's to carry over (`Realm.LeavesAt` is there for it).
- A word said in the middle stays up while hours are stepped by a play-through, so pictures show an older line under the arrow.
