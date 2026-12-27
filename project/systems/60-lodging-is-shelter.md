# 60: a let bed is as much lodging as its room shelters

A played person's let bed stood on the market as one night's lodging whatever was round it: a bed on a bare floor under the sky sold like one in a warm room. Only winter told, through the logs a guest's fire takes. Now travellers weigh what they are offered.

## What it does

- **A let bed is as much of a night's lodging as its room is shut** by walls and roof: `Realm.Shelters(bed)`, the same measure that settles winter logs and a chest's safety (`Realm.Walled`, with the roof of 57 and the leaks of 58).
- **That is what goes on the market each morning** (`Hostel.Lodging`): two beds in a roofless room come to about one and a third nights, and the box takes no more than that in a day at the price asked.
- **A bed with nothing round or over it is no lodging.** Nobody pays for what the sky gives for nothing.
- Leaving a roof to rot (58) now costs an innkeeper takings as well as firewood.
- Where the builder has not told the land what is roofed, a bed counts whole, as before.
- The page by a let bed says how much of a night it is to a traveller, and why.

## Numbers

None new.

Measured in the play-through (seed 3, Penwood, the prototype's hut): two let beds under its roof with the door shut are 2.00 nights' lodging; with the roof gone the same beds are 1.33.

## For the other threads

- **Prototype thread:** nothing to wire; the words are in MainHome.cs (mine).
- **Online thread:** nothing to call. `Realm.Shelters(Berth)` and `Hostel.Lodging` are there for a page. Because the server tells roofs since online 30, let beds online are weighed from this patch on.
- Play-through: `--folk-shots <dir> --inn-only --seed 3` (script /home/user/innshots.sh, about 6 minutes) now also takes the roof away and looks at the offer.

## Picture

- `60-shots/01t-a-bed-under-open-sky.png`

## Checked

- New test in Guests.cs: whole while roofs are not told, nothing on bare floors, twelve sevenths of a night for three beds in a walled roofless room with the box never taking more, whole again under a roof. With the other guest and cheer tests: 6 pass.
- Lands with nobody playing are unchanged (seeds 1 and 4).
- The let-bed play-through, seed 3, all checks ok.

## Not done

See BUGS.md, lines for 60.
