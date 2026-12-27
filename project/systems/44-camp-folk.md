# 44: trolls that are not warriors

Until now a clan decided as one: it set a share of warriors, every grown troll met a march, and two fifths left when the camp was too full. Now each troll weighs it for itself, the way the villagers do.

## What each troll weighs

- **The club** (`Realm.ClubAt`). Every six days each grown troll looks at how pressed the camp is (a quarter, rising with hunger) against its own mark, which comes from its nature and years: the restless take the club first, the careful and the old last. When the store fills again the careful lay it down first.
- **Standing or running** (`Realm.Mettle`, `Realm.Stand`). When strength comes for the camp, the fit warriors stand. Each of the others weighs the odds, the store and the young it would lose, its own nature, years and wounds, and what it has learned to fear of that place or that person. The boldest decides first, and each who stays makes staying look better to the next, so a camp holds together or breaks. Children always run.
- **A march** meets only those who stand. Those who ran each carry 12 food away, so less is left to loot, and they found a new camp with the survivors as before.
- **Leaving** (replaces the rule that two fifths go at 40 heads). Every thirty days each grown troll weighs crowding, hunger and a hostile place within two hours' walk against how long it has been settled. Six or more who would go leave together with their share of the young and the food. If more than four in five would go, the whole camp moves.

## On foot

- A camp notices a stranger within 110 m (`Realm.CampWakes`). Those who run make off 220 to 480 m on the far side and come back the hour after the stranger has gone. Those who stay come out by their huts.
- Within 40 m (`Realm.CampCornered`) those who stayed are sent to the view as `Look.TrollWarrior`, so the fight code that exists treats them as fighters. Nothing new to draw is needed for that.
- New in the view: with nobody to speak to, a troll within 14 m can be looked at with F. Its page says what it is and what it is doing about you ("Has run from Grukh's camp until the stranger is gone", "Stays by its hut at Grukh's camp, whoever comes").
- The camp only knows where a player stands through `Realm.Drink(who, at)`, which the view already calls each second.

## For the screen and for online play

- `RealmFrames.HasRun(troll)`, `RealmFrames.StaysBy(troll)`: what a troll made of today's stranger.
- `Realm.Stand(clan, coming, place, who)`, `Realm.StandsFor(troll, …)`, `Realm.Mettle(troll, …)`, `Realm.Menace(who)`, `Realm.ClubAt(soul)`; counters `Realm.Ran`, `Realm.Stood`.
- Worth drawing: troll children are sent as `Look.Troll` like the grown, so they are drawn full size.
- Play-through: `--folk-shots <dir> --camp-only --seed 1`.

## Choices Claude made, easy to change

The weights in `Mettle` and in leaving, standing at 0.6, 12 food carried off, 110 m and 40 m, six to leave together.

## What moved, with nobody playing

Six lands after 30 years: 7,584 people, against 8,450 before (seed by seed 1,356, 966, 1,732, 741, 1,242, 1,547 against 914, 1,314, 1,557, 1,350, 1,573, 1,742). Hunger and coins are as sound as before.

Trolls are harder to root out. In the one land looked at closely (seed 3, 30 years): 223 trolls in 12 camps against 109 in 3, 150 raids against 115, 93 marches won and 1 lost against 44 and 0. At those marches 156 trolls who were no warriors ran and 42 stood. Those who run live to found the next camp, which is why there are more camps and more marches.

Two rules were set by what the lands showed, not by taste:

- With the first weights too few took up the club, camps of fewer than four fighters never raided, and one camp starved with 50 young. Hunger now counts for more (`0.25 + 0.5 × hunger` against the mark).
- With the first weights nobody ever stood at a march. The store and the young now count for more and old fear of the marching place for less.

## Checked

- Four new tests (`tests/LivingWorld.Tests/Camp.cs`) pass.
- `--camp-only`, seed 1, exit 0: a camp of 76, 57 of them young. At 85 m the 57 young run and 10 grown stay; known as a killer of trolls, 65 run and 2 stay; among the huts all 10 who stayed have clubs and the player is struck down. Pictures in `44-shots/`.
- Game and server build with the patch on aae78f4.
- Older march tests: see below.
- Older tests it touches: the three march tests, the two troll tests in RealmTests, and TrollsWeighSomebodyUp and ARaidEndsAsItsHourEnds in NeedsTests pass. Three of them needed a change, because the histories are different now and each looked for one particular case:
  - `Marches.PeopleComeWhenThePurseIsWhatTheyAsk…` and `WhoeverIsThereHasTheirShare…` now search 12 lands for a suitable camp (was 6 and 8), and the first takes a march called off as an ending.
  - `ARaidEndsAsItsHourEnds` counted the grain of the raided village, whose people had fled to the next one. It now follows the robbed households.

Patch: `44-camp-folk.patch`, made on aae78f4. It applies unchanged on 3189057, and game and server build there.
