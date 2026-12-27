# 32: water for horses, weeding for hire, a horse before the cart

On top of 8ff96bb. odyssues, 24 Dec 19:33: "grain and water".

## What changed
- **Water.** A horse drinks at any brook, river or finished well (not the sea). The player's drinks when it comes within 14 m, and at night by itself if there is water within 200 m. One day dry: 35% slower. Two: slower still. From three: no saddle or cart, and an even chance each day of dying. `Realm.Water(who, at)` is called once a second from MainLand.cs; `Settler.HorseDry`, `HorseWord` say how it is.
- Families' horses thrive less where there is no well and no brook within 900 m.
- **Weeding.** `Chore.Weed`: families and the player pay for it in summer when it saves more corn than it costs.
- **Ploughing** shows on the strip the same day.
- **A horse before the player's cart**: `HitchHorse`, `Settler.ByHorse`, a row on the L page.
- `Walker.ByHorse` for carters, `Herd.Young` for foals.

## Your files I touched
- `Crowd.cs`: a second cart mesh with a horse (`Cart(bool horse)`, `_horseCarts`).
- `RealmMain.cs`: young beasts drawn at 0.6 of full size.

## Tested
- 19 tests on horses, carts, fields and saving pass. A save made with 30 opens and runs 60 days.
- Before water was added: 104 of 107 land tests passed (the other three are in BUGS.md), and six lands reached 9,169 people in 30 years.
- Not tested: water on screen, the older town's suite.

## Not in yet
- Oxen and people do not need water. A trader's horse is not checked for water on the road.
