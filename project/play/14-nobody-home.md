# Play 14: nobody answers when nobody is in

odyssues, 27 Dec 2026, 09:57 UK: "if you knock at a door should only be able to barter etc is someone is home". One commit on play 13.

- `RealmFrames.AtHome(family, hourPart, shown)`: somebody grown of the household within 9 m of the middle of their house (6 m of their tent; the host's house for lodgers) at that hour. `RealmFrames.OutOfDoors(family, from, ...)`: the nearest grown one out of doors.
- Alone (MainFolk.cs TradePage) and online (Dealings.Trade): at a door with nobody in, the page says "Nobody answers.", names one of them who is out and how far, and "Show me the way" turns the arrow to where they are (`folk:find:<id>` alone, knob `find:<id>` online, `_toSoul`). Speaking to them there opens the same box as the door would. A household's stall, or one of them within reach out of doors, is dealt with as before. A lodger still gets "Go in and sleep till morning" at the door.
- Measured, lands 2 and 3: somebody is in at 72 of 96 households at 7:00, 46 at 11:00, 56 at 15:00, 93 at 19:00, all at 22:00. Every household with nobody in had somebody to be seen out of doors.
- Check: `--fixed-fps 20 -- --home-shots <dir> --seed 3` (tools/home.sh), exit 0 on lands 2 and 3. The older unattended runs call at doors at any hour and are let in (`_knockAnyHour`); the online tests likewise (`Dealings.KnockAnyHour`, tests/LivingWorld.Net.Tests/AnyHour.cs). Online tests: 130 of 131 in the full run, the one (PoorLine.ARunnerIsNotPutBackAndIsSeenToRunSmoothly, a timing test) passes alone. --door-shots and --ask-shots exit 0.
- Not done: no online test or picture run of the rule itself; unit tests and Windows not run.
