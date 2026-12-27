# 56: the wronged tell the village themselves

When one of the land's own people is robbed, they tell the guards for certain. Somebody played who was robbed, struck down or broken in on by another played person could not: the wrong was only known if a villager happened to see and chose to tell. With fighting between players always on, the law between them has to work.

## What it does

- **What the harmed saw is recorded with the wrong** (`Wrong.HarmedSaw`, `Wrong.HarmedSawFace`). Robbed or struck down, they were there. For a theft or a breaking in they saw it only if the land was told that day that they stood within 9 m of it (the short reach of a night, since the land does not know the hour). They saw a face unless the one who did it had a hood up.
- **Telling:** `Realm.TellOf(harmed, at)`, standing in a village. For each wrong done to them that is not settled or forgotten:
  - seen with the face: the village knows who did it (`Named`). Guards know them whatever they wear, households there shun them, the fine stands;
  - seen under a hood: the village is told what they had on (`Told`) and looks for the clothes for 12 days, as for any description;
  - not seen, only found done: they can say that it happened, and the village is given nobody to look for.
- A village does not hear somebody who is wanted there themselves.
- From there everything is the law as it was: the news travels with carts, guards stop the one they look for, and on arrest the harmed gets back what was taken or what the damage costs.
- A killed player comes round again, and can tell who struck them down.

## Numbers

None new. The 9 m is the law's own reach of sight by night (`Justice.SeesByNight`), used because the land keeps days and not hours.

## For the other threads

- `Realm.TellOf(Settler harmed, Point at)` returns `(int Named, int Described, int Unseen, string Say)`; `Say` is words for the player. Nothing happens away from a village (`PlaceAt(at)` within 60 m of its houses).
- `Realm.WrongsDoneTo(harmed)` lists them, for a page.
- `Wrong.HarmedSaw`, `Wrong.HarmedSawFace`, `Wrong.Complained` (places they have been to with it).
- For the server: `Wronged(kind, who, harmed, at, value, saw)` now looks at `harmed`'s last told whereabouts and at `who.Hooded` when it is called, so call it at the moment of the deed, as now.
- Nothing on screen changes for somebody playing alone, so there is no play-through and no picture.

## Checked

- New test `Complaint.cs`: a face, a hood, nothing seen, told twice, saved and read back, the fine and what was taken paid back on arrest, a wanted person not heard.
- With it the breaking-in test, the realm's crime test and the guise tests: 6 pass.
- Lands with nobody playing are unchanged (seeds 1 and 4).

## Not done

See BUGS.md, lines for 56.
