# 17: what people need decides

Applies on 7bff955 with `git am`. odyssues, 24 Dec 12:39: "all systems and roles emergent through needs".

No frame changes. For the screen: `Booth.Wage` is now what that helper asked for (an instance value, not a constant), and `Realm.ClerkAsks(place)` says about what one would want; MainFolk.cs is already changed. `Realm.RentAt` follows what stalls there take. New event kind `theft`.

## Changed (Realm/RealmNeeds.cs holds most of it)
| What | Was | Is |
|---|---|---|
| A day's pay | 95 for a guard, 90 for a clerk | what a day's work has been bringing there, and how much people have put by |
| What a thing is worth | a table | the days and materials that go into it at local pay |
| Asking prices | held between 0.4 and 5 times the table | sellers who need coin take what they can get, others hold out for their cost |
| Guards | by head count and fear | hired while one more saves more than that person asks |
| Market dues | 4% plus fear | what the place needs for its guards and next building, up to 25% |
| Walls, towers, bridges, halls | from 45, 60 or so people | when what they save over three years beats the cost |
| Farm size | three fields each | what the family brought in last autumn, and whether grain is wanted |
| Own market | from 70 people | when most of what is bought can be had at home |
| Inns, mills, sawmills, barns | one per so many people | when an owner reckons it pays back in two to five years |
| Clearing a road of trolls | 250 a troll | days' pay for a party that would win, if the tolls cost more |
| Theft | only players | the hungry with no coin may steal; that is a reason to hire guards |

## Still fixed
- What each of the 30 crafts can make from what, and what its tools cost. Nobody invents a new craft.
- Bodies: food needed, ages, births, illness, chances in a fight.
- Newcomers and new trolls come from beyond the map at a rate that depends on how things stand here.
- Tastes start from fixed averages that vary by family: ale, candles, chapel and so on.
- Market every day for those in town, every fourth day for those outside, a feast day every seventh.
- How far ahead people look, what a life is reckoned at, how much put by feels safe.
- The player's punishments and job pay multipliers.

## Known
- A path fallback: a house whose door is shut in by the wall is reached in a straight line through it (3 of about 1,070 ways checked, one house).
- Growth over 20 years on three seeds: 561, 650 and 813 people, hunger 0.02 or less, no coin made or lost. Guards are few because walls do most of the work.
- Checked: all 168 older and Realm tests, 2 new ones, godot builds with 0 errors.
