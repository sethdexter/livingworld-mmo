# 89: every dealing with a villager in the one trade box

Asked for by odyssues on 26 Dec, 08:27 UK, in the online thread: "all intefeace with nps should be a trad box same as all players". Read as: whatever a player wants of a villager, playing alone included, is agreed to in the same window two players trade in. The window and its rules are the online thread's (its patches 70 and 71). This piece moves the solo game onto them. No second window is made, and no rule of the land changes.

Made on 680c942 (88 and online 71 merged). Only files in `godot/` change: MainFolk.cs, MainGuild.cs, MainMuster.cs, MainLand.cs, MainShop.cs, MainHome.cs, HudFolk.cs. The tests of the land and of the server were not run again: nothing they build changes.

## What a player sees now, playing alone

- **A villager, face to face, or a knock at their door.** The page is the trade box: what they would part with on one side, what is in the pack on the other, coins on both. Taking something up with nothing put down is not agreed to ("They want 31 coins' worth more for it"). "Make it even" adds the coins, and both shake on it. The old Buy and Sell buttons and the smith's row are gone.
- **What else a household deals in** lies in the same box as lines to tick: work they need done, a bed, an arm from their smith, an evening at their inn, their horse, a day at their bench.
- **The village at its well, one matter at a time.** The lists of work and of beds, horses to buy or sell, the neighbours' oxen for a day, a bench for the day or a kit for good, who would mind a stall or keep a house, a place in a guild, and against trolls a call, a purse or one's word that one will go. Each is a line in the box. The coins follow what is ticked, and shaking on it does it.
- The pages that led to those things keep one button that opens the box on that matter ("Ask who would sell one", "Ask for the neighbours' oxen", "Ask about it", "Ask who would mind it", "Ask who would").

## What is left outside the box, and why

The same things as on a server, so the two games stay alike: going back on one's word to march, leaving a bed or a guild, sending a helper home, the player's own stall, till, bar and house, the reward for trolls brought down, the wanted, fines and making good, and the three deeds against the law (demanding a purse, stealing, killing). The online thread says a lock, a builder or a mason for pay would fit as lines in the box. They are not in yet.

## How it is built

- `ShowPage` lays a box for every page whose matter the village is spoken to on (`Topic`: jobs, beds, horses, oxen, benches, hands, guild, muster) with `Box.With(realm, me, realm.Terms(me, place, about, at), swap)`, and for a person or a household with `Box.With(realm, me, family, swap, at)`.
- `SwapDo` is the server's own handling (DealingsSwap.cs) word for word: put, lift, want, coins, even, clear, shake. The box is laid afresh before a shake, so nobody shakes on what has changed. What is said afterwards is each line's own `Said`.
- The commands nothing offers any more are gone: buy, sell, forge, take, bed, clerk, hirebench, buygear, sellshop, borrow, buyhorse, sellhorse, joinguild, askguild, callout, takeback, and hiring by bedhost. `goalong` now only takes one's word back.
- Play-throughs press what a hand would press: `Agree(page, which)` opens the page, ticks the first line that fits, makes it even where the coins are free, and shakes. `PutUp` puts coin up for a march, what it lacks first and then purses of 500.
- New play-through `PlayBox`, flag `--box-only`.

## Checked

- `--box-only`, land 2, year 7, every line good and no coin made or lost at any step: Alric Slate of Micklefell, one of their stones taken up with nothing put down is refused, made even with 31 coins and done; planks bought of the Holt family at their door and put down at the Slate family's for tallow, made even with 29 coins from them; four days of building agreed with the Barrow family (463 coins when done); at Thornlaw's well five pieces of work in the box, the Ashdown family's ticked and shaken on (739 coins); seven beds in the box, a corner with the Yarrow family for 8 a night.

- The other play-throughs that pressed an old button, each step now in the box: a march called, paid for and joined on lands 1, 2 and 4 (87 set out from Oldley against 22 trolls, 92 from Birchmoor against 20, 25 from Penbeck against 5, all won); the twenty who stay away at Oldley (44 turn back without a blow, 79 go the second time); an evening at the Holt family's inn for 11 coins; Ada Fenn hired to keep the player's house for 45 a day; a place in the smiths' guild and a saw pit for the day at 42 coins.
- The long run-through on land 1, with the patch and without it: 71 good steps each and the same two failing steps (see below). With the patch the first purchase, the village's work, a bed, a helper for the stall and a horse (1,424 coins at Birchcrag) go through the box.
- `git am` on 680c942 is clean; the game, the server and the tests build with 8, 0 and 12 warnings as before.

## Found on the way

- Mended before handing over, found by the long run-through: the new page "hands" (who would mind a stall or keep a house) took the land page's call for field hands with it, which has the same first word, so asking for somebody to help in a field did nothing. The page now opens only on the bare word.
- Mended before handing over, seen in a picture: a page that got the trade box while it was already open grew off the right edge of the screen (the land page, then "Ask who would sell one"). The page now keeps to the right edge every frame (HudFolk.cs `Middle`).
- Two older steps of the long run-through fail on land 1 with and without this patch: "all squares built on shuts them in" and "two days from any water". In BUGS.md, not looked into.
- The march play-throughs (`--muster-only`, `--away-only`) lean on land 3, and on that land since 88 nobody will go against the one camp of nineteen trolls for any money: eight villages were asked in the box, each call was made, each wants 65 to 90 people. The steps were tried on other lands instead (see below). In BUGS.md.
- In the box's own words: "1 stones", "1 planks" (the land's names for goods have no singular), and a list of work on the left of a narrow panel is cramped. Told to the online thread, whose window it is.

## To take it out

Revert this one commit: the old buttons and commands come back and the solo pages stop laying a box. The online game is not touched.
