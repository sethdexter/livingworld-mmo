# 13: trolls and walls in the wider land

`git am 13-trolls-and-walls.patch` on top of 12. A given seed now gives a different history than with 12 alone. `new RealmOptions { Trolls = false }` leaves them out.

## What happens
- A clan of about 22 lives in the wildest land it can find and feeds itself. When food is short, or a place looks weak, it raids. It can also lie in wait on a road that traders use, by a bridge if there is one. It splits when it outgrows its valley, and new trolls come down from the hills now and then.
- People grow afraid (`Settlement.Dread`, 0 to 1). Fear pays for guards, a watchtower and a palisade, makes traders avoid a road, and in the end sends a party out to clear the road or burn the camp. Hamlets that are raided may be abandoned; people can settle them again later.
- A wall follows the houses that stood when it was begun. Its gates are where the ground was most worn. A town that outgrows its wall begins a wider one.

## New in `Frame`
- `Wall`: `WallRun(A, B, Raised)`, runs of about 4 m, Raised 0 staked out to 1 whole. `Gates`: `Gate(At, Facing)`, openings 5 m wide, facing out. Same arrays until something changes. Nothing is drawn across a gate by the sim.
- `Camps`: `Camp(Id, Name, Centre, Trolls, Huts)`, Huts as `Plot[]`.
- `Fights`: the fights in this hour, `Fight(Day, Hour, At, Facing, Clan, Place, Trolls, Defenders, Fallen, TrollsWon)`, people by `Walker.Id`. Facing points from the town toward the trolls. Fighters have `Walker.Fights`, the fallen `FallsAt` below 1, and then they are in `Bodies` for 14 hours.
- `Frame.Trolls` counts them. Trolls are walkers with `Look.Troll` or `Look.TrollWarrior`, and guards have `Look.Guard`. Some guards stand at the gates all night.
- `Battles`, `Bands`, `NorthHeld` and `EastHeld` stay empty: they belong to the old map.
- `News` now comes at the hour a thing happened. New kinds: trolls, raid, robbery, battle, guard, wall, leaving.

## Also changed
- Carts now go out and in by the lanes. In 12 they went straight across houses near the well.
- Clearings no longer grow as rings. Deserted inns and hamlets are lived in again instead of a new one being built beside them.

Tests: 4 new, all 15 of the wider land pass. Three worlds ran 20 years: 356 to 522 people, 20 to 63 raids each, 20 to 46 people killed, nobody wiped out, coins add up.
