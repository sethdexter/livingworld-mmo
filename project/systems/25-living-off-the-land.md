# 25, living off the land

Goes on top of 24 (apply 24 first; both were made from ae09ae9). Rules in `Realm/RealmKeep.cs`, screen in godot/MainFolk.cs.

- **Fish, hunt, gather**: F by water, H in a wood, C anywhere outdoors. Seven seconds each; walking off gives it up. `Realm.Seek` takes from the same `WildStock` the townspeople live by, so a fished-out river is fished out for the player too. Hunting takes a weapon; a spear helps.
- **Food goes bad** in the pack and on the player's stall at the rate it does for everybody. Bread lasts days, grain a year.
- **Sleep**: `Realm.Beds` lists who has a bed. Inns ask their price; families with room ask less the more they need the coin, and well-off families do not take in strangers. Paid nightly. Wounds mend faster in a bed. Sleeping out is free, but in winter it takes 3 logs for a fire or costs health.
- **A stall that buys**: `SetBid` says how many of a thing and the most to give. Whoever minds the stall buys from families at the market out of the till, after the day's wages are kept back.
- **Wool at 1 coin**: a real glut, since beasts kept for milk and meat give wool anyway. Families now spin spare wool into winter clothes when a coat costs more than twice the wool.
- Neighbours mend their well with a log of their own when the chest cannot pay.

## Checks

- 74 land, house and fighting tests pass (5 new in `LivingOffTheLand.cs`), and the whole play-through exits 0, with gathering, fishing, a bed and buying in it. After that run I raised the least a bed costs (it had been 1 coin), and reran only the 5 new tests and a growth run.
- Six lands after 20 years: 4,904 people, hunger under 0.01.
- Tests changed because of the new rules or because they measured the wrong thing: two used bread as if it kept for ever; "houses not on fields" measured to the middle of a strip, and a thin strip 11.9 m from a house tripped it, so it now asks whether the house stands inside the strip (in four lands over 6 to 8 years none did); the hardest strip to clear is now over 1 day instead of 3, because it depended on one seed.
- Not run: the older town's own tests. Not seen: a successful hunt on screen (it is in the tests), and a night in the frost.

## For you to look at

At the edge of a village tall conifers stand between the camera and the player and hide them. In my pictures of Salbeck and the wood they cover most of the screen.
