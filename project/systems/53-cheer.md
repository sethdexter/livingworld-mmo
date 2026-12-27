# 53: what an evening's cheer does, and drinking at somebody's bar

Villagers have wanted cheer since the first trades: the want grows by the day with how sociable the head of the household is, they buy an evening when they can afford it, and a household that goes without counts it among what it does without, which makes its village a poorer place to live. For somebody played, cheer did nothing, so nobody had a reason to walk into a bar. Now it does, and by the villagers' own measure.

## What it does

- **The want.** Somebody played comes to want an evening's cheer as a villager of a middling nature does: 0.08 of an evening a day, stopping at three, the same rule and the same stop as a household's (`Settler.CheerDue`). Only for those whose days the land is told (as with thirst); whoever nobody plays looks after themselves.
- **What going without costs.** Up to one evening owed nothing is felt. Past that their work goes heavier (`Realm.Heart`), a tenth at the most when the want has stopped growing, after about five weeks. It counts in everything that uses their day: fields, the bench, felling, building.
- **Having it.** `Realm.CheerAt(guest, at)` finds an evening's cheer where they stand: over a bar somebody else keeps (3 m), or at the nearest village innkeeper's (30 m of their house). `Realm.TakeCheer(guest, at, price)` pays for it at the price shown, refused if it changed. One evening a day; the want is one less.
  - At a player's bar the coin goes into the keeper's box less the village's dues, the ale comes out of the chests by the bar by the innkeeper's measure, and the keeper reads of it the day after with the rest ("Your bar served ..."). Not to be had when nothing is served, nobody keeps the door, the ale has run out, or the day's 24 evenings are served.
  - At a village innkeeper's the coin goes to that household less dues, at their own asking price or the market's, and three quarters of a mug comes out of their ale. They serve as long as they have ale and do not shun the guest.

## Numbers

Fixed by me: a heavy heart takes a tenth of the work at the most; a played person's nature is taken as middling (0.5).

From rules that were there: the rate (the villagers' 0.02 + 0.12 x sociable), the stop at three, the ale in an evening (0.75), 24 evenings a day, dues, the prices.

## Seen in the play-through (seed 3, year 7)

- After 14 days the newcomer's want stood at 1.12 and their work went 0.6% heavier.
- At somebody's bar at Penwood an evening cost 12 coins; the want fell to 0.12.
- Of 10 village innkeepers in the land 5 had ale to serve. At the Coldwell family's an evening cost 2 coins.

## For the other threads

- `Realm.CheerAt(guest, at)` gives `CheerToHave? { Bar, Hostel, Family, Price, Why, Free }`: `Bar` and `Hostel` for a player's bar, `Family` (>= 0) for a village innkeeper.
- `Realm.TakeCheer(guest, at, price)`.
- `Settler.CheerDue`, `Settler.CheeredOn`, `Realm.Heart(who)`, `Realm.CheerWantedADay`, `Realm.CheerDueAtMost`.
- On screen (page J, `MainHome.cs`): the offer where one stands, how much the want is felt, button `folk:cheer:{price}`; without an offer near, a grey line once the want is felt.

## Checked

- New test in `Cheer.cs`; with it the bar, inn, home, water, help, dealing and camp tests (all that place a played person): 28 pass.
- Lands with nobody playing are unchanged (seeds 1 and 4): villagers' rules are the same, only written through one shared measure.
- Play-through `--folk-shots <dir> --cheer-only --seed 3`, pictures in `53-shots/`.

## Not done

See BUGS.md, lines for 53.
