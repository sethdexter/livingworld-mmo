# Every dealing with a villager in the solo game, and what it hands over

Written 26 Dec for the one trade window ("all interface with NPCs should be a trade box, same as all players"). Nothing here is reworked yet. Each line names the page it lives on now and the call in `Realm` it ends in, so the window can end in the same calls.

What can change hands: **goods**, **coin**, **work** (days), **use** of a thing for a time (a bed tonight, a bench today, oxen today, ground), a **promise** (to be there, to pay), a **debt**, and **standing** (a word kept or broken, being shunned).

## Goods for coin, settled at once

| dealing | now | you give | you get | notes |
|---|---|---|---|---|
| Buy from a household | trade page, `BuyFrom` | coin | goods | their price, only what they can spare today (`Dealing` lists it), lots of 1, 5 or all |
| Sell to a household | trade page, `SellTo` | goods | coin, less the market's dues | only what they want today; the village takes its cut |
| Buy or sell a horse | land page, `BuyHorse`, `SellHorse` | coin or the horse | the horse or coin | |
| Buy a craft's kit | shop page, `BuyGear` | coin | the kit, carried over | |
| Pass on your shop | shop page, `SellShop` | the shop | coin | goes to a household that needs it |
| A villager's stall, your own stall | stall page, `SetAsk`, `SetBid`, `Shelve`, `MoveCoins` | goods on the shelf, coin in the till | coin, goods | standing offers: "I sell at", "I buy N at"; villagers come by themselves |

## Made or done to order

| dealing | now | you give | you get |
|---|---|---|---|
| The smith makes you an arm | trade page, `Forge` | coin | the arm |
| A lock on your chest or door | chest and home pages, `FitLock`, `FitDoorLock` | coin | the lock, fitted |
| A builder patches your house, a mason dresses your stone | home and stone pages | coin, sometimes your own stuff | the work done |

## Use for a time

| dealing | now | you give | you get |
|---|---|---|---|
| A bed at an inn or with a household | beds page, `TakeBed` (every night until you give it up), `TakeLetBed` (tonight) | coin a night | the bed |
| An evening's cheer | home page, `TakeCheer` | coin | the evening |
| A bench for the day | shop page, `HireBench` | coin | their bench at their door, today |
| Oxen before your plough | land page, `Borrow` | nothing now | the team, today |
| You let beds or serve cheer | home page, `LetBed`, `SetBedPrice`, `ServeCheer`, `SetCheerPrice`, `MoveTakings` | the bed, ale | coin in the box; villagers come at your price |

## Work for pay

| dealing | now | you give | you get |
|---|---|---|---|
| Take a job from the board | jobs page, `TakeJob`, `GiveUp` | work | coin when it is done |
| Reward for trolls brought down | town page, `ClaimReward` | proof | coin from the village |
| Hands on your land | land page, `SeekHands`, `FillPurse` | coin put by beforehand | a day's work each |
| A hand at your bench, a clerk for your stall, a host for your house | `SeekHand`, `HireClerk`, `HireHost` | a wage | their work, day by day |

## Promises, debts and standing

| dealing | now | what is handed over |
|---|---|---|
| A purse for those who march on trolls | muster page, `CallOut`, `TakeBack` | coin laid down, paid out only if they go; can be taken back until they set out |
| "I will be there" | muster page (go along) | a promise the village counts on, and remembers as kept or broken (`WordKept`, `WordBroken`) |
| A guild | guild page (found, join, ask its help, leave) | a chest kept in common, dues, help when in need |
| A price on a head | wanted page, `BringIn` | a downed wrongdoer for the fines the village holds |
| Making good a wrong | wanted page | coin to the village, part of it on to those harmed |
| Corn on trust (villagers among themselves so far) | `RealmSeed.cs` | seed and meals now, the giver's part first at harvest: a debt that dies with either household |
| A child put out to a neighbour (villagers only) | `RealmService.cs` | keep for work, no coin |

## With the village itself

Taking up ground and letting it go (`TakeGround`, `LeaveGround`), turning beasts out on the common (`TurnOut`), room for a stall on the market (`OpenBooth`). No coin: a right of use the village gives or refuses.

## Not deals, but on the same pages

Demand their purse, take what they have, kill them (person page, `Rob`, `Steal`, `Kill`). Against the law if anybody sees and tells.

## What a villager's side needs that a box between two players may not have

1. **A fixed offer.** A villager names the price and how much, from what the household can spare or wants today. There is no haggling yet.
2. **A reason for no.** "They want nothing to do with you" (shunned), "They cannot spare them now", "Nobody here will do it".
3. **Time.** At once, tonight, for the day, every night until given up, at harvest.
4. **A third party.** The market's dues on a sale, the village's part of a fine, those harmed.
5. **Offers that stand** while you are away: a stall's asks and bids, a let bed, a purse for a march, work wanted.
6. **Things that are not goods or coin**: a day's work, a night's bed, a promise, a debt.
