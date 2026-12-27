# 98: what an evening goes for is what the inns ask

From the bug list (85 and 93: a player's bar a coin over the going price gets nobody; a bar at its first price can stand empty for two months). My own pick; not asked for by odyssues in these words. It also puts right the word of my own 94. Made on 2d8370f.

## What was wrong

People who want an evening look in at up to three houses and sit down in the cheapest (the market's rule for every ware). A player's bar opened at what an evening costs to give (the market's "worth"), and its keeper was told that as what an evening "goes for". But village innkeepers who need the coin take less. Four lands, midwinter of years 8 and 12:

| market | told "goes for" | the inns ask |
|---|---|---|
| Oldton | 26 | 13 14 14 15 16 |
| Marley | 20 | 4 4 4 5 11 14 |
| Ravenbrook | 17 | 4 6 7 8 8 12 12 13 15 |
| Penbeck | 16 | 4 5 6 10 11 11 |
| Whitmoor | 13 | 6 9 10 |

In all 26 markets looked at the cheapest inn asked under what the keeper was told, and in 24 the middle one did. So a new bar stood empty, and the word of 94 ("An evening goes for about 26; you ask 28") sent its keeper to a price that still got nobody.

## What changed

- `Realm.CheerAsked(place)`: what the inns that share the place's market ask today, cheapest first.
- `Realm.CheerGoesFor(place)` is now the middle one of those. With no inn there it is what was last paid, and with nothing sold what an evening costs to give, as before.
- A bar's first price is that, as before, so it now opens among the inns.
- A keeper nobody came to is told: "Nobody came to your bar. The inns round Ravenbrook ask 8 to 27 for an evening; you ask 210."
- The bar's line in the game played alone: "Cheer is served over your bar at 21 an evening; the 7 inns round here ask 8 to 27, and people sit down in the cheapest house they look in at."

Only what a player is told and a player's bar's first price change. `CheerGoesFor` is read nowhere else, so lands with nobody playing are untouched. The online bar page reads `CheerGoesFor` and so shows the new number; its words are the online thread's.

Also: two declarations of mine left unused in `godot/HudFolk.cs` when 97 was merged (`FlashWide`, `_leftSide`) are dropped, as the thread that merges asked.

## Played and tested

- `--bar-only` on lands 1, 2 and 3: exit 0, no step failing. Land 3, Ravenbrook: a bar opens at 21, and at 210 "Nobody came to your bar. The inns round Ravenbrook ask 8 to 27 for an evening; you ask 210." Lands 1 and 2 have no village inn at the bar's market and say "An evening goes for about 48 round Salbeck; you ask 430."
- Tests `Cheer` (3 of 3), with new checks: a bar's first price lies among what the inns ask, and the word names them.
- `git am` clean on 2d8370f; the game (9 warnings, none in these files), the server (0), the tests (12) and the online tests (2) build. No whole suite: no rule changed.

Picture `98-shots/01-nobody-came-and-why.png`.

## Files

- `src/LivingWorld.Sim/Realm/RealmCheer.cs`
- `godot/MainHome.cs`, `godot/HudFolk.cs`
- `tests/LivingWorld.Tests/Cheer.cs`

## Left open (in BUGS.md)

- People choose a house for an evening by price alone: not by how near it is, whom they know there, or whether it is in their own village.
- Too many innkeepers for the custom, who then sell under what an evening costs them (found with 93, not mended).
- With three houses or fewer the cheapest takes every guest until it is full; a bar that asks the same as the one inn gets whoever is left.
- Beds: what a bed "goes for" is already the lower of what was paid and what it costs, and lies near what the inns ask; left as it is.
