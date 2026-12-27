# 58: what is built by hand weathers

Villagers' houses lose a twenty-fifth of their timber a year to weather; they patch with planks, and a household that lets it go burns more wood and falls ill in winter. A house a played person built stood for ever for nothing. Now it weathers by the same measure and wants planks now and then.

## What it does

- **The timber in a house is read off its pieces:** `Realm.TimberIn(lots)`, the planks every standing piece took.
- **It is told to the land with the rest:** `Realm.SetBuilt(who, cells, shut, doors, roofed, timber)`. Never told, nothing weathers. Left out later, it stays as last told.
- **Each day a share of it spoils,** a twenty-fifth a year (`Stead.Timber`, `Stead.Worn`), the villagers' figure.
- **Left alone, the roof comes to let the weather in** (`Realm.Leaks(keeper)`, the villagers' measure): nothing in the first year, all of it after eight or nine. A leaking roof shuts the room that much less (piece 57), so a winter night takes more logs, the cold bites deeper and a chest is easier come at.
- **Seeing to it:** `Realm.PatchUp(who, at)`, standing on one's own building with planks and a tool. A spell of a quarter day sets two or three planks, a builder's pace; one plank makes good one plank's worth. `Realm.WhyNotPatch(who, at)` says what is missing.
- Pieces taken down take their share of the rot with them; pieces put up are sound.
- The page (J) shows the timber, what wants making good and how the roof is, at the head of the page once something wants doing.

## Numbers

None new: a twenty-fifth a year, the leaking measure, the most that spoils (0.6) and a builder's ten planks a day are the villagers'.

Measured in the play-through (seed 3, the prototype's hut, 145 planks): about 6 planks a year. Four years unseen to: 23 planks spoiled, the roof lets in 40% of the weather, the room is 78% shut instead of 92%. Three days and 23 planks make it good.

## For the other threads

- **Prototype thread:** `TellBuilt` passes `Realm.TimberIn(_built.Lots.All)` as the sixth argument of `SetBuilt`. Until then nothing of a player's weathers. The button is `folk:patch` (in MainStone.cs, mine).
- **Online thread:** the same in `HostYards.TellLand`; the action is `Realm.PatchUp(who, at)`, which checks itself that they stand on their own building.
- Play-through: `--folk-shots <dir> --wear-only --seed 3`, script /home/user/wearshots.sh (about 5 minutes; four years go by in it).

## Pictures

- `58-shots/01q-the-roof-lets-the-weather-in.png`
- `58-shots/01r-planks-set.png`

## Checked

- Two new tests in Home.cs (the rule over two years and the patching; timber read off pieces). With the home, door and saving tests: 15 pass.
- Lands with nobody playing are unchanged (seeds 1 and 4).
- The play-through, seed 3, all checks ok.

## Not done

See BUGS.md, lines for 58.
