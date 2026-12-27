# 34: a workshop of the player's own

On top of d257c06. The same crafts, gear and days as the people who live there.

## In play
- Stand on a free spot in a village and press K. Take over a set somebody has done with, or begin one of your own. Each row says what the gear takes and how long.
- F at the bench works a quarter of a day: first building the gear out of what is in the pack, then making the craft's goods from materials in the pack.
- Goods go into the pack, or lie by the bench when it is full. Sell them to families or from a stall as before.
- Skill starts as a beginner's and grows with work, and the gear wears. It can be sold to a family that needs it, or left.

## Code
- `Realm/RealmBench.cs`: `Bench`, `Realm.Benches`, `NoShop`, `BeginShop`, `GearHere`, `BuyGear`, `WorkShop`, `ClearBench`, `GearFetches`, `SellShop`, `LeaveShop`.
- `godot/MainShop.cs` (new, mine): page, F, and the gear drawn from the house kit. Hooks in MainFolk.cs and MainLand.cs, also mine. None of your files are touched.
- `--folk-shots <dir> --shop-only` plays this part and the trolls.

## Tested
- 3 new tests (loom to cloth, gear changing hands both ways, saving), and 10 on workshops and the player's land pass.
- Played on screen in the cloud, from bare ground to cloth.

## Not in yet
- The gear stands in the open, with no roof or walls, and nobody bumps into it.
- Services (inn, scribe) cannot be followed. The player cannot hire help for the bench, and nobody steals from it.
