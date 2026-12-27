# 20: closer together

Apply on 392ecd5 (`git am`). Only `Realm/` and one test change; nothing to change in `godot/`.

## What it does
- **Villages fill in.** `Streets.SquareAt` was a fixed 13 to 24 m of open ground round every well. It now follows the most stalls that have lately stood there at once (`Streets.Stalls`): a hamlet leaves only room to draw water. Where houses already stand the square cannot grow, and later stalls stand along the lanes. People look at twice as many plots before they choose, start nearer the well, and build across lightly worn grass; real ways stay open as before.
- **Fields keep 6 m off water**, so the drawn band of a brook should no longer run under a field.
- **Woods are thicker** (`Land`: a stand is now mostly full or bare, with a narrow edge) and **clearing is work**: `Croft.Rough` is the days left of felling and grubbing before a strip can be sown, by how much stood there. Families do it in slack days and in winter, hired hands help, half the wood comes home. New land is chosen with that work in mind.

## Measured, 12 years on 3 seeds, before and after
| | before | after |
|---|---|---|
| ground covered by houses within a village | 20 to 30% | 25 to 40% |
| houses standing against another | 96 to 99% | 96 to 98% |
| waste between neighbouring fields | 0.7 to 1.1% | 1.0 to 1.8% |
| land with trees | 53 to 56% | 60 to 63% |
| land under thick wood (over 200 of 255) | 26 to 33% | 38 to 46% |

Hunger 0.01 to 0.02, no coin made or lost. After 12 years 265, 266 and 454 people. That is fewer than before on two of the seeds; clearing takes time, but histories differ from run to run, so three seeds do not prove the cause.

## Known
- Slivers between fields at odd angles remain, a little more than before because of the banks.
- Some rows still grow outside a wall once it is up.

## Checked
The 25 tests of the grown land pass, one of them new. The older town's tests were not rerun, because no file they use changed. Godot builds with 0 errors. 0 of 63,728 walks end in the wrong place. The folk play-through passes; again no guard met the player, so the chase check did not run. In software drawing the thick wood runs at about a frame a second on foot, so please look at the frame rate in a wood on the PC.
