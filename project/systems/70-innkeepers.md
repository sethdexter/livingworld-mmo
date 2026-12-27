# 70: too many innkeepers, and none of them with ale

From the bug list: village innkeepers without ale, and so many of them that an evening's cheer went for one coin.

## What I measured first

Four lands, twenty years, before any change:

- 16 to 24 people a land were innkeepers, about one household in eight.
- Together they put 45 to 80 evenings of cheer before the villages every day. People asked for 6 to 14 and paid for 4 to 10. Beds: 4 to 6 asked for a day, 1 to 2 taken.
- Counting the work wanted per hand, every other trade had between a fifth of a day and five days. The innkeeper had a fiftieth of a day.
- A third to a half of innkeeper days were days without ale in the house.
- Cheer's price fell to 1 coin in the land I looked at most.

## The cause

Two things in how somebody weighs a trade before taking it up (`Reconsider` and `Prospect` in `RealmLives.cs`):

1. **An idle bar was counted as a free day.** A craftsman with little custom works until the shelves are full and does something plain on the other days, and the reckoning adds that side work to what the craft brings. It added it for the innkeeper too. But an innkeeper with ale in the house stands at the bar all day, custom or none. So the trade looked as good as the best plain work, plus a little, to everybody.
2. **Custom was counted by what people ask for, not by what they pay for.** Beds are asked for five times as often as they are taken, at a price near two thirds of a day's pay. Every would-be innkeeper counted on a share of all the asking.

## What changed

- Side work is no longer added for a trade that serves. Its people wait for custom, as the healer and the priest already did.
- The custom for a service is what is bought, plus what is asked for beyond what is on offer (`Realm.Custom(market, ware)`). Where nobody serves yet, the asking is all there is to go by, so a village without an inn still gets one.

No chance, no new numbers.

## Numbers

Twelve lands, twenty years, with and without:

| | before | with 70 |
|---|---|---|
| Innkeepers at year 20, twelve lands together | 287 | 117 |
| Innkeeper households, share of all (years 10 to 20) | 7.9% | 3.6% |
| Innkeeper days without ale | 33% | 26% |
| Evenings of cheer offered a day | 758 | 567 |
| Evenings of cheer sold a day | 56 | 59 |
| Cheer's price, middle land of twelve | 17 | 20 |
| Cheer's price, cheapest land | 1.3 | 8.4 |
| Beds taken a day | 18 | 15 |
| Scribes at year 20 | 37 | 3 |
| Healers, priests, brewers at year 20 | 34, 59, 44 | 31, 65, 53 |
| People at year 20 | 8,766 | 10,214 |
| Starved in twenty years | 247 | 188 |

Innkeepers by land at year 20: 24, 17, 18, 16, 44, 7, 36, 40, 9, 23, 47, 6 before; 20, 2, 12, 6, 9, 5, 7, 19, 4, 12, 15, 6 with 70.

As much cheer is sold as before, by fewer than half the innkeepers. People are up by a sixth over twelve lands. Single lands swing by hundreds from chance, so I would not lean on that figure, but it goes the way one would expect when 170 people stop standing at bars nobody comes to.

Scribes fell the same way and for the same reason: 37 sat at their desks all day for about eight letters a day in twelve lands. Three remain. Healers and priests were never reckoned with side work and are unchanged.

Days without ale are down but still one in four. What is left is brewers short of ale to sell (in four lands 4 to 17 mugs of ale a day are asked for and not got, of 20 to 100 asked for), not innkeepers crowding each other.

**Lands with nobody playing change.**

## Left open

- Where a market is so poor that nothing pays, people stay innkeepers because nothing else is better, and cheer stays cheap there (seed 1 at year 20: 20 innkeepers at one market, where every other trade is reckoned at 12 to 19 coins a day against 20 for idling). That is a poor market, not the innkeeper's rule.
- A bed still goes for 60 to 240 coins a night, and six beds in seven asked for are not taken (104 asked a day in twelve lands, 15 taken). Why travellers ask and do not pay is not looked into.
- Villagers ask for little cheer: about 107 evenings a day among 10,000 people in twelve lands, and they buy half of it.
- Scribes: three left in twelve lands. Right by the rule, but letters may be wanted too seldom.

## Tests

- New: `Cheer.TheCustomForAServiceIsWhatIsBoughtAndWhatIsAskedForBeyondWhatIsOnOffer`, on a market set up by hand.
- The whole suite once on 6309404 with 70 (316 tests, 52 minutes): 308 passed, 8 failed, none of them in the new rule. All eight leaned on one land's history and are reworked to stand on what they mean; all eight pass again, run by themselves:
  - `Ways` (a household shut in): the ring was partly closed by a neighbour's ground that was given up overnight. The helper now asks the same land, run on a day by itself, whether the ring still holds.
  - `Walls` (floor and wall): the helper also checks that walls along the far side alone shut the same household in.
  - `Horses` (a day's going): where the horse brings the trader all the way, further means further than the one on foot got.
  - `EmptyHouses` (old timber): takes the first of four lands in which a house of a living village has just fallen.
  - `Marches` (people come for a purse; whoever is there has their share): both try every village and camp, not only each land's biggest village, where a camp can want more hands than hear of it. They now take one to two minutes instead of eleven to twelve.
  - `LeftChest` (in their way): a spot may be taken into use the very next day.
  - `Home` (a night at home): a family come to the land that night brings its own coin.
- Made on 6309404, moved onto 6001a0a (which since then touches only `RealmFray.cs` and `RealmFrames.cs` in the simulation). `git am`, then the view, the server and the tests build.
- No play-through: nothing on screen changes.

## For the other threads

- New public name: `Realm.Custom(Market, Ware)`, static. No new action for a played person.
- Comparison files for lands with nobody playing: `/tmp/w70.1.txt`, `/tmp/w70.4.txt`.
- Found on the way and written in `BUGS.md`: `Streets.Supposing(gone)` puts plain ground where a hand-built square is taken away, so the way without it can come out longer than the way with it; and `WouldBeInTheWay` answers for today only.
