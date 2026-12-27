# 96: the bell, and a village that stands with whoever gives their word

From the bug list (87: "a played person in the village does not count in its reckoning"). My own pick, towards the top job of giving the player more to do; not asked for by odyssues in these words.

## What a player gets

- **The bell.** Until now a player heard of a raid only after it was over. Now, on the morning trolls set out for a village, whoever is in it is told once: "The bell rings. 6 trolls of Grukh are coming for Kirkfell and will be here towards evening. 7 have turned out, and reckon they would be the first to give way. As it is nobody stands: people will keep out of their way." The village's page says it too, in red, and the page about trolls says what the village means to do.
- **Your word.** In the trade box, like any dealing with villagers: "Your word that you will stand with them against the 6 trolls coming towards evening". The village counts again with the player beside it. If it would then no longer be the first to give way, it stands. If not, the line says why: "Even with you beside them they would be the first to give way."
- **It is remembered.** Whoever gave their word has to be there at the hour, in the village or where the trolls come in. If they are, the village remembers that they came, and counts on them more for a march too. If not, those who came out see it, nobody stands, and the telling says so: "One who said they would stand with them is not there, and nobody stands against so many". The word can be taken back before the hour at no cost.

## How it is decided (no new numbers but one)

The village's own reckoning of 87 is kept: those who turned out stand only if a third of the band would be down before a third of them. Two things are added when a player gives their word:

1. The player's strength counts beside theirs (1.1 with an axe to 1.8 with sword and shield, about two or three villagers), by what their word has been worth there before, as for a march.
2. Those who did not turn out think again, each by the rule people already use when a player fights trolls near them (`Heart` in RealmFray.cs): the odds, their own door, kin already in it, how well the household knows the player. The one new number: `WordDoubted` 0.4, how much less heart people have for somebody whose word counted for nothing here.

Lands with nobody playing are untouched: no chance is drawn and no number changes unless a player gives their word (checked on lands 1 and 4 to year 13, see below).

## Measured

Four lands, years 4 to 10, 144 raids, nobody playing: 4 villages stood by themselves. A stranger's word would have turned 5 more, the word of somebody the village knows well 8 more. Where it turns: villages of about 25 people and more (Oldton, 48 people: 13 turned out, 19 stand with a stranger; Salbeck, 59: 9 turned out, 23 stand with one they know). A hamlet of nine cannot stand against seven trolls with anybody, and says so. Trolls pick places they can beat, so most raids fall on hamlets.

So this is the edge case made playable, not a new war. And the word only brings people out. By the reckoning it is then about even, and in the played raid below the seven of Kirkfell lost with the player standing back. What wins it is the player fighting in that hour: a band runs when a third of it is down.

## Played (`--stand-only`, land 4)

No step failing, twice. Elmfield (4 people, 3 turned out against 7 trolls) says no: "Even with you beside them they would be the first to give way." In year 7 six trolls of Grukh come for Kirkfell (24 people); seven turned out and nobody would stand. The player gives their word in the trade box and the seven stand. At 18:00 all seven are in the line where the trolls come in. The telling: "6 trolls fall on Kirkfell. 7 stand against them, and a stranger with them. The trolls carry off what they can and burn the fields. 2 lie dead." Kirkfell remembers that the player came (word kept 1).

Pictures in `96-shots/`: 01 the bell, 02 the village page, 03 the word in the trade box, 04 the page once they stand, 05 the bell again, 06 the line, the trolls and the player, 07 after.

## Tested

- New test `Stands.AVillageThatWouldHaveKeptOutOfTheWayStandsWithSomebodyPlayedAndRemembersWhetherTheyCame` (land 1 to year 12 at most): a word kept, a word taken back, a word broken, and a place that says no. Passes, with the 15 other tests whose names hold "Stands" (16 of 16).
- Lands with nobody playing: lands 1 and 4 grown to year 13 with and without the patch give the same people, fights, fights stood, fallen, killed, coins and tellings at years 6, 10 and 13. So no whole suite.
- `git am` clean on 3a4f0e6 (95, online 80 and 81 are in); the game (9 warnings, none in these files), the server (0), the tests (12) and the online tests (2) build.
- On 9ae3db0 with the patch: the new test and the older raid test (`Raids`) pass, 2 of 2.
- The online tests (`SharedDealings`, `SharedFights`, 41) were started on 9ae3db0 with the patch and ended after the handover: 43 of 43.

## Files

- `src/LivingWorld.Sim/Realm/RealmTrolls.cs`: `Realm.RaidOn`, `RaidsAfoot`, `StandWith`, `StandsWith`, `WouldStandWith`, `ByWhen`, record `Onset`; `Rallied`, `Reckons`, `Rallies`, `Counts`; a fight's list of defenders is now a list that can change until the hour.
- `src/LivingWorld.Sim/Realm/RealmFrames.cs`: when a village thinks again, people's walks for the rest of the day are laid again (those who now stand go to the line, the rest bar their doors).
- `src/LivingWorld.Sim/Realm/RealmTerms.cs`: terms `stand.P` and `standback.P` on the page about trolls (`Talk.March`), so the online game has them through the box too.
- `godot/MainMuster.cs`: the bell (`Alarmed`), the page's line (`Onset`), and where the player stands is told to the land on a raid day as on a march day.
- `godot/MainFolk.cs`: the village page's red line, the play-through `PlayStand`.
- `tests/LivingWorld.Tests/Stands.cs`: new.

## For the other threads

- Online: a player's place is told to the land only while they are in a march (`DealingsCraft.cs` line 137). For a raid the land also takes where they last drank today, but `_realm.Stands(Me, At)` while `_realm.RaidsAfoot` would be surer. The bell is solo only so far: `Realm.RaidOn(place)` has everything it says.
- Play: `Realm.RaidOn(place)` could be a line in "Worth doing here".

## Left open (in BUGS.md)

- The bell stays on the screen while the page about trolls is open, and slides left over the top panel (the older fault with flashes).
- Somebody who dealt much with a village brings out only a few more than a stranger (8 against 5 raids turned in 144).
- A player whose word brings a village out and who then stands back gets people killed for nothing, and nothing is held against them for it as long as they were there.
- Villagers who would stand by a player are asked only when the word is given, not again if trolls die on the road.
