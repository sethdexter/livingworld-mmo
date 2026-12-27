# 71: houses that were never done

From the bug list (69): about a quarter of household-days were spent in a house that is roofed but not finished again after it was redrawn, to be enlarged or refitted for a trade.

## What I measured first

Four lands, twenty years, before any change:

- 22 to 27% of household-days were in a roofed but unfinished house.
- Most of it was houses refitted for a trade. Two refits in three were done in about two weeks. One in three was never done: half of those had stood so for three to five years (a year has 120 days), the longest for 2,300 days.
- The stuck houses wanted no planks and no work. Everything of the drawing stood. Yet thousands of planks lay on their plots (2,808 on one whose whole house holds 91).
- Enlarging a house was fine: done in two to five weeks at the median.

## The cause

When somebody takes up a trade that has a bench, the house is drawn again with the bench in it (`Reconsider` in `RealmLives.cs`, `House.Redraw` in `Homes.cs`). A small house has no room for a bench, so the new drawing is the one that already stands. `Redraw` then left the house with a list of pieces to put up in which every piece was already up, and nothing ever looked at that list again, because looking happens when a piece is put up.

So the house was never done. What followed from it:

- On every idle day somebody of the household went to the plot, found nothing to put up, and hewed logs into planks for it instead. Those planks lay there for good.
- A house that is not done cannot be drawn again: no bench when somebody else of the household took up a trade, and no enlarging.

## What changed

- A drawing that asks for nothing the house has not got is done as it stands (`House.Redraw`). A house kept from before in that state counts as done the next time anybody works on it (`House.Build`).
- Taking down a piece of the old drawing wants hands and no planks, so it no longer waits for planks on the plot (`House.TakesDownNext`, used in `Raise` and where a household hires builders).
- Planks left over on the plot of a house that is done come indoors, into the household's stock (`Work`).

No chance in any of it, no new numbers.

## Numbers

Twelve lands, twenty years, with and without:

| | before | with 71 |
|---|---|---|
| Household-days in a roofed but unfinished house | 24.9% | 6.2% |
| By land | 20 to 29% | 5 to 8% |
| Refits for a trade begun | 1,556 | 1,162 |
| Of them not done at the end | 568 | 20 |
| Days a refit takes, median by land | 3 to 32 | 2 to 5 |
| Household-days spent in a refit | 405,450 | 17,345 |
| Houses enlarged | 1,529 | 1,463 |
| Household-days spent enlarging | 92,417 | 61,132 |
| Planks lying on the plots of finished houses at year 20 | 5,291 | 24 |
| Household-days with more people than beds | 32.3% | 32.4% |
| People at year 20 | 10,214 | 10,003 |
| Starved in twenty years | 188 | 183 |

Fewer refits are begun because one that changes nothing is no longer counted as begun. People are the same within chance (single lands swing by hundreds).

**Lands with nobody playing change.**

## Left open

- A third of household-days have more people in the house than its beds hold, with or without this. A household enlarges only with more than ten days' pay in coin. Whether that is want of coin or of timber is not looked into.
- Houses that reach their roof and then wait for furniture (table, benches, beds: 4 to 12 planks) belong to households with no coin who are out foraging. That is want, not a fault.
- What is still unfinished (6%) waits for hands: the household works at its trade first and at the house on idle days.

## Tests

- New: `Homes.A_house_refitted_for_a_trade_is_done_when_nothing_is_left_to_do`. Sixty houses refitted: without room for a bench the house is done at once and wants nothing; with room the bench takes planks and work and then it is done. It fails on the build without the fix.
- The whole suite once (317 tests, 27 minutes): 314 passed, 3 failed, none of them in the new rule. Those three, and a fourth from a first run that was cut off, leaned on one land's history and now stand on what they mean; all four pass run by themselves:
  - `EmptyHouses` (a ruin carried off): a ruin somebody took timber from can be a household's home by the evening of the same day.
  - `WildAndHerds` (trolls who strip their valley): hungry trolls go for villages and roads, which feeds them too. The test now takes the camps furthest from anybody and counts only where they took nothing from people.
  - `AKeptLand` (a saved land goes on as it would have): the stall is opened in the widest place where a market sits, not the widest place.
  - `Inns` (an innkeeper lets only beds that stand empty): one test over two lands, and further lands only until some innkeeper has a bed to spare.
- No play-through: nothing on screen changes. The houses in question stood whole all along; they only never counted as done.

## For the other threads

- New public name: `House.TakesDownNext`. No new action for a played person.
- A saved land keeps its stuck houses until somebody of the household next works on the plot; then they are done and the planks come indoors.
- Comparison files for lands with nobody playing: `/tmp/w71.1.txt`, `/tmp/w71.4.txt`.
