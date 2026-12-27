# 31: horses

On top of 14fafa8. `git am 31-horses.patch`.

## What changes
- **Where they come from.** Better-off newcomers may bring one, and mares foal in spring where there is another horse about. Nothing else makes one. A foal works after two years.
- **What they cost.** 3 grain on a day at work, 1 a day in the stable in winter, and twice an ox's grass. A badly fed horse is slower and dies sooner.
- **Who keeps one.** A family reckons what a horse would save it (longer rounds for a trader, days at the plough, more beasts minded by a herder) less its corn and grass. It sells to whoever it is worth more to, also in the next market if that pays for leading it there. One nobody wants for a year ends as meat and a hide, sooner in a hungry house.
- **What comes of it.** Horses stay rare: 3 to 9 on a land after 20 years, mostly with traders, at mostly 1,000 to 6,000 coins. A quicker horse only pays where the next market is more than a day off by ox.
- **The player** buys one on the L page from a family that has one, or is told where the nearest is. X gets in and out of the saddle. Riding is up to twice as fast, and the horse carries 60 kg more. It eats from the pack, and dies of want. They get down by themselves to work, fight or go indoors. Not yet: a horse before the player's cart.

## Files of yours I touched
- `Player.cs`: `Swifter` and `Seat` (speed and height in the saddle), four small lines.
- `RealmMain.cs`: "horse" at the end of `BeastNames`, and the wider gap for `kind >= 4`. Also `_Ready`: with BeginFolk first, `--folk-shots` set `_shots` and RunShots ran in the same go, so whether to run it is now read before.

## For the screen
- `Beast.Horse` is new in `Frame.Herds`: horses and foals by the house. Foals are drawn full size.
- A trader's cart may now have a horse before it. The frame does not say which yet, so it looks as before.

## Checked
- Land tests: 102, of which 100 passed in the full run. The other two were too narrow (an ox bought that very day, and strays where nobody herds); corrected, and they pass.
- Six lands, 30 years: 7,996 people, against 8,021 with 30.
- Saves from 27 to 30 open and run 60 days.
- The older town: 147 of 147, on the final code.
- Whole play-through (`--folk-shots`, seed 1) on the final code: exit 0, horse bought, led and ridden (60.5 m in the time 33.6 m took on foot).
- Four new tests in `Horses.cs`: every horse is accounted for, a trader gets further and pays for it in corn, and the player buys, rides, feeds and sells one.
- The land tests and the growth run were on 8a68e99, before I moved the patch to 14fafa8 and made one small fix to how an inherited horse is fed. The horse, draught and garden tests (14) pass on the final code.
