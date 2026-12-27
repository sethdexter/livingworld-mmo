# 24, the wild runs out

Against ae09ae9. odyssues, 14:59: "so things take resources". What came from nothing until now, and no longer does:

- **Fish, game, wild greens, grass, clay** (`Realm/RealmWild.cs`, `Realm.WildStock`): a stock for each 400 m of land. `Take` lowers it, `Grow` brings back what lives out of what was left, by season; clay comes back at 2% a year. Fishers, hunters, gatherers, potters, hungry families and trolls all draw on the same stock. Each goes where it is worth the walk that day, so grounds near a village thin out and people go further. Felling takes the game's cover, ploughing takes the grass. `Take` and `Finds` are public, so the player can fish or hunt later.
- **Stone**: each quarry holds 8,000 to 128,000 stones, and is worked out like a mine.
- **Beasts**: each family owns some (`Family.Herd`). A few stay by the house; the rest go out with the herders, who live by the milk, the wool and a quarter of the young. They need grass (`Settlement.Flock, Hay, Fat, Minded`) and hay for the winter, mown by herders, and by farmers with nothing left to weed. What cannot be fed is sold to the butcher. Raiders drive beasts off, up to what they can carry. Families bring 2 to 20 with them.
- **Trolls** eat from the stock too; one valley stripped bare leaves them hungry.
- **Stalls and wells** are solid on foot, for the player, guards and trolls (`StandInTheWay` in godot/RealmFray.cs).

## Your two findings

- **Slow growth.** Not seed or repairs, mostly. Newcomers were put off by two shortages that were not real: a stall out of bread counted as want for families with days of food at home, and what a family had gone without was only ever added to, never taken off when they got it. Six lands after 20 years: 2,658 people with 23, 4,238 now (4,115 before 22). Hunger stays under 0.01.
- **Wells falling in on the same day.** They were built the same day, rotted at one rate, and a well's four boards were never "bad enough" to mend before it fell in. Now rates differ and wells are mended.
- Also: dues now cover upkeep, because repairs had emptied the chests that pay guards.

## Checks

- 7 new tests (`WildAndHerds.cs`) and the land, house and fighting tests pass. One old test changed: guards on more than 20 days in 8 years is now on any day, because a walled village seldom finds a guard worth a whole wage (what one saves came to about 0.4 of what one asks).
- The whole play-through exits 0. Its chase check now looks at each step: it used to join the places a guard was at from frame to frame, which cut corners. No guard gave chase by themselves in that run, so only the staged chase was seen.
- Not run: the older town's own tests; please run the whole suite.

## Left as it was

- No beasts are drawn. If you want them: `Settlement.Flock` says how many, and people with `Acting == Job.Herder` stand where they graze.
- Kitchen gardens still give greens with only labour. The player cannot fish or hunt yet.
- Fish and game stay plentiful at a few hundred people (about 90% left near villages, down to a third or half at the worst spots).
