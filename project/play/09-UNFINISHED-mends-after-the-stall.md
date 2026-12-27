# Play 09, UNFINISHED: mends after the stall

Made on 4e1daa1 (play 08 and online 84 are in it). One commit, three files, 13 lines. **Not ready to merge.** The thread "Make it fun to play" was stopped here on 26 Dec 2026, about 20:45 UK, and the thread "Make the game fun to play" takes the work over.

## What the patch holds

1. `RealmLivings.cs`, `WorthMaking`: the stuff for another day at one's own bench is reckoned at what the cheapest household here really asks for it (`Asked`), not at the market's usual price. Meant for the miller of the prototype thread's run on 4e1daa1 (land 3, 1,500 coins became 1,127, days like "Buy 7 grain; Work as a miller; Sell your flour: -101 coins"). **Not shown to mend that**: that life could not be had again here, since where a life begins varies between runs, and no probe of a miller was run on this change.
2. `MainFeel.cs`, `AtMyStall`: a `stall.best` line that is not a purchase points at where the player's own stall stands today (the `Counter` whose Family is -1 less the booth's id) instead of the middle of the village. **It only helps once the stall has a helper**, because only minded stalls are set up. "Take a stall in X" and "Find somebody to mind your stall" still point at the middle of the village, which is the well, so the player still stands on the well in pictures 11 and 12. Not looked at in a picture.
3. `MainTradeShots.cs`: on a day with nothing done the run prints what stood on the list ("idle, on the list"); a `--stall-shots` run that never opened a stall prints "trade SKIP no stall was opened" with the aim's advice, and fails only if `StallFor` says a stall would pay and the player has none.

## Runs on this patch (`--stall-shots`, 30 days, 1,500 coins)

    xvfb-run -a -s "-screen 0 1600x900x24" godot --path godot --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1600x900 --fixed-fps 20 -- --stall-shots <dir> --seed 3

- Land 3, exit 0: a butcher took a stall, 1,500 became 5,785, 5,589 fetched from the stall.
- Land 1, exit 0: a sawyer, 1,806, never offered a stall (SKIP line printed).
- Land 7, **exit 1**: 1,500 became 806 and no work was done in 30 days. Day 1 the list said "Buy 2 logs from the Coldwell family. For a butcher's block and knives of your own"; day 2 it said to sell the logs again; from day 3 nothing about a trade stood on the list at all, only the trolls, herbs for the sick and food. Not looked into. `WorthMaking` only matters to somebody with a bench, so the change in 1 is probably not the cause; it may be online 84, the village (Yarbeck), or `SetsUpAs` changing its mind from one day to the next. On the older rules, with 500 coins, land 7 once gave a sawyer 3,776.

Before this patch, on 4e1daa1 itself: land 3 exit 0 (butcher with a stall, 5,301), land 6 exit 0 (sawyer, 1,030, 17 idle days while the list offered paid jobs such as 693 coins for planks for a market hall, which the test player never takes).

## Not run

Any unit test, any online test, the other picture runs, Windows.

## What was meant next

- Find why land 7's life was led to buy logs for a butcher's block and then left with nothing: a trade-seeker in a village where no craft pays should be sent to the next village or to paid jobs, not left idle.
- Run a miller in a probe with and without change 1, then the unit tests Livings, Ambitions and StallOfOnesOwn, and online SharedDealings (WorthMaking is used online since 84).
- Lead "Take a stall" to open ground by the market instead of the well, and look at it in a picture.
- Let the test player take the list's paid jobs on idle days, so the coins of a run say what a player following the whole list would have.
- Online, the stall page can still only empty the till, and then the helper leaves (told the online thread).
- Unanswered by odyssues: nobody has said whether sound is heard or open ground stutters; whether starting with 500 coins is a wall (nobody reached a stall from 500 in six 30-day runs).

## Added by the thread "Make the game fun to play", 26 Dec 2026, about 20:50 UK (stopped at odyssues' word to wrap up)

- `09b-UNFINISHED-same-village-every-run.patch` goes on top of the patch above (MainOpening.cs only). The picture runs set `_shots` to null before pressing "Begin a new life", so the village was chance. Now any `--*-shots` run begins in village `seed % fit` of the fit ones, or `--start n`. Builds; not run to the end. Land 7 has two fit villages: `--start 0` is Oldmoor (tanner, then sawyer), `--start 1` is Yarbeck and shows the fault again.
- Land 7's fault, found with a rules-only probe (Realm seed 7, Wolves on, 8 years, Settle(500), Bring 1000, heart "stall", Yarbeck): on day 1 `SetsUpAs` says butcher (hiring the bench costs 351 a day, so Gain + Hire is 98), and the list says to buy 2 logs for the block. From day 2 `SetsUpAs` is null for good, so `Plans` is empty, the logs are sold again, and nothing leads on. No craft there clears 15 coins a day at steady prices (baker -45, miller +28 falling to +8), and no village within 4 km has one either. So two things want mending: the plan must not flip from one day to the next once stuff is bought for it, and a trade-seeker with no craft that pays near should be told so and sent to paid work or further off, not left with an empty list.
- Not done: the miller probe, "Take a stall" away from the well, paid jobs for the test player, any test.
