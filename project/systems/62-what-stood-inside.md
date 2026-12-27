# 62: what stood in a house that comes down

Until now a bed, a hearth, a bar and a chest stayed exactly as they were when the squares under them were pulled down by people or fell in (61): standing in mid-air as far as the land knew, the bed still slept in and let, the bar still serving. Once the land had forgotten the building, a let bed in an empty field even counted as a whole night's lodging.

## What it does

- **A bed, a hearth and a bar come down with the squares they stand on.** Each comes apart, and what breaking it up by hand would give lies where it stood, still the keeper's: 3 planks and the cloth of a bed, the 8 blocks of a hearth, 12 planks and the 8 pots of a bar.
- **Somebody who had paid for the bed that night has the coins back.**
- **A chest is a box.** It stays where it stood with all that is in it, but in the open: no wall and no door keeps anybody from it any more, only a lock if it has one.
- **What lies on the ground can be taken up from the page** (J): a row names what lies where you stand, with a button. Before this the PC game without a server had no way to pick up anything lying.
- The page says for thirty days how many things came down.
- A bed whose keeper has no building left at all is no lodging.

This happens when the building is cleared off the squares (`Realm.ClearedAway`), which the screen and the server both already call.

## Numbers

None new. What lies is what `BreakUpBed`, `BreakUpHearth` and `BreakUpBar` give.

## Measured in the play-through (seed 3, Penwood)

A hut with a chest holding 200 coins, a bed, a hearth and a bar, left for seven years and seventy days. It fell on day 1621. All three built-in things came down and three heaps lay there; the player took up 3 planks and 1 cloth where the bed had stood. The chest still stood, in what a household had by then made into a field, with none of the 200 coins in it: the player had run out of coins for the ground rent while away, and a village that is owed rent for more than forty days opens the chest (46).

## Choices Claude made

- A chest is not emptied onto the ground. It seemed closest to odyssues' decision that what is at home stays safe: it is no longer safe behind walls, but nothing is thrown away.
- Furniture is not rotten after a fall: only the house's own timber rots.

## For the other threads

- Nothing to wire.
- **Online:** after `Realm.ClearedAway(keeper)` beds, hearths and bars on those squares are gone from `Realm` and lie as a `Spill` of the keeper on the same square as the planks you left lying there that day (one heap a square). `Settler.BrokeWithHome` and `Settler.BrokeOn` (count and day) are there for your Say. `Realm.WhatLies(spill)` gives the words.
- **Prototype:** the page row and button `folk:takeup` are in MainStone.cs. Heaps (`Realm.Spills`) are still not drawn on the PC without a server; the server draws them.
- Play-through: `--folk-shots <dir> --ruin-only --seed 3` (ruinshots.sh, about 8 minutes) now furnishes the hut.

## Pictures

- `62-shots/01w-what-stands-inside.png`: the hut with chest, bed, hearth and bar.
- `62-shots/01x-what-is-left.png`: after the fall; the chest in the open and the rows on the page.
- `62-shots/01v-fallen-in.png`

## Checked

- The falling-in test (Ruin.cs) now has a bed, a hearth and a chest with coins in the house that falls. With the let-bed and chest tests: 10 pass.
- Lands with nobody playing are unchanged (seeds 1 and 4).
- The play-through, seed 3, all checks ok.
- The patch applies on 4145b9a and the view and the server build.

## Not done

See BUGS.md, lines for 62.
