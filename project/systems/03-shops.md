# System 3: a settler's own shop

Patch `03-shops.patch`, on top of 02. New: `Shops.cs`, `ShopsTests.cs`. Hooks in `Economy.cs` (`Buy`), `World.cs`, `Model.cs`, `Map.cs`, `HireBoard.cs`.

## What happens by itself

- Townsfolk buy from a shop when it is cheaper than the stalls they passed, and if it is near their way to the market or they know it already. Regulars pay up to 5% more before going elsewhere. Pleased customers tell a friend.
- Stallholders who lose custom to it lower their prices.
- The till pays ground rent, dear on the square and cheap by the wall, and a clerk's wage. The clerk is a real person who earns little, and they stand in the shop all day. If the till cannot pay, the shop does not open that day.
- A shop can also buy: makers with too much left at the end of the day sell it on if the price is good enough.
- Each customer served is experience in Commerce and law, which allows more shops.

## What the screen calls

`OpenShop(settler, point)` where the player puts up a stall; `Shelve` and `Unshelve` move goods between pack and shelf; `SetAsk(what, price)`, `SetBid(what, price, upTo)`; `MoveCoins` puts coins in the till or, below nought, takes them out; `CloseShop` once the shelves are bare. The panel can show `Open`, `Till`, `Customers`, `SoldFor`, `Regulars`, `Stock` and `Clerk`. Only logs, ore, grain, bread and tools can be sold to townsfolk. Shops are not saved yet.
