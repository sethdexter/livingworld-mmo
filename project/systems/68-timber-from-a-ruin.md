# 68: a played person takes old timber from a ruin

Since 66 a household short of planks goes to a ruin of its village and takes old timber from it. Somebody playing could only look on. Now they can do the same thing, by the same rule and at the same price.

## What happens now

- **Stand at a ruin** (on its plot or within four steps, `Realm.RuinNear`) and the J page shows a row at its head: how many pieces still stand, what the village asks for a plank, and a button, "Take timber from it".
- **A spell of work** (a quarter of the day, as with setting planks in 58) brings pieces down from the top. Seven planks in ten are still sound and go into the pack. Stone on top (a chimney) comes down first and gives no timber.
- **The village is paid by the plank**, at the rate at which its own households take old timber (`Realm.OldTimberAsks`). The coins go to its treasury. A ruin of a village where nobody lives any more is free.
- **It is refused**, with the reason in words:
  - where there is no ruin;
  - while the village still leaves the ruin standing for somebody to make a home of (its first year, `Realm.DaysUntilTimber`);
  - without a tool;
  - when the pack holds no more planks;
  - when they cannot pay for one plank;
  - when the day is done;
  - in a village that wants nothing to do with them (a fine unpaid).
- **With the last piece down** the ruin is gone and the ground is anybody's, as when villagers carry it off.
- **The screen shows what came down at once.** Houses were only looked at again as the day turned, which is when villagers work on them. `RealmFrames.HomesNow(frame)` looks at once.

Unlike a household the played person is not held to "only if it is cheaper than the market": they see both prices and choose.

## Numbers (seed 3, the play-through)

At Wilcrag in year 15, a ruin fallen on day 1387 with 37 pieces standing: four spells (a whole day) brought 12 pieces down and gave 16 sound planks for 416 coins, 26 a plank. A new plank cost 33.6 at Wilcrag's market that day.

**Lands with nobody playing are unchanged** (seeds 1 and 4 identical to the files made from 66).

## For the online side

Every check is inside the Realm methods, which take the settler and a point:

- `House? Realm.RuinBy(Point at)`
- `string? Realm.WhyNotTakeTimber(Settler who, Point at)` (null if they can; an empty string for somebody the land does not know)
- `(int Planks, long Paid, int Down) Realm.TakeTimber(Settler who, Point at)`
- `int Realm.OldTimberAsks(House ruin)`, `int Realm.DaysUntilTimber(House ruin)`
- `bool RealmFrames.HomesNow(Frame f)`: after `TakeTimber` returns `Down > 0` the house's `Version` has changed; a server that sends houses with the day's frame should send that one at once.

## Checked

- `EmptyHouses.SomebodyPlayedTakesOldTimberFromARuinForWhatTheVillageAsks` (new, seed 4, no chance in what it does): refused in the ruin's first year, without a tool, without coin and away from the ruin; then planks in the pack, coins from purse to treasury by the plank, fewer pieces standing, the spell gone out of the day, coins in the land add up; day after day until nothing stands, the ruin gone and its plot free.
- Seeds 1 and 4 with nobody playing: identical to 66.
- Play-through `--empty-only` (seed 3): see the lines in the patch message and the pictures in `68-shots/`.
- The view and the server build with the patch.

Not run: the whole suite (nothing villagers do has changed).

## Left open

- Nobody else in the village is told or minds when a stranger takes the timber; the village is paid and that is all.
- A played person cannot buy a ruin whole to make a home of, as a household can.
