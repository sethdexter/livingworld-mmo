# 51: a bar in a house of one's own serves cheer

Patch `51-bar.patch`, made on 7816b03 (50 and online 23 merged). New: `Realm/RealmCheer.cs`, `tests/LivingWorld.Tests/Cheer.cs`. Touched: `RealmGuests.cs` (the bar shares the letting's box, door and day), one line in `RealmHome.cs`, `godot/MainHome.cs`, `MainFolk.cs`.

Checked first that it did not exist: villagers want an evening's cheer by how sociable they are and buy it from innkeepers (`Wants(Ware.Cheer)` in RealmMarket.cs); a player could brew ale at a bench and sell it at a stall, but not serve cheer, since benches leave out services.

## What it does
- **A bar** on a floor of the player's own in a village where a market is held takes what an innkeeper's does, read from the innkeeper's calling: 14 planks, 8 pots, a tool, and 3 days of work (`MakeBar` puts in the rest of the day, `WorkOnBar` each day after).
- **Cheer** served over it stands on offer with the innkeepers' at that market. A day's offer is what one person serves (24 evenings) as far as the **ale laid by** goes: three quarters of an ale to an evening, drawn from the keeper's chests within 6 m of the bar. Villagers buy it exactly as they buy an innkeeper's: the cheapest they come across, if it is worth it to them.
- It needs **somebody to serve**: the same rule as the beds' door (the keeper about since yesterday, or the hired host, paid out of the same box).
- The first time it asks what an evening's cheer has lately gone for there (`CheerGoesFor`); the keeper may ask more or less.
- No ale, nothing served. Ale taken away during the day: what was served is served, and nothing is offered the next morning.

## What came of it
- Penwood (seed 3, 55 people): cheer goes for 12 an evening. On the first day of serving 14.3 evenings were bought, 172 coins into the box for 10 ale. A bed there goes for 5 a night. So in a small village the bar, not the beds, is what could pay a host's 48 a day.
- Langcrag (seed 1, 109 people): 6 evenings within the first days in the test; with a hired host and the keeper away it goes on.
- That cheer pays this well fits the old note in BUGS.md that lands hold many innkeepers.

## For the other threads
Realm methods taking the Settler and a Point, checking nearness (3 m of the bar) themselves: `WhyNoBar`, `MakeBar`, `WorkOnBar` (returns days still to do), `BreakUpBar`, `ServeCheer(who, at, serve)`, `SetCheerPrice(who, at, price)`; `HireHost`, `SendHostHome`, `MoveTakings` and `HostelAt` now work at a bar as at a let bed. To show: `Bars` (`Bar`: Id, Keeper, At, Done, Ready, Serves), `BarOf`, `AleBy(bar)`, `CheerToServe(hostel)`, `CheerGoesFor(place)`; on `Hostel`: CheerAsks, CheerOffered, ServedLast, Served, AleDrawn. Constants `PlanksForABar`, `PotsForABar`, `BarDays`, `CheerADay`, `AleInCheer`.
- Prototype thread: the build menu's `bar_counter` piece could call `WhyNoBar` and `MakeBar` as bed and hearth do. Until then it is built on page J, and `DrawHome` draws it with that kit piece (so one placed by hand as well would stand twice).
- Online thread: bars are not in the frames; the view reads `Realm.Bars`. An offline keeper serves only through a host.

## Checked
- `Cheer` test (one land of eight years: kit, days of work, no ale, ale, tenfold price, keeper away, host, saved and read, taken down) with Guests (3) and Home (4): 8 pass on 7816b03.
- Nobody playing, seeds 1 and 4, 30 years: identical to 45 to 50 (1,356 and 741 people).
- `--folk-shots <dir> --bar-only --seed 3` (script `/home/user/barshots.sh`), exit 0: a bar in the prototype's hut at Penwood, 1 of 3 days done the first day, finished on day 3; nothing served unfinished; 60 ale in a chest two steps off; 14.3 evenings served, 10 ale drawn, 239 coins in the box; with the 50 ale taken out nothing served for six days. Pictures in `51-shots/`.

## Fixed numbers
None new: kit, days, cheer a day and ale to an evening are the innkeeper's; 6 m and the door rule are those of 48 and 49.

## Not done
- Food with it (cheer is ale only, as an innkeeper's), a player drinking at a bar, guests of the beds drinking more, the keeper's own time behind the bar (being about is enough).
- The pots do not break and the bar does not wear.
