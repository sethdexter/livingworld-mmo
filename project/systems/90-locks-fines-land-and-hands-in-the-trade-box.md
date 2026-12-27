# 90: locks, craftsmen, fines, land and hands in the trade box, playing alone

Follows 89, under the same word from odyssues (26 Dec, 08:27 UK): every dealing with a villager is in the one trade box. The online thread's patch 72 put more matters into the box on a server. This piece moves the solo pages for those onto it. No rule of the land changes; the rules these end in are the same as before.

Made on 07d37d4 (89 merged). Only files in `godot/` change: MainFolk.cs, MainChest.cs, MainHome.cs, MainLand.cs, MainShop.cs, MainStone.cs.

## What a player sees now, playing alone

- **A lock on a chest or a door, planks set in what one has built, stones dressed into blocks.** The chest, door and stone pages say what the smith or the neighbour would do it for, with one button, "Speak to them". It opens the box on "Craftsmen of" the village, where the line is ticked and shaken on.
- **A strip a household had its eye on.** Free ground is still taken with one button. Where somebody wants coins to let it go, the button is "Speak to them" and the strip lies in the box.
- **What is owed.** Making good for having built in a household's way, and new: a fine a village holds against the player by name can be paid at the well of one's own accord, before a guard comes. The work page says so when there is one ("Thornlaw holds something against you"). Those who were harmed have their loss back out of it and the village keeps the rest. It needs the hood down.
- **Hands.** The first field hand, and somebody for a bench, are asked for in the box, which puts the first day's pay by. Asking for one fewer, or offering more or less, stays on the land and workshop pages.
- **Under somebody's roof.** A bed let for the night and an evening over a bar somebody keeps are lines in the box too.

The village is the one the player stands in, or one within 400 m, as on a server: a smith comes out that far.

## How it is built

- `Topic` knows five more pages: crafts, strip, debts, lodge, evening. `Here()` is the village spoken to. `Asked` lays a page that is nothing but the box.
- Commands gone: chestlock, doorlock, havedressed, havepatched, makegood, guestbed, cheer, and `hands:N:wage` (now `fieldhands:N:wage`, so the page "hands" and the land page no longer share a word).
- Play-throughs: `AgreeShown(page, which, picture)` is `Agree` with a picture once the line is ticked. `PlayBox` ends with a robbery and the fine paid at the well.

## Checked

Each step in the box, on the newest game:

- A neighbour dresses three stones for 12 coins. Leof Blackmere the smith fits a lock to the chest for 126 (nine tries in ten would fail now) and one to the door for 126.
- Making good for being in a household's way: 21 coins on land 1, 11 on land 2.
- An evening over a bar for 20 coins, a let bed for 25 a night, Ysolt Hale sets twelve planks for 44 coins.
- In the long run-through on land 1 the player walks to the village and asks in the box for somebody to work the land: up to 48 a day, and 48 coins are put by. Out on the strip the line is not offered, since hands are asked for in the village.
- New step, land 2, year 7: after six dealings in the box with the Thorn family the player robs Cate Thorn of 400 in Thornlaw. They know who it was, and the village holds 1,100 against the player. Paid at the well in the box: the Thorn family have 400 back, Thornlaw keeps 700, no guard looks for the player any more, and no coin is made or lost.

- `git am` on f8094af (online 75) is clean; the game, the server and the tests build with 8, 0 and 12 warnings as before. The tests of the land and of the server were not run again: nothing they build changes.

## Found on the way

- A village has a name for a wrong only if somebody who saw it knows the robber (six dealings with their household make it sure). A stranger robbed by a stranger is only described, and a description cannot be paid off at the well: it fades in time or ends with a guard. The first try at the new step showed this. It is the rule as it was; whether a described wrong should be payable too is open.
- Older steps that fail with and without this piece, on every land tried: "all squares built on shuts them in" (the stone run and the long run), and on land 3 the first three steps of the stone run and "after 360 days in the open" in the chest run. In BUGS.md.

## To take it out

Revert this one commit: the old buttons and commands come back. 89 stays as it is.
