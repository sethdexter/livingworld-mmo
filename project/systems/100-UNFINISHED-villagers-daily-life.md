# 100 UNFINISHED: villagers live their day where they can be seen

Stopped 27 Dec 2026, about 09:45 UK, when the systems thread became a design thread. Not merged. The design, with the questions
put to odyssues, is the doc "Villagers' daily life: design": https://claude.ai/artifact/Jg8iwUsJi8UMX7tDq3fGok
Wait for their answers before finishing this: the rule may change.

Asked by odyssues, 27 Dec 09:14 UK: "nps need to be actually moving around the town and always existing somehwere when no off
wokring, socializing, leisure, campefires, cooking indoors reall need to flesh this out now".

## What it is
One commit on the bundle head e59e054 (`git am` it there). Only where people are hour by hour changes (RealmFrames), no rule of the
land, so lands with nobody playing keep their history and the whole suite is not needed.

- `src/LivingWorld.Sim/Realm/RealmFramesLife.cs` (new, partial class RealmFrames): `Hearth` (a household's fireside for the day: who
  cooks, when they eat, wood or none, house or tent), `Breakfast`, `Midday`, `Chores` (a day without work), `Small` (under fives),
  `Playground` (children gather), `Evening` (supper, then a weighted choice: fire on the green, inn, kin or neighbour, doorstep, well,
  walk, own fireside), `Evenings` (who lights a fire on the green), `Burning` / `Smoking` (what the frame lists), `Busy(id)`.
- `src/LivingWorld.Sim/Realm/RealmFrames.cs`: class is now `partial`; `Plan` calls the above (the work errand still says
  "Goes to the fields"); `Errand.Pose`, `Being.Pose`, `Being.Says`; `Hour` records pose changes; `Dawn` calls `Evenings(day)`.
- `src/LivingWorld.Sim/Frames.cs`, for the view: `enum Pose { None, Sits, Cooks, Eats, Sleeps, Talks, Warms, Plays, Tends }`;
  `Walker.PoseBefore`, `Pose`, `Stances` (every change within the hour), `PoseAt(t)`, `Indoors`, `WorksBefore`;
  `Frame.Fires` (`Fire(At, Family, From, Until, Cooks)`, Family -1 for a fire on the green); `Frame.Smoke` (indexes into `Homes`).
  Indoors, a pose says where in the house: Cooks and Warms at the fireplace, Eats at the table, Sleeps in a bed, Sits on a bench.
- `tests/LivingWorld.Tests/DailyLife.cs` (new): six tests, about two minutes.

## Measured (probe on the container's disk, /home/user/g100: `dotnet /tmp/g100out/g100.dll seed years dayOfYear`)
Land 2, year 6, 8 villages, 316 people, people at the half hour averaged over three days.
- Summer, 10h: 104 at work out of doors, 83 playing, 13 walking, about 100 under a roof (was 165). Nobody idle.
- Summer, 20h: about 100 out of doors; 6 fires on greens, 7 by tents, 63 chimneys. Grown people: 46 at a green fire, 36 at their own
  fireside, 17 walking, 14 calling, 11 at their door, 8 at the well.
- Winter, 19h: 137 abed, about 20 out of doors, 2 green fires, 65 chimneys all day.
- Land 3, day 50: 15 of 31 households in tents, 14 fires before tents at supper, about 40 sitting round them.

## Not done
- Tests: on the last full run of DailyLife 5 of 6 passed; `WhoeverHasNoRoofYetLivesRoundAFireBeforeTheTent` failed through the
  test's own mistake (it asked for a cook who stood still), mended and NOT rerun. A run of DailyLife with KeepingTests, FrameTests,
  RoomOfOnesOwn, Camp, FieldAndRoad, FrayTests, Guise, RealmTests, WayfindingTests, WildAndHerds, WorkingBeasts and Stalls was
  started and its result is at the foot of this note if it finished.
- Online tests not run. The tests project showed 13 build warnings where 12 are expected; not looked at.
- Nothing is drawn: no fire, no smoke, no sitting or eating figure. godot/Crowd.cs line 372 is where a working figure gets its
  movement; poses would go there. No play-through, no pictures.
- A fire on the green burns no wood. No talk passes between people. Stall keepers have no midday meal. Old saved games: new lists
  start empty and `Busy` guards a missing word, but no old save was loaded to check.

## The run with the older tests (27 Dec, about 09:45 UK)
The run had not finished when this note was written; its output was on the container disk only (/tmp/t100b.txt).
Failing so far: RoomOfOnesOwn.NobodyStandsInsideAnotherPerson(seed 2, years 9): "5 pairs of people stood within 0.45 m of each other, out of 12347 standings". My guess, not checked: a lodging household and its host get the same places on one doorstep (Doorstep counts places by the member's number in their own family), or seats that Apart does not see as taken at the same hours.
Both cases of that test fail (seed 3, years 6 as well).
