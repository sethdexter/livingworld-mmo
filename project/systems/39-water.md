# 39: water for oxen and people

odyssues, 24 Dec 19:33: "grain and water". Horses have drunk since patch 32. Now people and oxen do, and the water has to be carried.

## What happens

- Every person wants 12 kg of water a day and every ox 35. It comes from the nearest dug well of the place, or a brook or river, whichever takes least time (`Family.WaterFrom`, `WaterFar`, `WaterAt`).
- It is carried on a yoke, 24 kg a load, there and back at walking pace, and winding it up at a well takes longer than dipping at a brook. Oxen are led to the water morning and evening. Everybody in the house from 8 years up shares the carrying, and that part of the day (`Family.Fetching`) comes off all their work.
- A well gives about 1,500 kg a day, enough for about a hundred people. When more is asked of it, everybody gets a share and fetches the rest from running water, however far that is (`Settlement.WellsGave`).
- In the summer of a poor year (`Realm.BrooksDry`, about one summer in nine) the brooks stop, the wells give 40 to 70 percent (`Realm.WellsStand`), and rivers go on. News kind "drought".
- Nobody gives more than about a third of the day to water. Past that they go short (`Family.Thirst`): people fall sick more, oxen die after three dry days, the place draws fewer newcomers and thirsty families look for a better one.
- Wells are no longer dug as a matter of course. Each household remembers the hours a well at its door would have spared it over the last year or so. The village digs one where that adds up to more than the digging costs, and digs it itself as before. A hamlet beside a brook does without until a summer the brook stops. A grown village digs a second and a third where houses are far from the first or the first is overdrawn. A well now takes 24 days of digging, 30 stone and 6 planks (it was 6, 10 and 4).
- Whoever plays: `Realm.Drink(Settler who, Point at)` drinks and fills the skin (two days of water) if there is a river, a running brook or a dug well within 14 m of that spot. It also tells the land where they stand. At day's end, with water within 200 m of where they last stood, or after a night in a rented bed, they have drunk. Otherwise the skin goes down by a day, or a mug of ale from the pack does. After a day without (`Settler.DaysDry`) they work at seven tenths, after two they lose 10 health a day down to 15. A settler whose whereabouts nobody has told, or who is not being played (`Lodges`), is taken to look after themselves.
- Horses use the same water, so a dry brook is no use to them either.

## What the screen calls

- `MainLand.cs` asks `Drink` once a second on foot, together with the horse's `Water`, and flashes "You fill your waterskin." The purse line shows "thirsty" or "parched, N days".
- People going for water in the morning now walk to their own household's well or bank (`RealmFrames`), and a person's facts say when they carry water far or go short.
- For drawing (prototype thread, when there is time): `Realm.BrooksDry` to show a dry bed in such a summer; every `Structure` with `Plan == "well"` in `Settlement.Works` is a well, and there are more of them now, away from the square too.
- For online play: `Drink` takes the settler and the point, and checks the water itself.
- `--folk-shots <dir> --water-only --seed 3` plays just this part.

## Choices Claude made, easy to change

12 kg a head, 35 an ox, 24 kg a load, 1,500 kg a well a day, a third of the day at most, brooks dry when the year's weather is under 0.85, a skin of two days, a well serves 160 m round it.

## Not yet

- The oxen and beasts of a player's own holding do not need water.
- Herds at pasture, pigs and gardens do not need water.
- Nobody sells water or carries it for pay, and inns do not need it for ale.
- Families do not choose a house plot for being near the well, beyond what they did already.

## Checked

- Applies to be751cb with `git am`, same tree as here. The game builds.
- 37 tests pass: the 5 new ones in Water.cs and the 32 older ones with a played person in them (Horses, FieldAndRoad, LivingOffTheLand, LandOfYourOwn, OwnShop, HiredBench, BuiltGround). One older check was loosened, see BUGS.md. No full suite.
- Six lands after 30 years: 9,221 people (1,364, 1,183, 1,704, 1,161, 2,240, 1,569), against 8,578 with 36. Hunger about 0.005, coins balance. 12 to 61 wells a land, a third to a half of the households still dip at a brook or river. Two to six dry summers a land. Carrying takes about half a percent of the day on average, and up to a quarter at the worst.
- `--water-only` on seed 3: exit 0. Two days out in the dry shows "thirsty", a walk to the well fills the skin.
- A save from 38 opens and runs 60 days.
- Not seen: any household going short of water, and villagers at their own well or bank on screen.
