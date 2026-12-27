# 99 UNFINISHED: clothes by the want for them

**Not ready to merge.** Stopped on 26 Dec at 20:50 UK, when odyssues asked to wrap up for a build to test. The patch `99-UNFINISHED-clothes-by-the-want-for-them.patch` is on 4e1daa1, applies there and builds (game 9 warnings, tests 12). It changes every land, and the whole set of tests was stopped a third of the way through with five older tests failing.

From the bug list (the online thread's finding: on land 4 in year 8, 54 of 56 households owed clothes). My own pick; not asked for by odyssues in these words.

## The fault, measured (twelve lands, midwinter of years 4, 8 and 12)

| | year 4 | year 8 | year 12 |
|---|---|---|---|
| households owed clothes, in 100 | 77 | 81 | 47 |
| owed as much as they can be | 44 | 61 | 25 |
| clothes go for / cost to make | 707 / 319 | 1,017 / 424 | 716 / 466 |
| beasts a household | 2.6 | 2.6 | 4.1 |
| wool a day for 100 people (0.45 clothes them) | 0.09 | 0.13 | 0.48 |

The chain: for the first years nobody will give anything for wool (2 to 20 coins), because a household that cannot get clothes never buys wool to spin; it only spins wool of its own. So villages breed cows, a household short of coin (half of them, always) sells its beasts at 2 in 100 a day whatever they bring, flocks fall from 13 a household to 3, and when weavers set up there is no wool. Also: a household owed three sets that spun one never put it on.

## The mend as it stands

- `RealmMarket.cs` `Shop`: whoever is still owed clothes after looking for them buys wool up to four fleeces, at up to what half a set would have cost them for the four; one short of coin gives no more than a twentieth of what it has. (`Most` is the old reckoning of what they would give, taken out of `Wants` unchanged.)
- `RealmMarket.cs` `Keep`: a household that goes without clothes keeps four fleeces back from market while spinning is worth it.
- `RealmMarket.cs` `Wants`: what they have of a thing they use, though it is not all they are owed.
- `RealmWild.cs` `Beasts`: short of coin they still sell, but slowly what brings them more alive than sold (2 in 100 a day times 1.6 × price / worth − 0.4, between 0.15 and 1).
- `RealmPlayer.cs` `Wanted`: such a household takes wool from a player at the door, in whole fleeces.
- `godot/MainFolk.cs`: play-through `--wool-only` (new); `--stand-only` says "try --seed 4" when it finds no raid.

## Measured with it (the same twelve lands)

| | year 4 | year 8 | year 12 |
|---|---|---|---|
| households owed clothes, in 100 | 62 | 24 | 25 |
| owed as much as they can be | 20 | 6 | 6 |
| clothes go for / cost to make | 858 / 388 | 243 / 259 | 225 / 309 |
| beasts a household | 7.5 | 7.7 | 8.4 |
| wool a day for 100 people | 0.77 | 0.68 | 0.53 |
| people in the land | 234 (244) | 381 (390) | 547 (579) |

Those still owed in years 8 and 12 are all households without the coin for twelve days' bread (looked at on lands 2 and 5). People are 5 in 100 fewer in year 12, within what lands differ by (one land 293 to 590, another 924 to 656). Measured before the door rule and the rounding to whole fleeces were added; those touch only a player.

## Tested

- New test `Homespun` passes (45 s) and fails on 610b85b ("only 0 households would take wool to spin").
- `--wool-only --seed 3` at 1600 by 900: exit 0, all steps good. The Marsh family of Yarton take 2 wool at 45, keep it, and a day later have spun and put on the set. Picture `99-shots/01-wool-at-the-door.png`.
- Whole set of tests on 610b85b with the patch, stopped after about 22 minutes of its clock: five fail.

## The five failing, and what is left to do

1. `WorkingBeasts.ClothesGetMadeAndWoolIsWorthSomething`: asked that wool fetch over 20 somewhere in year 11. With flocks kept there is by then plenty and it goes for 2 to 10. Test changed in the patch to also count a land where a third of a fleece a day is made for a hundred people. **Not run since.**
2. `SeedCorn.WhoeverHoldsGroundIsGivenTheMealOnTrustWhenThePotIsEmpty`: the household whose pot the test empties now has a flock to milk and kill, so it borrows no meal. `Empty` in that file now takes the beasts too. **Not run since.**
3. `Inns.AnInnkeeperWithNoAleToBeHadBrewsTheirOwnOutOfSpareGrain` (land 7): 132 of 316 dry days with grain in the house (limit a quarter). Four lands measured: innkeepers are dry on fewer days with the patch (land 7: 16 in 100 against 33), and of the dry days those with grain are 23, 10, 42 and 7 in 100 against 19 to 21. So land 7 alone is over; the test leans on it. **Not changed yet.**
4. `EmptyHouses.SomebodyPlayedTakesOldTimberFromARuinForWhatTheVillageAsks`: **not looked at.**
5. `LeftChest.WhoeverTakesTheGroundIntoUseFindsItInTheirWayAndWaits` ("Expected: 39"): **not looked at.**

Then: run the whole set to its end (1 h 20 m) and look at every further failure; run the online tests; play the long run-through once; measure once more with the door rule in.

## Open questions I had not settled

- Wool falls to 2 to 10 coins once flocks are up: a by-product in plenty. It then pays nobody to keep sheep for wool, villages turn to cows again, and it may swing. Twelve years show no shortage coming back, but longer runs were not made.
- Flocks of 8 a household instead of 3 are a change far beyond clothes: more cheese and meat, more herders (4 a land in year 8 against 2). Fewer households go hungry in the six-land runs. Nothing else was measured.
- Spinning takes four fleeces a set at home and one through weaver and tailor. Left as it was.
