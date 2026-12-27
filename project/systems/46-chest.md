# 46: a chest on a floor of your own

odyssues decided on 24 Dec that a killed player drops everything they carry, and that what is at home stays safe. Until now there was no "at home": a player could leave things only on the field heap or in the stall. Now there is a chest. It is not a bank. It is planks standing on ground the player built on, and whoever wants what is in it badly enough weighs getting at it.

## What happens

- **Made, not bought.** On a square the player has built on: 4 planks, a tool and a quarter of the day (`Realm.MakeChest`, `WhyNoChest` says what is missing). Empty, it comes apart again for 3 planks (`BreakUp`).
- **It holds** 150 kg of wares, any coin, and weapons (`PutIn`, `TakeOut`, `MoveCoins`, `Stow`, `Unstow`). Each checks that the player stands within 3 m of it. Food in it goes off as in any larder: of 20 bread, 5 were still good after six days.
- **A lock** is fitted by a smith of the place out of a tool's worth of their iron, for that and a quarter of their day (`LockOffer`, `FitLock`; 91 coins in the play-through). Nobody without a tool of their own gets through a lock.
- **Killed, the player keeps it.** `Realm.Fall` takes what is on them. The chest is not on them.
- **A hungry household that knows of it** (they live within 80 m, or have dealt with its keeper) weighs it like any larder, each by their own nature: need × what is in it × the chance of getting in, against their carefulness × the chance of being seen. Walls round it and a lock make getting in less likely (`Realm.Hard`: up to half for walls, 0.4 for a lock, 0.9 at most) and being seen likelier; guards and the keeper being about that day do too. Who is caught gives it back and keeps off that chest for 30 days. The keeper reads what happened on their page ("14 bread went from your chest in the night.", "Somebody tried the lock on your chest in the night. It held.", "Hild Miller of the Miller family was caught at your chest in the night. They are hungry.").
- **Those the keeper owes do not wait for ever.** A village owed ground rent past the 40 days after which it holds the building has the chest opened and counts out its due. A household that has told the village it is owed for a blocked way (patch 45) takes its due out of the chest if it dares.
- **Trolls that win a raid** break open the chests they come upon, lock or no lock: walls only hide it. They take food as far as they can carry and half the coin.
- **Another player** reaches into an open chest; a locked one costs them a tool's edge and a quarter of the day (`Realm.Rifle`, which returns what, its worth and whose, for `Wronged`).

## For the screen (prototype thread)

- New file of mine: `godot/MainChest.cs` (rows on page J, the buttons, and drawing every chest with the kit's `chest_ironbound`). Hooks are in `MainFolk.cs`. Nothing is needed from you for it to work.
- Your build menu has an "Ironbound chest" piece of its own (4 planks). It holds nothing. If you like, placing that piece could call `Realm.MakeChest(who, at)` instead of taking the planks itself, and taking it down `Realm.BreakUp`; then there is one chest, not two.
- `--folk-shots <dir> --chest-only --seed 3` plays it (script `/home/user/chestshots.sh` here), about 2 minutes.

## For online play

All take the settler and plain values and check nearness themselves: `MakeChest(who, at)`, `WhyNoChest(who, at)`, `BreakUp(who, at)`, `PutIn(who, at, ware, count)`, `TakeOut(who, at, ware, count)`, `MoveCoins(who, at, coins)` (below nought takes out), `Stow(who, at, arm)`, `Unstow(who, at, arm)`, `LockOffer(who, at)`, `FitLock(who, at)`, `Rifle(who, at)`. To show them: `Realm.Chests` (`Keeper`, `At`, `Locked`, `Coins`, `Has(ware)`, `Stowed`, `Weight`, `Word`), `ChestOf(who, at)`, `ChestAt(at)`, `Within(chest)`, `Hard(chest)`. Whether the keeper is about is taken from `Realm.Drink`, which your server already calls. `Rifle` settles nothing about witnesses: call `Wronged` as after `PickUp`.

Your offer to tell the land which squares carry walls: yes please. A chest's walls are reckoned from the eight squares round it carrying anything at all, floor or wall, and a way is blocked by a floor as by a wall. A second list beside `SetBuilt`'s would do for both.

## Choices Claude made, easy to change

4 planks and a quarter day; 150 kg; reach 3 m; a lock is one tool's worth of iron and a quarter of a smith's day; walls count up to half and a lock 0.4 against a night visit; known within 80 m; a caught thief keeps off 30 days; trolls take half the coin; news of the chest stays on the page 10 days.

## Measured

Bread kept topped up in a chest in every village for ten years, from year 2:

| | hungry households came | trolls broke it open | all thefts in the land |
|---|---|---|---|
| seed 3, chests in the open | 51 | 8 (of 45 raids won) | 92 |
| seed 3, each in the middle of nine squares | 37 | 1 (of 57) | 112 |
| seed 1, each in the middle of nine squares | 65 | 11 (of 29) | 194 |

Nobody came in the first three years: the land was not hungry yet. About a third of those who came were caught. No coin was made or lost in any run.

## Checked

- Seven new tests (`tests/LivingWorld.Tests/Chests.cs`) pass: made only on one's own floor and what it takes; in and out only from beside it; holds 150 kg; kept through `Fall`; bread goes off; saved with the land; a lock needs a smith and keeps out a player with no tool; the village counts its rent out; over ten years an open chest is come for more often than a walled one, in two lands.
- The tests it touches pass on 7b9c2aa with the patch: ground rent (3), the raid that ends as its hour ends, saving a land (3).
- With nobody playing a land comes out the same as with 45, line for line (seeds 1 and 4, 30 years: 1,356 and 741 people).
- `--chest-only`, seed 3: a chest made in the middle of nine squares 23 m from the well of Penwood; 3,500 coins and 20 bread in it; half of night visits would fail, nine in ten once Ivo Thorn the smith had fitted a lock for 91; struck down, the player dropped 40 coins and 3 meat and the chest kept 3,409 coins and 20 bread; with the other squares gone it stood in the open for 228 days until somebody tried the lock, which held. Pictures in `46-shots/`.
- Not tested by itself: trolls breaking a chest open (seen only in the ten-year runs), and a household taking what it is owed for a blocked way.
