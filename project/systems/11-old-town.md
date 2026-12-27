# 11: houses packed like an old town

On top of 09 and 10 (checked against base.bundle ff5a37f: applies cleanly, godot/ builds).

Needs in TownPlan (not in the patch): `WallRadius = 420`, and in the wall shape `(668 + 52.. + 34.. + 20..) * WallRadius / 780`.
Two checks in LandmarkTests about TownPlan's own streets and plots (3,600 plots; streets that bend) no longer hold at 420 m. Nothing in the rules uses those any more, so drop them with the streets.

What changed
- A house stands on a `Pitch(Place, Left, Wide, Deep)`: 2 to 4 cells wide, 2 to 4 deep, front wall 4 m before `Place.At`. `House.Pitch` replaces `House.Place`; `Frame.Homes` is unchanged.
- Families build against a neighbour's side wall, back to back, round the corner of a row or across a lane, weighed by their own nature against the walk to market and work. Nobody may block a doorstep, build on a well-trodden way, or send people more than 70 m round. The lanes (3 to 5 m) are what that leaves.
- `Frame.TownGround`: wear in 2 m cells, `Ground.TownSide` each way from (`Ground.TownAt`, `Ground.TownAt`), row by row like `Frame.Ground`, changes with `GroundVersion`. `Frame.Ground` still covers the town at 4 m.
- Paths turn sixteen ways instead of eight, so they no longer follow compass lines.
- The cell inside a front door is always clear of furniture.

Measured: 3,320 homes, half within 208 m of the market, furthest 368 m, furthest inn 88 m. A day takes about twice as long as with 09 (120 to 160 ms); the first town takes about 11 s to grow at start.
