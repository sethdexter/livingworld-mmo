# 94: the player is told why (an empty bar, and whose way it is)

Two small things from the bug list that touch whoever plays. My own pick from what 92 and 93 turned up; not asked for by odyssues in these words. Made on 23105ee (93 and online 77 are in).

## 1. A bar nobody comes to

A player's bar asks what an evening went for on the day it opened. If the village's inns ask less, nobody comes, and the keeper was told nothing: the house just stood empty (in a test it stood empty for two months).

Now the morning after a day when cheer stood on offer and nobody sat down, the keeper hears what anybody in the village could tell them (`src/LivingWorld.Sim/Realm/RealmCheer.cs`, `NobodyCame`):

- "Nobody came to your bar. An evening goes for about 24 round Salbeck; you ask 280."
- or, where hardly any evening is sold in that market: "Nobody came to your bar. Hardly anybody round Salbeck goes out of an evening these days."

It is the bar's own word, so it shows on the bar's line of the "mine" page as before. And in the game played alone the word of a bar or of beds let is now also said once in the morning, like the word of one's land (`godot/MainFolk.cs`, `Woken`): "A traveller slept under your roof. 12 coins came into the box." or the line above. The same words are not said again morning after morning.

## 2. Whose way it is

A builder was told "The Hale family would walk 23 m further to the well" by the family name only. Land 3 has two Hale families in one village, and the builder could not tell which.

`Realm.Household(family)` names a household as its neighbours would to a stranger: "the Hale family", or "Ivo Hale's household" where two families of the village share the name. Used in the four places a builder reads it (`RealmWays.cs`: would walk further, would be shut in, have pulled down, are still owed; `RealmBuilt.cs`: have told the village). With one family of the name the words are as they were.

For the online thread: the same naming would fit the debts page (`DealingsCraft.cs` line 176), which is yours.

## Tested

- Only words change: lands with nobody playing are untouched, so no whole suite.
- Tests: `Ways` (with a new one, `TwoFamiliesOfOneNameInAVillageAreToldApartByTheirEldest`), `Cheer` (the bar test now also reads the word at ten times the price), `Guests`, `Built`: 27 pass; the one more that the filter caught (`TownLandmarks`) only fails from a side folder for want of the kit file.
- Play-throughs on land 1: `--bar-only` 21 good steps, with the new step "at 280 an evening: Nobody came to your bar. An evening goes for about 24 round Salbeck; you ask 280."; `--stone-only` on land 3 (the land with the two Hale families) 25 good steps; the long run on the final game, exit 0 with 73 good steps and none failing.
- Builds from the applied patch: view 9 warnings (none in files of this patch), server 0, tests 12, online tests build.

## Picture (94-shots/)

`01-nobody-came.png`: the morning after, at the bar: the word across the top.

## Files

- `src/LivingWorld.Sim/Realm/RealmCheer.cs`, `Realm.cs`, `RealmWays.cs`, `RealmBuilt.cs`
- `godot/MainFolk.cs` (`Woken`, and one step in the bar play-through)
- `tests/LivingWorld.Tests/Cheer.cs`, `Ways.cs`
