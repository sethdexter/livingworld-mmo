# System 4: crime and the law

Patch `04-law.patch`, on top of 03. New: `Law.cs`, `LawTests.cs`. Small hooks in `HireBoard.cs`, `Trades.cs`, `Premises.cs`, `Shops.cs` and `Town.cs`.

The law is Claude's addition to the concept, not something odyssues has confirmed. Every number is at the top of `Law.cs` in `Justice`, and nothing happens unless a settler commits a crime. The one exception is the last point below.

## What happens by itself

- There are no safe or lawless places. A theft, robbery or killing matters only if somebody saw it: 28 m by day, 9 m by night, 6 m from indoors.
- A witness knows who it was only if their household has dealt with the settler before (trade, jobs, renting). Six dealings and they know the face for certain. A stranger can only describe the clothes.
- In the evening witnesses decide whether to tell a guard. The victim always does. Others do it for a friend or because it was grave, and keep quiet for somebody they deal with often.
- A name stays with the guards until it is settled. A description fades after 12 days, and changing clothes defeats it. A hood hides a wanted face, unless the clothes were described too.
- People who know will not trade, hire, let a room or buy from the settler.
- A killed townsperson is dead for good.
- Townsfolk who steal from stalls were caught 35% of the time. That now follows the number of fit guards for the size of the town, so a town that lost its guards to trolls has more theft.

## What the screen calls

- `settler.Dress(look, hooded)` when the player changes clothes. `look` is any number that stands for the outfit.
- `Steal(settler, person, count, point, hourPart)`, `Rob(...)`, `Kill(...)`. Each returns a `Deed`: `Done`, `Say` (a line to show), `Coins`, `Goods`, `Seen`, `GuardsSaw`.
- `GuardsWhoKnow(settler, point, hourPart)`: the guards close enough to recognise them. The screen has these give chase.
- `Arrest(settler)` when a guard catches them: takes the fine, repays victims, and returns the coins paid and the days in gaol. The screen has to pass those days.
- `FineOn(settler)`, `Wanted(settler)`, `Shuns(person, settler)`.

## Not done

Bounties that other people collect, stealing carriage loads, and crimes between players. Crimes are not saved. What a dead player drops is still odyssues' open decision, and nothing here settles it.
