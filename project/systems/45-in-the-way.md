# 45: building in somebody's way

Until now a player could put a wall between a household and the well, or all round its house, and nothing came of it: families reckoned their walk to the well as the crow flies. Nothing forbids it now either. It has a cost, to the household first and then to the builder.

## What happens

- **It costs them work.** Each household's way from its door to the well is reckoned over the ground as it stands and as it would be without the builder's squares. The difference, walked four times a day there and back, comes off their working day like the carrying of water (`Family.GoesRound`). 12 m further is about a third of a per cent of the day; no way at all is the whole day.
- **They reckon it up** (`Hindrance`: `Extra` metres, `ADay` coins, `Owed`). What they lose a day at a day's pay there is added to what they hold against the builder.
- **They ask.** The builder's page says who walks how much further and what they hold, with a button to pay (`Realm.MakeGood`). Who pays every day is left alone, and the wall stands.
- **They go to the village** when their patience is out: after 2 to 8 unpaid days, the restless sooner (`Realm.BearsDays`). From then on that household will not deal with the builder, and the village sees no more building of theirs there (`WhyNotBuild` says so).
- **They pull it down** when what they are owed has grown to what the pulling down would cost them (8 squares a day at a day's pay): only the squares on the way they used to take. The builder owes for that work too. A household shut in does not wait: the same day.
- **Several households in one way** reckon together, and then it is the village that clears it and adds the cost to the builder's ground debt.
- Out of the way and paid, nothing is held against the builder any more.

## For the screen (prototype thread)

- **Needed:** `Realm.PulledDown(who)` gives the squares others have pulled down. The land already treats them as open: people walk through, and `SetBuilt` leaves them out however often the list is sent. Please take the pieces on those squares off (all floors), give back what you give for a piece taken down or less, and then call `Realm.ClearedAway(who)`. Until that call nothing can be built on them ("What stood here was pulled down. Clear away what is left of it first."). Until this is wired the pieces still stand on screen.
- **Worth calling when a piece is put up:** `Realm.WouldBeInTheWay(who, squares)` gives a sentence if the new squares would lengthen or cut somebody's way ("The Coldwell family would walk 12 m further to the well, and hold you to it."), or null. It is a warning, not a refusal. It reckons the whole village ground once, so call it on placing, not every frame.
- `Stead.Hinders`, `Stead.WayWord`, `Realm.Hindered(who, family)` for anything you want to show. My page (J) lists them already.
- `Walker.Size` (asked for with 44): 1 for the full-grown, 0.4 rising to 1 at fourteen for troll young. 0 means nobody set it: draw as 1.

## For online play

`Realm.MakeGood(who, family)`, `Realm.ClearedAway(who)`, `Realm.PulledDown(who)`, `Realm.WouldBeInTheWay(who, squares)`, `Realm.Hindered(who, family)`. HostYards builds through `SetBuilt`, so it needs the same step as the view: pieces off the pulled-down squares, then `ClearedAway`. `Walker.Size` is a new field on the walker.

## Choices Claude made, easy to change

Four walks a day (the same as ground rent), 8 squares pulled down in a day, 2 m as the least that is felt, 2 to 8 days of patience.

## Measured

- Year 2, a place of 21 where a day's pay is 260: eight squares round the Coldwell family's house with one left open made their way 12 m longer, 1.65 coins a day. They went to the village on day 6 and pulled down two squares on day 41, when they were owed 60 and the pulling down came to 55. All round: three squares down the same day, and 618 held against the builder (a lost day for two and the work of pulling down).
- In a grown village few households can be shut in at all, because ways people have worn may not be built on: 2 of about 45 in seed 3 at year six.

## Checked

- Three new tests (`tests/LivingWorld.Tests/Ways.cs`) pass, and the seven building and ground rent tests it touches.
- With nobody playing a land comes out the same as with 44, line for line (seeds 1 and 4, 30 years: 1,356 and 741 people).
- `--stone-only`, seed 3, exit 0: eight squares round the Dyer family's house in Ravenbrook, one left open: 5 m further, 0.6 a day, asked; told the village after 5 unpaid days and no more building there; paid 4 and cleared, nothing held; all nine squares: two pulled down the same day, 523 held. Pictures in `45-shots/`.
- The play-through sets the squares directly. Put up as real posts through `Built.PutAt`, only 2 of 8 went up: the view's own piece rules keep further off houses than `WhyNotBuild` does (in BUGS.md).
Patch: `45-in-the-way.patch`, on fd3bfe1. Game and server build with it there.
