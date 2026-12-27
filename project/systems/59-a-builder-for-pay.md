# 59: somebody from the village sets the planks for pay

Since 58 a house built by hand wants planks now and then, and only its keeper's own hands could set them. Villagers already leave their work for a day to dress a player's stone, or to work at a player's bench, for what they ask. Now they do the same for a house's timber. Nobody is a "builder" by rule: whoever in the village asks least for each plank comes.

## What it does

- **The offer:** `Realm.PatchOffer(who, at)`, standing on one's own building where something wants a plank and planks are at hand. Everybody in the village who is fit, free today and willing to deal is weighed: their own asking for a day, against the planks they would set in it (ten a day for a practised builder, fewer for others, fewer still without a tool in the house). The one who asks least for each plank is offered, with how many planks and the price.
- **Having it done:** `Realm.HavePatched(who, at)`. They are paid, put their own work down for the day and stand at the house. The planks come out of the keeper's pack first, then out of the keeper's chests a few steps off (`Realm.PlanksBy(who, at)`). None of the keeper's own day is spent.
- The same person does not come twice in a day; the next offer is the next cheapest.
- Households that will not deal with the keeper do not come, and a village that wants the keeper offers nobody.
- The page (J) shows the offer under the timber row, with a button.

## Numbers

None new: a builder's ten planks a day and the 0.45 of it that unpractised hands manage are from the villagers' own roof patching; the asking and the tool rule are from stone dressing.

Measured in the play-through (seed 3, Penwood, year 11): Ysolt Withy sets 12 planks for 31 coins. The keeper's own hands set 8 to 10 in a whole day.

## For the other threads

- **Prototype thread:** nothing to wire. The row and the button `folk:havepatched` are in MainStone.cs (mine).
- **Online thread:** `Realm.PatchOffer(who, at)` returns `(int Who, int Planks, long Price)?` and `Realm.HavePatched(who, at)` returns the planks set, 0 if nobody came. Both check themselves where the settler stands. `Realm.PlanksBy(who, at)` for a page.
- The weathering play-through now also hires: `--folk-shots <dir> --wear-only --seed 3` (script /home/user/wearshots.sh).

## Pictures

- `59-shots/01q-the-roof-lets-the-weather-in.png` (the offer under the timber row)
- `59-shots/01r-somebody-from-the-village.png` (twelve planks set, the next offer)

## Checked

- New test in Home.cs. With the other home tests, the stone-dressing test and saving: 10 pass.
- Lands with nobody playing are unchanged (seeds 1 and 4).
- The play-through, seed 3, all checks ok.

## Not done

See BUGS.md, lines for 59.
