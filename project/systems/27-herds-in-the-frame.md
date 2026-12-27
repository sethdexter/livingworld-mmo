# Patch 27: herds in the frame

On top of 26 (`git am`). Nothing in the simulation behaves differently: three lands came out with the same people, coins, events and beasts as with 26.

**For the screen:** `Frame.Herds`, an array of `Herd(Point At, int Beasts, Beast Kind, int Family, int Herder, float Reach)`. `Beast` is Sheep, Cow, Goat or Pig.
- At grass: `Family` is -1 and `Herder` is the soul minding them, who is in `Walkers` with `Job.Herder`. `At` is where that herder spends the day. The herd stays there day and night; the herder walks out and home. `Herder` -1 as well means strays.
- By a house: `Family` is whose they are, `Herder` is -1. `At` is open ground 7 to 22 m from the door, off plots, fields, the square and water. `Reach` can still lap over a wall there, so keep each beast off what is solid.
- `Reach` is how far from `At` they spread. 90 head spread over about 24 m.
- The array is the same object within a day. It is a new one nearly every day, because herds move and grow, so compare the herds themselves if drawing them is costly.
- A family whose yard has no open ground is left out: its beasts are in the byre. That was 1 family of 184 in the largest land.

**Kinds are for looks.** The simulation counts beasts without sorts. At grass: sheep where a village's grazing is thin or where wool has lately paid, otherwise cows. By a house: goats on rock, pigs by a wood, otherwise cows. A herder's herd keeps its sort (0 changes in 673 herd days). Oxen and horses are not in it: carts and ploughs do not have beasts of their own yet.

**Cost.** About 2 ms a day in a land of 300 people. An earlier version took about 20 ms a day at 1,500 people; the last one was not timed at that size.

**Checked.** New test (three lands, 8 years): the count is near the simulation's own, herds are beside their herder, off water, and those by a house are off every house plot. The land, house and fighting tests passed (80) before the last change, which only touched the choice of sort; after it the herd and saving tests were rerun and pass. A save made with patch 26 opens and shows herds from the next day. The screen side builds; the play-through was not rerun, since nothing draws the herds yet.

**Found on the way, not fixed here:** raw wool sells for 1 coin everywhere, so far more is shorn than woven.
