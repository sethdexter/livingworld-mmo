# 65: a villager's house that stands empty

A house whose household died out or left already went to whoever next looked for a home in that village. But an empty house never aged. In three lands over thirty years, 5 to 27 houses stood empty in living villages at any time, some for more than twenty years, and each was as sound as on the day it was left. Villages that had died stood whole for ever. Wear was kept with the household, not the house, so a family moving in brought its own old roof with it.

## What it does

- **The wear stays with the house.** A household that leaves, leaves the house in the state it kept it in.
- **An empty house weathers like any other, and nobody mends it.** The same twenty-fifth of its timber a year as a lived-in one.
- **Whoever moves in finds it as it is by then** and has the spoiled planks to make good: their roof leaks until they have, with what that costs in firewood and health. They pay the village for it by what is still sound.
- **A house that can be lived in is taken before a ruin or a half-built one.**
- **After about seven and a half years empty it falls into ruin:** the roof comes down, and what stood under it is spoiled. That is when as much timber is gone as already ruins a well or a wall nobody mends. Walls, floors and chimney stand. The village hears of it.
- **A ruin is no home, but a start.** A household looking for a home in that village can take it and build it up again; until then its walls stand.
- Dead villages turn to ruins the same way.

## Numbers

None new: a twenty-fifth a year (`RotsAYear`), three tenths (`FallsIn`).

## Six lands after thirty years (seeds 1 to 6)

| | before | with 65 |
|---|---|---|
| People | 7,584 | 8,515 |
| Houses fallen into ruin | 0 | 34 (3 to 10 a land) |
| Ruins built up again | 0 | 21 (0 to 6 a land) |
| Ruins standing at the end | 0 | 13 |

Single lands swing by hundreds either way from chance (seed 1: 1,356 to 1,001; seed 5: 1,242 to 1,920), as with every piece that touches the villagers. Coins add up in all six.

**Lands with nobody playing are no longer the same as before this piece.** New reference files for the identical check: `/tmp/w65.1.txt` and `/tmp/w65.4.txt`.

## For the other threads

- Nothing to wire: a ruin reaches the screen through the frame as a house that is not finished, with the pieces that still stand (`Home.Standing`), as a house being built does. On a plain land a fallen miller's house kept floor, posts, walls, beams, gables and chimney and lost its six roof pieces, the ridge and the furniture.
- **Prototype:** if a ruin should look different from a building site (no scaffold, moss, no builders' heap), `House.FellOn` is the day it fell, or -1. `House.Worn` over `House.Timber` says how far an empty house is gone, if you want sagging roofs or dark windows.
- New: `House.Worn`, `House.FellOn`, `Realm.HousesFallen`, `Realm.RuinsTaken`.
- Play-through: `--folk-shots <dir> --empty-only --seed 3`, script /home/user/emptyshots.sh (about 6 minutes; the camera is drawn back for the two pictures): runs the land on until a house has fallen and stands by it.

## Pictures

- `65-shots/02a-fallen-into-ruin.png`: at Garfell, fallen on day 2076 after standing empty; 38 pieces still stand, none of them roof. The thatch and ridge are gone; the brown boards on top are the loft floor, open to the sky, with the gables and the chimney standing. The play-through also checks that the screen is told exactly those 38 pieces.
- `65-shots/02b-standing-empty.png`: a house standing empty with 11% of its timber spoiled.

## Checked

- New test EmptyHouses.cs follows every empty house in a land for nine years and more: each weathers every day it stands empty; whoever moves in has the spoiled planks; none is moved into with three tenths gone; those nobody takes fall, lose pieces, stay as a start; a fall in a living village is told. 45 seconds.
- 32 land, needs, troll and played-person tests pass against the changed histories.
- Six lands compared as above.
- The play-through, seed 3.

## Not done

See BUGS.md, lines for 65.
