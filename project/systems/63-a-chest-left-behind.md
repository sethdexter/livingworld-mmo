# 63: a chest left on ground that is nobody's any more

After 62 a chest outlives its house: it stands in the open where the house was. Once the land has forgotten the building the ground is free again, and in the play-through a household had it under the plough within days, with the box standing in the corn for ever. Departed players would leave such boxes all over a town's fields.

## What it does

- **While nobody uses the ground, the chest stands.** Nothing changes for a chest on a floor of its keeper's.
- **A household that takes the ground into use finds it in their way:** one that ploughs the strip it stands on, has their garden there, or builds their house over it.
- **They leave it be for forty days,** as long as a village waits for ground rent before it holds what was built. The keeper's page names the family and counts the days, also from far away.
- **Then they break it up, and what is in it is theirs:** coins, wares, weapons and the planks of the box, as what lies about is the finder's. The keeper's page says who has it.
- The keeper can empty it and take it apart before then, or it is spared if the household gives the ground up.

## Numbers

None new: the forty days are `Realm.RentHolds`.

At the server's default pace forty game days are about a week of real time.

## Measured in the play-through (seed 3, Penwood)

The hut fell on day 1621. By day 1634 the Rook family ploughed the ground, and the chest with 6 planks in it was in their way. On day 1674 they broke it up and kept the planks.

## For the other threads

- Nothing to wire: it runs with the land's day, and only where a chest exists.
- **Online:** `Chest.InWayOf` (family id or -1), `Chest.InWaySince`, `Realm.DaysToClear(chest)` for your page; `Settler.ChestLost` and `ChestLostOn` once it is gone; `Realm.UsesGround(point)` gives the household that ploughs, gardens or lives on a spot.
- **Prototype:** the rows are in MainChest.cs. One thing seen on the way: `Realm.FindSpills()` is only called by the server, so on the PC without one a heap lies for ever (8 blocks still lay there after forty days). Calling it when the day turns would make both the same.
- Play-through: `--folk-shots <dir> --ruin-only --seed 3` (ruinshots.sh, about 5 minutes) now goes on until the chest is broken up.

## Pictures

- `63-shots/01y-chest-in-their-way.png`
- `63-shots/01z-chest-broken-up.png`

## Checked

- New test LeftChest.cs: the land is run a year ahead on a copy to see where households will plough; chests are left on six such spots with the floor taken away; the first one found is left forty days, saved and read back, then broken up and its planks are the household's; no coin made or lost. 10 seconds.
- Lands with nobody playing are unchanged (seeds 1 and 4).
- The play-through, seed 3, all checks ok.

## Not done

See BUGS.md, lines for 63.
