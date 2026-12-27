# 92: the play-through steps ask what the game does now

Back to the bugs, as odyssues asked on 24 Dec ("shorten the test to get more done then come back to the bugs"). This piece takes the play-through steps that failed on today's lands, with and without the trade box work (listed in BUGS.md under 89 and 90).

## What was found

**None of them is a fault in the game.** Each step had fallen behind something the game does now, or leaned on one land.

| Step | Why it failed | What it asks now |
|---|---|---|
| "all N squares built on shuts them in" (lands 1, 2, 3) | Since 25 Dec the screen clears away what a village pulled down (prototype change af54e48), so the step's own second try put the squares up again. The rule holds: nobody in the village sees more go up while the household is owed. | Reads what is left standing straight after the day, then asks the land whether anything may go up on the pulled squares. |
| "a day on they walk N m further", "they have told the village", "pays them" (land 3) | The village had two Hale families. The step knew its household by name and watched the wrong one. | Takes a household whose name no neighbour shares. |
| the same three (lands 1, 2) | The wall was picked by what the land says today. Overnight a neighbour can give ground up, or the household can move, and nobody is hindered any more. | Asks a copy of the same land a day ahead, and up to two weeks ahead for the wall with one square open, before it picks (as the test `Ways` does). Where a land has no such household it says so with "folk --" and does not fail. At most 25 walls are asked about. |
| "a hut of 67 pieces goes up", "10 m across where the hut stands" (land 1) | The game now tells the land where a hut's walls stand by itself. The step expected to tell them by hand afterwards. | Expects the walls to be told, and measures the three ways (every square a wall, floor only, walls and doorway) by telling each in turn. |
| "after 360 days in the open" (chest, land 3) | Only a hungry household that knows of a chest goes for it. Since 86 to 88 the villages eat better, and in Ravenbrook nobody near was hungry enough in a year. | Says so with "folk --" when nobody came. |
| "two days from any water: 0 without a drink" (long run, land 1) | A waterskin holds two days and an ale is a day's drink. By that point in the long run the skin had been filled at a well. | Waits one day longer than the skin and the ale last. |

## Played through

- `--stone-only`, land 1: 19 good steps, none failing. The Withy family of Oldley: 4 m further a day on, told after 7 days, paid 5; all round, they pull down 2 of 12 the same day and hold 632.
- `--stone-only`, land 3: 19 good, none failing. The Barrow family of Yarhurst: 15 m further, told after 6 days, paid 14; all round, 1 of 15 pulled down, 582 held.
- `--stone-only`, land 2: 12 good, none failing, and "no household that a ring of posts would shut in, and that stays to see it (14 walls asked about)". The one household that could be ringed there, the Coldwell family, moves on three days later.
- `--walls-only`, land 1: none failing. "10.0 m before; 10.8 m as the game tells it; 17.4 m round it while every square counts as a wall; 10.0 m told it is floor only; 10.8 m with its 7 walls and a doorway told".
- `--chest-only`, land 3: none failing. "after 360 days in the open nobody near was hungry enough to go for it".
- The long run on land 1 (about 20 minutes): exit 0, 73 good steps, none failing, where it had two failing before. "all 22 squares built on shuts them in: the same day they pull down 1 and leave 21, hold 874 against the builder"; "3 days from any water with 2 in the skin: 1 without a drink".

Only godot/MainFolk.cs changes (the play-through steps). Nothing the game, the server or the tests build is touched, so no test run was needed. `git am` clean on ca6fa1d.

## Also noted (BUGS.md)

- /home/user/play.sh is not marked to run; start it with `bash`.
- Three of these runs at once on this machine make the stone steps too slow for a seven-minute limit; they are fine one or two at a time, or with nine minutes.
