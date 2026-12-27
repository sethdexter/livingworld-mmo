# 50: somebody who walks in takes a let bed for the night

Patch `50-walk-in.patch`, made on 378d0da (49 and online 21, 22 merged). Asked for by the online thread, so that inns kept by players have players as guests. Touched: `Realm/RealmGuests.cs`, one line each in `RealmKeep.cs` and `RealmHome.cs`, `godot/MainHome.cs`, `MainFolk.cs`, tests in `Guests.cs`.

## What it does
- `Realm.LetBedAt(Settler guest, Point at)`: the nearest let bed of **another** keeper within 3 m, as `BedToHave(Bed, Hostel, Price, Why)`; `Free` when `Why` is null. It cannot be had when somebody has paid for it tonight, when the guest has paid for another, when nobody is there to open the door (`DoorKept`), when in winter no logs lie by for its fire, when travellers and other guests have taken every fit bed, or when the guest has not the coin. Null where no such bed is in reach.
- `Realm.TakeLetBed(Settler guest, Point at, int price)`: pays for tonight, refused if `price` is not what the bed asks now. The coin goes into the keeper's box less the village's dues, and counts in the market's lodging sold and paid, as a traveller's does. The bed is theirs for this one night (`Berth.Guest`, `GuestOn`, `GuestPaid`).
- The night: last seen within 30 m of the bed, or away from the game (`Settler.Lodges`), they slept there: `Night.Bed`, it mends as any bed, `Settler.SleptUnder` is the `Hostel.Id` (so the server can say whose roof), `NightWord` says what it cost. Seen elsewhere, the bed stood empty, the coin stays the keeper's, and their night is whatever it was out there.
- In winter the guest's fire burns the keeper's logs as a traveller's does. If the logs were taken away after they paid and the keeper's own fire is not near, the night is `Night.Cold`.
- The keeper reads a guest who walked in exactly as a traveller: `Hostel.LastNight`, `Guests`, `Word`.
- **Coins back**: `LetBed(keeper, at, false)` and `BreakUpBed` on a bed somebody has paid for tonight first give the guest all they paid: out of the box, then out of the keeper's purse, and the dues back from the village. If box and purse together do not cover it, both are refused and the bed stays.
- Changing the price after a guest paid does not touch that night.

## Day order, for the server
A bed taken on day D is slept in at the next `StepDay`, which runs with `Day == D`: `Sleep` for each settler (the guest), then the hostel's reckoning, then the market, where travellers take beds for the night after. So travellers and a guest cannot take the same bed: `LetBedAt` counts what travellers took at the last market.

## Checked
- `Guests` tests (3, lands of eight years) and Home (4): 7 pass on 378d0da. The new test keeps travellers out with a tenfold price so that every night in it is the guest's.
- Nobody playing, seeds 1 and 4, 30 years: identical to 45 to 49 (1,356 and 741 people).
- `--folk-shots <dir> --guest-only --seed 3` (script `/home/user/guestshots.sh`), exit 0. Nobody else plays there, so a second settler stands in as keeper of the prototype's hut at Penwood: two beds let at 5; refused at 6; at 5 the guest pays 5 (dues round to 0 at that price); slept there and mended 25, "You slept in the bed you paid for. 5 coins."; the keeper reads "A traveller slept under your roof and left 5 coins in the box."; paid again, the keeper took the bed back and the guest had 495 coins as before. Pictures in `50-shots/`.

## Not done
- More than one night at a time, a guest's things kept in the room, food and ale with the bed.
- A settler has no name in the land, so the page says "somebody's roof"; the server knows the keeper through `SleptUnder`.
