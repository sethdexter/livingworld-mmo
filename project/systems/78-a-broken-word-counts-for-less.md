# 78: a broken word counts for less

Follows 77. There the village learned to turn back at the camp when those who said they would come had not. But nothing was held against them: the same people could say so again the next day, and the village walked out again.

## Measured first

Five lands at year 8, the biggest camp in each. Twenty strangers say they will come, stay away, and say so again each time the village has turned back. Whatever coin the call lacks is put up. Forty days.

| | as it was (77) | now |
|---|---|---|
| times a village walked out for nothing, most in one land | 13 | 2 |
| the five lands together | 23 times | 8 times |
| days of walking lost by villagers | 629 | 230 |

## What changed

A village remembers who was there when it went out counting on them, and who was not.

- A word counts in full until it has been broken in that village. After that a promise counts for (1 + times kept) / (1 + times kept + 2 x times broken) of a hand: a third after staying away once, a fifth after twice, a half again after coming once and staying away once.
- By that the village reckons how many of its own it wants, and for what coin, and whether it sets out at all.
- It is each village's own memory. Another village knows nothing of it.
- Whoever takes their word back the evening before has broken nothing. Whoever takes it back on the day, once the others are on the road, has broken it: the others still count on them at the camp, turn back if they are too few, and remember it. This closes a gap 77 left: pressing "stay behind" on the morning of the march used to send the others on without a warning.
- At the camp, somebody the village counted for a third and who does come counts in full.

The page against the trolls says it: "Ashton remembers that you said you would be there and stayed away once, and came once. Your word counts for 50 % of a hand here." On the day of the march the button reads "Stay behind and break your word".

The weights (two for a broken word against one for a kept one) are my choice. They are one line in `Realm.WordCounts` if you want it harsher or milder.

With nobody playing nothing changes: the two reference lands come out the same to the letter (seeds 1 and 4, 20 years).

## For the other threads

New public names on `Realm`: `WordCounts(Settlement, Settler)` (1 = in full), `WordKept(Settlement, Settler)`, `WordBroken(Settlement, Settler)`, `OnTheRoad(Muster)`.
Saved with the land: two small tables on each played person. Older saves open as before, with everybody's word whole.
Online: `DealingsCraft` offers "goalong" and `Forsake()` takes a leaving player off every call. A player who leaves the game on the day of a march they promised to has broken their word, as one who stays behind has. Its 32 tests on dealings and fights pass with the patch on b5635a1, with the new one that tells a player a march turned back.

## Files

- `src/LivingWorld.Sim/Realm/RealmMuster.cs` only.
- `godot/MainMuster.cs` (the page and its answers), `godot/MainFolk.cs` (the play-through `--away-only` goes on; it and `--gate-only` now end when they are done instead of running the fights after them).
- `tests/LivingWorld.Tests/Marches.cs`: two new tests.

## Checks

- New tests: `AVillageCountsOnAWordByHowItWasKeptThere` (twenty stay away, one comes, one takes their word back in time: a third, in full, in full; another village counts all in full; the second time more of the village go, or none on their word), `TakingOnesWordBackOnceTheOthersAreOnTheRoadIsBreakingIt`. They cannot be built without the change. The six marches tests pass (4 minutes).
- The 18 tests on marches, camps, raids, trolls and fighting pass on the final rules.
- Lands with nobody playing unchanged, so the whole suite was not run again.
- Play-through `--away-only`, seed 2, going on from 77: Ashton remembers that the twenty stayed away (a third of a hand each) and that the player came (in full). The coin it lacks is put up, and 41 of the village go the second time, where 18 went the first. The player stays behind on the day: the 41 burn the camp without them, and the page says the player's word counts for 50 %. All seven checks pass. Pictures in `78-shots/`.

## Still open (in BUGS.md)

- The villagers who walked out for nothing are not paid for their day by anybody.
- A village forgets nothing: a word broken years ago counts the same as one broken yesterday.
- News of a broken word does not travel to the next village, as news of a theft does.
