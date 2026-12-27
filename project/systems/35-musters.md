# 35: bounties and expeditions

On top of 754945db. Until now dice decided when a town marched. Now each person decides.

## In play
- At a well, "Hear what they say" lists the camps and watched roads near by. Put coin up, take it back, or say you will go along.
- The page says how many trolls there are said to be, how many people would come, and what they would come for in all.
- On the day an arrow shows the way and the hour. Whoever is within 150 m when it starts counts in the fight and shares what is over. If you only said you would come, you get nothing.

## Rules (Realm/RealmMuster.cs)
- Everybody able within 5 km weighs the lost day, the chance of dying and who they would leave behind, against what they fear for their home, what is in the camp and what they lack. That gives what they ask.
- Towns, by fear or lost trade, and traders on a watched road put up what is missing, if together they can.
- They go when those who agree are 1.3 times as strong as the trolls are said to be. The rumour can be wrong, so marches can be lost.
- Each brings a day's food. The families of the dead are paid. After a lost march the rest of the coin goes back.
- `Realm.Musters`, `Threats`, `MusterFor`, `CallOut`, `GoAlong`, `TakeBack`, `Stands`, `SaidToBe`. Fights use `Frame.Fights` as before, settled at their hour like raids.
- `Realm.Clash` is gone.

## Files
- New: RealmMuster.cs, godot/MainMuster.cs, Marches.cs (tests). Hooks in my files only. None of yours are touched, and B on foot stays free.
- `--folk-shots <dir> --muster-only` plays this part. Use seed 3: on seed 1 no village is big enough that early.

## Tested
- 3 new tests pass. The page and a march were played on screen in the cloud.
- Six lands after 30 years: 9,039 people (7,866 with 33). 322 marches won, 9 lost.

## Not in yet
- Seed 1 stays small, with 652 people after 30 years against 1,167 with 33. Not looked into.
- People do not walk with the player or wait for them. Trolls do not see a march coming.
