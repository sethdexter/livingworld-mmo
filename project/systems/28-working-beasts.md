# Patch 28: working beasts and wool

On top of fcbec8f (`git am`).

**Oxen.** `Family.Oxen`, 0 to 4 (new file `RealmDraught.cs`). An ox is a beast somebody took out of their own herd, or bought, and broke in.
- Ploughing by spade alone goes at 0.6 of the old pace, and each ox adds 0.25, up to four. Those who share a field put theirs together.
- A cart needs one. Without it a trader goes with a pack.
- A family breaks one in when the days it saves are worth more to them than its milk and young. They turn it out again when it has no work.
- Oxen eat with the herd, work about eight years, can die of want, and end as meat and a hide. The first settlers bring one or two.

**Sheep or cows.** `Settlement.Sheep`, from 0 to 1. Only sheep give wool. Cows give more milk where the grass is good. A village breeds toward what pays, over years. The kinds in `Frame.Herds` now show this.

**Why wool sold for 1 coin.** Three causes, all changed:
1. Every beast gave wool, several times what people can wear.
2. Nobody took up weaving or tailoring, because in a small place such a trade is wanted one day in five. People now reckon what they earn beside it on the other days. This holds for every trade that needs coin to start.
3. When one day's work gives two things (wool and milk, meat and hides), each was priced by its own last price, so a price that had sunk stayed down. It now follows what somebody could give for it who makes something of it.

Wool now goes for roughly 20 to 400 once a land has a few hundred people. In the first years of a small land it is still cheap.

**Also changed:** moths spoil stored wool slowly; people sell their last beasts only when really short of coin; fewer beasts are kept at the house; a line that lets worry about food fade had been lost in a comment and works again.

**For the screen:** `Beast.Ox` is new, at the plough beside whoever drives it (`Herder` is set, `Family` too) or by the house. I added one line with an ox shape to the beasts in `RealmMain.cs`; change it as you like. `Walker` carts are only drawn for families with an ox. No horses yet.

**Numbers.** Six lands after 20 years: 5,328 people (4,904 with patch 25), hunger 0.004 to 0.007. The herds are smaller than before, near one beast a head, because butchers now buy more of them.

**Checked**
- New tests `WorkingBeasts.cs`. The land, house, fighting and saving tests: 84 of 85 passed in the last full run. The one that failed looked for herds at grass in midwinter; it now looks in summer, and passes in the rerun.
- `WhatStandsHasToBeKeptUp` was changed: a rotten building is now set to 0.9 rotten instead of 0.31, because the town mended the lighter case the same day.
- Saves from 26 and 27 open and go on; their families have no oxen at first and break some in within the year.
- Whole play-through: exit 0 on the second run. The first run failed in two places, both in the checks. It chose a wood by the water, where F fishes. And it compared a saved land that had the player standing in it with one that did not. Now a copy nobody has looked at is compared byte for byte after 30 hours, and it is the same.
- Saving: six lands of 5 to 9 years, 20 comparisons each over about 26 days, no difference.
- Not run: the older town's tests, and the ox shape was not looked at in a picture.
