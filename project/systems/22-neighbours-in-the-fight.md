# 22: neighbours in the fight, raids that end when they end, trades changed one by one

Apply on 82f991c (`git am`). Changes in `Fray.cs`, `Realm/` (RealmTrolls, RealmFray, RealmFrames, RealmLives, RealmMarket, Settlers, Realm) and `godot/RealmFray.cs`, `godot/MainFolk.cs`. Nothing in `RealmMain.cs`.

## People beside the player
- Everybody who can see a fight makes up their own mind (`Realm.Heart`): the odds, their wounds, how near their own door and children are, kin already in it, how often they have dealt with the player, neighbours in sight, and their nature. Guards stand where the place pays them. A lone parent holds back.
- They come and strike blow by blow, keep away, or run. They think again as they are hurt. Trolls go for whoever is nearest.
- A villager who brings a troll down has its coins. One struck down is carried home hurt, or dies about one time in three, as in the raids.
- `Fray` has `Allies`. With none, the first town's fights go as before.

## Raids
- The sides are chosen in the morning, meet at their hour, and what is carried off is settled when that hour is over (`Realm.StrikesBy(hour)`, called by the frames; `StepDay` settles the rest).
- Trolls the player kills on the way or in the fight count: enough of them and the raid fails. One killed on its way home the same day gives up its share to those it was taken from.
- `Fight.TrollsWon` is only true after the hour. `Fight.Fallen` fills when the sides meet.

## Trades
- Nobody saw that others had just answered the same shortage, because the market's memory of what is made lags by weeks. Now word goes round when somebody takes up or leaves a trade.
- One bad week is no longer enough to leave a trade. Steady people with savings bear more, and a hungry house bears nothing.
- Measured over ten years in three lands: changes from one trade to another fell from 15,940 to 6,348, and days with ten or more from 223 to 1.
- **Cost:** the lands grow more slowly. Six other lands had 3,300 people after 20 years against 4,115 before. Hunger stayed about the same.

## Limits
- Marches on a camp and the clearing of a road are still settled in the morning.
- People already standing in a raid's line fight there and are not called to the player's side if they are to fall.

## Guards
A guard in a chase could still cut through a corner: between two looks at the way they ran straight on, and the way itself could lead through a house to its door. Every step is now checked, and a blocked one goes along the wall.

## Checked
All tests of the grown land and of the fighting rules pass (52, three of them new); the older town's other tests were not rerun. The whole folk play-through passed except the guard step, which is mended: the fight-and-chase part was played again, with five houses, and no step went through a wall. At a well, three came to help, three ran, one was struck down and both trolls were brought down. Not seen on screen: a whole raid with the player in it (tested in the rules only).
Trolls in water: over six days in four lands, none stood in a river or the sea. They and the player do wade brooks, which are drawn blue too.
