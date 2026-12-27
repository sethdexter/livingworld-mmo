# 30: kitchen gardens, and oxen that cannot be everywhere at once

On top of caf1750 (29 merged). `git am 30-gardens-and-teams.patch`.

## What changes
- **Kitchen gardens** (`RealmGardens.cs`). Greens used to come from a gardener's labour alone. Now a gardener needs diggable ground near home, digs it, sets greens from the family's own store (or bought), and carries dung to it if the family has beasts. Beds not dug and fed give less each year. Fields keep off gardens, and moving house leaves the garden behind.
- **Oxen shared over the day.** An ox that has drawn one plough or cart is not there for the next. Lending, hired ploughmen and the player's borrowed team all go by the same count.
- **Oxen seen at the plough.** They stand on the strip of whoever drove them last.
- **The player's heap** can be stolen from by neighbours who are hungry enough and have little.
- **Fixed: the straight-line walk check** (`Grid.Straight`) sampled points and could step over a corner, so people cut across the corner of a wall. It now follows every cell the line crosses. The older town uses the same check.

## What the screen can draw
- `Frame.Beds`: list of `Bed(At, Facing, Size, State, Family)`. State 0 bare, 1 young, 2 green, 3 winter. The same array until something changes. Size is square metres; the plot is longer than broad, along Facing.
- `Herd.Ploughs`: true for oxen at work. The art's "work" clip fits.
Nothing draws Beds yet.

## Checked
- The 98 land tests: 97 passed in the full run. The last one counted strips where the rule goes by days of ploughing; I corrected the test and it passes. Two other tests leaned on one seed's luck and now do not.
- Six lands, 30 years: 7,749 people with 27, 8,191 with 28, 8,021 with 30. So oxen did not slow growth; seed 1's drop was chance.
- Guards over eight lands and eight years: 369 days guarded, against 393 with 28.
- Saves from 27, 28 and 29 opened and ran 150 days. That was before the walk fix, which changes no saved field.
- The older town (it shares the walk check): 145 of 147 passed. The two others each leaned on one lucky morning or night. A clerk is away on 10 of 64 mornings, against 9 of 64 before. They now look at several days, and pass.
- Whole play-through (`--folk-shots`, seed 1): exit 0. No guard happened to come by, so the chase was not seen this time.

## Known
- Hired people do not weed. Ploughing shows on a strip the next morning.
- Next is 31, horses.
