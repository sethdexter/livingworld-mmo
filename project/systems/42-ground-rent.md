# 42: rent for ground built on inside a village

Made on bc2fa1f.

New file `Realm/RealmGround.cs`, hooks in RealmBuilt.cs (SetBuilt, WhyNotBuild) and RealmPlayer.cs (PlayersDay); screen in godot/MainStone.cs and the stone play-through in MainFolk.cs. New tests `GroundRent.cs`; one line of `BuiltGround.cs` changed.

## The rule

Inside a village (nearer the well than its furthest house, `Streets.Reach`) a 2 m square somebody has built on by hand is a square nobody else's house can stand on. Whoever would have built there builds at the edge and walks that much further every day. What those steps are worth at a day's pay in that place is what the village wants for the square, by the day:

    rent per square = 2 x (reach - distance from the well) x 4 walks a day / walking pace / hours in a day
                      x grown people in a household there x a day's pay there / 16 squares to a house

So ground is dear by the well of a big place with good pay, next to nothing at its edge, and free beyond the last house. Nothing is a fixed price: it moves with the place's size, households and pay. In the play-through (seed 3, year 7) 16 squares 14 m from the well of the largest place, 305 people, cost 11.4 coins a day; a stall's pitch there costs 12.

It is paid each day from the builder's coins to the village chest (like the hay), so the market there owes that much less in dues. What cannot be paid is owed. With more than 10 days' rent owed (`Realm.RentWaits`) the village lets them build no more there (`WhyNotBuild` says so). With more than 40 days' owed (`Realm.RentHolds`) it holds what stands there: `SetBuilt` keeps those squares even if the list leaves them out. Paying the debt (it is taken as soon as they have coins) ends both. Pulling everything down does not get rid of a debt.

## For the screen and the server

- `double Realm.GroundRent(Point at)`: what one square here would cost a day. 0 outside a village. Good for the build prompt before a piece goes up.
- `Stead? Realm.SteadOf(Settler who)`; on `Stead`: `Rent`, `Owes`, `RentIn(place)`, `OwesTo(place)`, `Word` (what the village says today).
- `bool Realm.GroundHeld(Settler who, Point at)`: ask before letting a piece be taken down. The land refuses anyway.
- No new player action: the rent is taken in StepDay.
- My own page (the pack page with the stone rows) has a line with what the player's ground costs and what building where they stand would cost.

## Checked

- 7 tests: 3 new (dear by the well, cheap at the edge, free beyond; paid by the day and coins balance; no more building, then held, then free again once paid) and the 4 older building tests. `BuiltGround.WhatIsBuiltByHandIsKeptClearByEverybodyElse` now asks that nothing stands after pulling down, since the debt stays on the books.
- With nobody building, nothing in a land changes (the day's step does nothing without a stead).
- Stone play-through (`--folk-shots <dir> --stone-only --seed 3`), picture 00k in systems/42-shots/. The play-through tells the land about 16 squares directly, so no pieces are drawn in the picture; the page line is what it shows.

## Still fixed, not from needs

- 4 walks a day, 16 squares to a house, and the 10 and 40 days of patience.
- A village that holds a building does nothing with it. No family moves in.
