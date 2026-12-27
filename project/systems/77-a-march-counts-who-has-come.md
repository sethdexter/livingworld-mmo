# 77: a march counts only who has come

Found while testing the gates (76): played people who say they will go out against the trolls and then stay away sent villagers to their deaths.

## What was wrong

A village that is called out against a camp reckons how many hands it wants. Each played person who says "I will be there" counts as about two villagers, and the village sends that many fewer of its own. At the camp the fight was then worked out with whoever was really there, but nobody looked first.

Measured in five lands at year 8, the biggest camp in each, with strangers who promise and stay away:

| who stay away | what happened before | now |
|---|---|---|
| 2 or 5 | the party is big enough anyway and wins | the same |
| 10 | 24 to 48 villagers go and win, up to 3 dead | they turn back, nobody dead |
| 20 | 12 to 45 go. In one land 12 went against 12 trolls, 4 died and they were thrown back | they turn back, nobody dead |
| 60 | one villager goes alone against sixteen trolls (four in one land) and is thrown back | they turn back, nobody dead |

## What changed

At the camp the villagers see who has come. If some who said they would be there are not, and without them the party is weaker than it would have set out as (the same bar as in the morning), nobody strikes a blow:

- they go home, all alive;
- those who stayed away are struck off the call. Whoever was there stays on it;
- the call stands and the coin still lies ready. The village reckons again the next morning without the ones who stayed away: more of its own for more coin. In one of the five lands it went again three days later with its own and won;
- the land tells it: "45 from Drayshaw go out against Grukh's camp. 20 who said they would be there are not, and they turn back without a blow struck."

If the party is strong enough without the ones who stayed away, it fights as before and they get no share, as before.

With nobody playing nothing changes: nobody ever says they will come and stays away. Checked: the two reference lands come out the same to the letter (seeds 1 and 4, 20 years).

## For the other threads

- `Realm.MarchesTurnedBack` (new, public): how often it happened.
- `Fight.CalledOff` (new, public): a march's meeting at the camp where no blow was struck. Such a fight is not in `Frame.Fights`, so nobody is shown fighting. It stays in `Realm.Fights`.
- After a turning back the muster is still in `Realm.Musters` with `Out` -1 and an empty `Party`, and whoever stayed away is no longer in `Muster.With`.
- Online: `DealingsCraft.March` drops its march silently when the player is no longer in `With`. A player who stayed away is told nothing there. The land's last "battle" event has the words.

## Files

- `src/LivingWorld.Sim/Realm/RealmMuster.cs` (Settles; MarchesTurnedBack), `RealmTrolls.cs` (Fight.CalledOff), `RealmFrames.cs` (a called-off fight is not shown).
- `tests/LivingWorld.Tests/Marches.cs`: the test of 76 that lost a march on purpose now sees it turn back: the few who went are at the camp but not shown fighting, all alive, the coin still lies ready and can be taken back.
- `godot/MainFolk.cs`: new play-through `--away-only`.

## Checks

- The rewritten test passes (23 seconds). It cannot be built without the change, since it reads the new count; the test of 76 it replaces showed the old ending: one from Drayshaw thrown back.
- The 16 tests on marches, camps, raids, trolls and fighting pass, and the 21 online tests on fights and going along (the online thread's, run here, not changed).
- Lands with nobody playing: seeds 1 and 4 over 20 years are the same to the letter as with 76, so the whole suite was not run again.

- Play-through `--away-only`, seed 2: the player and twenty friends say they will go out from Ashton against Karg's camp of 16. Eighteen of the village set out. The player is there, the twenty are not. Nobody strikes a blow, all eighteen are alive, the call stands with the one who came and now asks 18,422 coins. The player takes their 2,000 back. All checks pass. Pictures in `77-shots/`.
- The first run of the play-through had the player wait nine metres from the tents for an hour, and the trolls struck them down before the others came. That is the trolls keeping their camp, as before. The player now waits 120 m off and steps up at the hour.

## Still open (in BUGS.md)

- Nothing is held against whoever stayed away. The villagers who walked out lost a day and their food for the road, and the village counts the same person's word as fully the next time.
- A lost march of the village's own (about one in a hundred) cannot be set up by a test any more. That part of the rules is covered only by lands where it happens.
