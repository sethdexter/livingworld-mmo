# 67: tests that leaned on one land's history

65 and 66 changed lands with nobody playing, and only the touched tests were run for them. The online thread found three failures on 65. The whole suite on 66 (314 tests, 37 minutes) found five more. None was a fault in a rule: each test took something for granted about one seed's history, or about a rule older than a later one. No rule changes in this patch, so lands and the screen are as they were.

| Test | Why it failed | What it does now |
|---|---|---|
| `GardensAndTeams.AnOxIsNotAtTwoPloughsAtOnce` | A household with a horse drew more than its oxen alone could: horses plough too | Bounds the day's draught by oxen plus horses (`Realm.HorsePulls`, now public), counting a beast bought that morning |
| `GroundRent.TheVillageIsPaidByTheDayForWhatStandsOnItsGround`, `GroundRent.WhoDoesNotPayBuildsNoMoreAndThenTheVillageHoldsItUntilTheyDo` | The ground the test picked came to bar a household's way, and their complaint came before the word on rent | Picks ground that is in nobody's way (`WouldBeInTheWay`) |
| `BuiltGround.WhatIsBuiltByHandIsKeptClearByEverybodyElse` | Its builder had 100 coins and owed 7,196 of ground rent after six years, so the village rightly held the building; and a hindered household had cleared 5 of 126 squares | Gives the builder coin for the rent, and checks the squares that still stand (three quarters at least) |
| `Chests.HungryNeighboursAndRaidersComeForWhatStandsInTheOpen` (seed 3) | It compared visits in two lands that differ by eight squares; after ten years they are different lands (19 at the walled chest against 11 at the open one) | One land, two chests a few steps apart: the walled one is harder to get at (`Realm.Hard`), somebody comes for the open one, coins add up. Visits are no longer counted against each other |
| `Doors.BreakingInIsAWrongWorthWhatMakingItGoodCosts` (on 65) | A door broken the day after was worth 139, the test had reckoned 138 the day before | Reckons the mending at that day's prices |
| `Guests.ALetBedIsAsMuchLodgingAsItsRoomShelters` (on 65) | Three travellers who had paid at the morning market were counted that night, after the test had told the land the beds had no roof | Lets a day pass before it starts counting. The point about `GuestBeds` and a market moving does not arise: a bed can only be let where the market is held, and a seat never moves |
| `Cheer.ABarTakesAnInnkeepersKitAndDaysOfWorkAndServesOutOfAleLaidBy` (on 65) | Not looked into; it passes on 66 and on the newest head | Unchanged. It still leans on seed 1 having people who want an evening's cheer within 40 days (BUGS.md) |

## Checked

All ten tests pass on c282032 with this patch. git am, the view, the server and the tests build clean.

## Worth knowing

- Found on the way, for the bug round: over ten years a walled chest was come for about as often as an open one a few steps away (7 nights against 5 in seed 1). Walls make each try fail more often, but who knows of a chest and who was caught at it decide who comes. Whether walls should also keep people from trying is a design question.
- The whole suite takes 37 minutes on four cores. Any piece that changes lands with nobody playing should run it once at the end, in the background.
