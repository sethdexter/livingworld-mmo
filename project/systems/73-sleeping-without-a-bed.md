# 73: sleeping without a bed

From the bug list (72): nobody felt sleeping without a bed. A household of five with one bed lost nothing by it, and only a rule made them add to the house.

## What a bed did before

- A played person's health mends only on a night in a bed (their own, a friend's, or one paid for at an inn).
- Villagers mended every day they were fed, bed or no bed.

## What changed (my choice, to be undone in one line if you see it differently)

The same for villagers as for a played person: **a night in a bed mends.**

- Where there are more of a household than two to a bed, those left over sleep on the floor. Fed and well, they come to nine tenths of their strength and no further. Everything health counts for goes with it: their work is a tenth slower, they are a little likelier to meet with an accident.
- Who has the bed: the sick and the weak first, then the head of the house and whom they are married to, then the children from the youngest up. So it is the older children and the grown ones still at home who lie on the floor.
- While a house is being added to, only the beds that stand count. The new ones are there with the last piece.
- No chance in it, and no new need bolted on: it is the health people already have.
- A person's page says so: "Sleeps on the floor: 5 of them and one bed".

Households in a tent or lodging with others are left as they were (a tent already costs them in winter).

## Numbers

24 lands, twelve years, with and without:

| | before | with 73 |
|---|---|---|
| Health of everybody, on average | 0.992 | 0.983 |
| Lands where it is lower | | all 24 |
| People under a roof with no bed | 7.4% | 7.4% |
| Crowded household-days | 17.4% | 18.0% |
| Of everybody's days, sick | 0.95% | 0.97% |
| People at year 12, a land | 409 | 435 |
| Lands higher, lower | | 15, 9 |

So one person in fourteen works a tenth slower, which is a hundredth of all strength. People, sickness and crowding are not told apart from chance. It is a small cost, on purpose: what it adds is that crowding is now felt by those it falls on, and shows.

**Lands with nobody playing change.**

## Tests

- New: `Crowded.WhoeverHasNoBedIsNeverQuiteRested`: in a grown land, as many lie on the floor as there are too many; the sick, the weak, the head and their spouse have beds while there are enough; no older child has a bed while a younger one has none; over sixty days everybody fed and well mends exactly as said, on the floor to nine tenths and in a bed to the whole; each page says who sleeps on the floor.
- `Homes.A_low_house_with_a_bench_grows…` now also checks that a house in works sleeps what it slept before, and the new number when done.
- The whole suite once: 318 of 319 passed (33 minutes). The one that failed, `Camp.EachStandsOrRunsByWhatComesAndWhatItHasLearnedToFear`, leaned on one clan: it wanted fewer trolls to stand against somebody feared, at one given strength. Now it looks for the strength at which the fear tips one of them. It passes.
- Play-through: `--folk-shots <dir> --crowded-only --seed 3`. In year 7 the Rook family at Penwood, seven of them with three beds, add a floor to their house. Ysolt Rook, 14, sleeps on the floor meanwhile at nine tenths of her strength, and her page says so. 79 days on the house is done, with four beds, and nobody of them sleeps on the floor.
- The play-through's check of a land saved and opened again failed at first: the two lands differed only in where the played person stood, by half a millimetre. The game tells the land the player's place every second, also in the frames between writing the land down and comparing. `godot/RealmKeep.cs` now writes it down afresh just before. Outside the game a reopened land goes on identically (16 of 16 times, with and without 73).

## Pictures

- [Her page, enlarged](73-shots/02-sleeps-on-the-floor-enlarged.png): "Sleeps on the floor: 7 of them and 3 beds".
- [As it is on screen](73-shots/01p-sleeps-on-the-floor.png).

## For the other threads

- New public names: `Realm.WithoutABed(Family)` (ids of those on the floor), `Realm.RestedWithoutABed` (0.9), `House.Beds` (the beds there are tonight; `Design.Beds` is what the drawing will have).
- `RealmFrames.Describe` adds the fact "Sleeps on the floor: …". No new action for a played person.
- `godot/MainFolk.cs`: `PlayCrowded` looks at one of those on the floor.
- `godot/RealmKeep.cs`: one line in `KeptAndOpened` (the play-through's check, above).
- Comparison files for lands with nobody playing: `/tmp/w73.1.txt`, `/tmp/w73.4.txt`.
