# 33: workshops need real gear

On top of 32. Follows "things take resources": until now a trade only needed a full purse, and the coin was not spent.

## What changed (Realm/RealmGear.cs)
- Fifteen crafts name a set of gear in Callings.cs (`Kit`, `KitDays`, `KitName`): a hearth and anvil from ore, charcoal and stone, a loom from planks, an oven from stone.
- Whoever takes up a craft buys a set that stands idle in the market's villages, or gets the materials together and builds one. Until then they work at about a third of the pace.
- It lasts about 500 days of work, then does 60% until replaced. The cost counts when somebody weighs up a trade.
- Families who give a craft up sell the set. If they die out or leave, it stays with a neighbour.
- `Family.Gear`, `Family.GearFor(job)`, `Market.GearForSale`, `Realm.GearMade`, `Realm.GearSold`.
- `Livelihood.Capital` is left only for grocers and merchants, as the purse for their first goods. Use `Livelihood.Craft` where Capital > 0 was asked.
- A family's trading page says what gear they have (MainFolk.cs, mine). None of your files are touched.

## Tested
- 3 new tests and 27 on hiring, saving and grown lands pass. The view builds. Not run on screen.
- Six lands after 30 years: 7,866 people (9,169 with 32, 7,996 with 31), hunger unchanged. On each, 94% or more of craftspeople had their gear.

## Not in yet
- The player cannot buy or build gear. The bench in a house's plan is still drawn when the house is first built, whether or not they have the gear.
- In saves made before 33, craftspeople start without gear and have to get it.
