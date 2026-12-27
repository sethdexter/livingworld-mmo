# 81: a price on a wrongdoer's head

**Not confirmed by odyssues.** It rests on the law rules (fines, guards, who knows a face), which are Claude's design and have not been confirmed either. It is built to come out again: one file of rules, one file for the page, and one argument in `Realm.Arrest`.

**What was missing.** A robber or a killer whom a village knows by face is taken by its guards, or by villagers who beat them down. But in four lands over ten years there were about two guards between forty villages (seed 2 at year seven: 0 of 10 villages keep one). So nearly everywhere a known robber walks about as they please: people will not deal with them, and that is all.

**The rule. Nobody puts coin up, and no number is new.**
- A village already holds a fine against whoever it knows by face: the fine for the deed and twice the loss. When they are taken, those they harmed have their loss back first. The rest is the village's.
- That rest is the price on their head (`Realm.PriceOn(who, place)`). Whoever strikes them down in that village and hands them over has it, out of the wrongdoer's purse (`Realm.BringIn(by, who, place)`). Without whoever brought them in the village would have had none of it.
- So a rich robber is worth hunting and a beggar who stole a loaf is worth nothing, without anybody saying so. What the purse cannot pay is worked off in gaol as with a guard, and there is nothing in that for the hunter.
- Nobody is brought in who can still walk away, nor from across the village, nor out in the wilds, nor by somebody the village is looking for themselves (`Realm.WhyNotBringIn` says which, in words).
- The blows it took, or the killing if that is what the caller calls striking a player down, are held against nobody: the village's own people would have done the same. Striking down somebody no village is looking for stays what it was.
- `Realm.WantedIn(place)` is what anybody hears who asks at the well: who, what for, and the price, dearest first.

**The page.** At the well, where a village is looking for somebody: "People talk of somebody the village is looking for." It names each, the price, and why they cannot be handed over yet. New file `godot/MainBounty.cs`; four small lines in `godot/MainFolk.cs`.

**Lands with nobody playing do not change**: all of it concerns played people only. The whole suite was not run.

**Tests.** New `Bounty` (two tests: prices, who may bring in whom and where, where every coin goes with none made or lost, the blows forgiven, a beggar worth nothing). With them the 27 tests on fines, guards, complaints, disguise and doors pass. The 33 tests of online play on shared dealings and fights pass on the patched base.

**Play-through.** `--bounty-only`, seed 2 (script `/home/user/bountyshots.sh`, 3 minutes): at Marley (106 people, no guard) a stranger robs another of 200 by the well. 700 coins are held against them, 500 of it for whoever brings them in. The player strikes them down in front of a villager and hands them over: the robber pays 700, the one robbed has 200 back, the player has 500, and Marley holds nothing against the player.

![Looked for, and on their feet](81-shots/02-looked-for-and-on-their-feet.png)
![Handed over](81-shots/04-handed-over.png)

**For the online thread.** New public names: `Realm.PriceOn(Settler, int place)`, `WantedIn(int place)`, `WhyNotBringIn(Settler by, Settler who, int place)`, `BringIn(Settler by, Settler who, int place)` returning (Paid, Yours, Days, Say), `Realm.BroughtIn`. Call `BringIn` when one player has struck another down and stands by them in the village, BEFORE `Realm.Fall` spills the purse, or the fine finds nothing to take. `Days` is gaol as from `Arrest`. Played alone nobody else is ever looked for, so the page only shows in the play-through and online.

**Still open (in BUGS.md).**
- `BroughtIn` is not kept when a land is saved (it only counts).
- A hunter who kills and then picks up what fell gets everything the wrongdoer carried, more than the village's part of the fine. Bringing in only adds the village's coin and its blessing.
- The village names nobody: a wrongdoer is "a stranger" on the page. Names belong to whoever shows the players.
- Villagers never hunt for a price; only played people do.
