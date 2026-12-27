# 49: beds let to travellers

Patch `49-guests.patch`, made on a899896 (48 and online 20 merged). New: `Realm/RealmGuests.cs`, `tests/LivingWorld.Tests/Guests.cs`. Touched: `RealmHome.cs` (a let bed is not the keeper's own), `RealmMarket.cs` (one line: let beds join the day's offers), `RealmPlayer.cs`, and four places that asked "is this person a stall's clerk" now ask `KeepsFor` (clerk or host); `godot/MainHome.cs`, `MainFolk.cs`.

The piece planned as 49, firewood for villagers, was not needed: households already burn wood every day, more in winter and under a leaking roof, and fall sick when cold (`RealmLives`, `Family.Cold`).

## What it does
- A bed of the player's own (48) in a village where a market is held can be **let by the night**. It stands on offer with every innkeeper's bed in that market. Buyers are the ones the land already had: traders spending the night at a market away from home (up to twice what a bed has gone for there) and villagers who put somebody up for part of a night. They take the cheapest of the beds they come across.
- The first bed let asks what a bed has lately gone for in that village (`GoesFor`); the keeper may ask more or less. Dues go to the village as on any sale.
- **Somebody has to open the door**: the keeper, if seen by a bed or asleep at home since yesterday, or a villager hired for what they ask for a day, paid out of the box. With too little in the box they go home.
- **Winter**: a guest's bed wants a fire. One fire does for every bed within 6 m; its logs (as in 48: 3, 2 or 1 by walls and hearth) must lie in the keeper's chest by the bed. The keeper's own fire, on nights they sleep at home, does for the beds round it. Without logs the beds are not offered.
- The keeper sleeps in a bed that is not let.
- Coin goes into a box at the beds (`Hostel.Till`), taken out or put in only by the keeper standing at one of them.

## What came of it (seed 3, Penwood, 55 people; seed 1, Langcrag, 109 people)
- Penwood: a bed goes for 5. At 10 a night no guest in 120 days; at 3 about 60 nights in 120 days. Somebody to keep the house asks 48 a day, so a hired host loses money there. A small place cannot keep an inn with a servant; the keeper has to be at home.
- Langcrag: a bed goes for 29. At 29 about 50 nights in 120 days with three beds, about 1,500 coins. At 15, about 65 nights and 1,000 coins.

## For the other threads
All are Realm methods taking the Settler and a Point, checking nearness (3 m of the bed) themselves: `WhyNotLet`, `LetBed(who, at, let)`, `SetBedPrice(who, at, price)`, `HireHost`, `SendHostHome`, `MoveTakings(who, at, into)` (negative takes out). To show: `Hostels` (`Hostel`: Keeper, Place, Asks, Till, TookToday, Host, Wage, Offered, LastNight, Guests, Word, WordOn), `HostelAt(who, at)`, `BedsLet`, `BedsFit`, `DoorKept`, `HostAsks`, `GoesFor(place)`, `Berth.Let`.
- Online thread: nothing is needed for guests to come. A keeper who is offline (`Settler.Lodges`) does not open the door, so offline letting needs a host. Another player cannot yet take a bed in a player's house.
- Prototype thread: no new pieces; the buttons are on page J at the bed.

## Checked
- `Guests` tests (2, each a land of eight years) pass, with Home (4), the quick Chests tests and the stall tests: 15 on a899896.
- Nobody playing, seeds 1 and 4, 30 years: identical to 45 to 48 (1,356 and 741 people).
- `--folk-shots <dir> --inn-only --seed 3` (script `/home/user/innshots.sh`): three beds in the prototype's hut at Penwood, two let at 5; 2 travellers by day 725 and 20 coins in the box; twenty days away with nobody at the door, no guests; Joan Reed hired for 48 a day, and a traveller let in while the keeper was 600 m off. Pictures in `49-shots/`.

## Fixed numbers, chosen by Claude
60 m for the keeper to count as at the door; a part of a night counts as one guest; the page's price steps of a tenth.

## Not done
- Another player as a guest (online), guests who steal, food and ale for guests (the innkeeper's cheer), a host standing at the house on screen.
- Villagers who shun the keeper still take the bed: the market does not know whose bed it is.
