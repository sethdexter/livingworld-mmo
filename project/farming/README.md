# Cattle sheds and field work: UNFINISHED, not to be merged or put on the PC
Trial code from the "Design farming and cattle stables" thread, on e59e054. Since 27 Dec 2026, 10:35 UK that thread is for design with odyssues.
- In it: cattle sheds raised by households, dung on fields, beasts in stalls and out by day, ploughing and reaping along the rows, drawing (godot/LandHerds.cs), pictures with `--realm-shots <dir> --realm-farm`.
- Compiles. Never looked at in the running game.
- Tests that touch it: 38 passed, 7 failed, RoomOfOnesOwn and FrameTests did not finish. Failures not looked into; not known whether they fail without the patch.
- Not begun: the player's part.
- byres.py makes the three shed plans for the kit.
- Failing (causes not looked for): Horses.ATraderWithAHorseGetsFurtherInADayAndItEatsTheirCorn; WildAndHerds.HerdsAreSeenWhereTheirHerdersAreAndClearOfHouses (seeds 3, 5, 8); Plots.Half_a_strip_ploughed_looks_like_half_a_strip_ploughed_at_once; SeedCorn.WhoeverHoldsGroundIsGivenTheMealOnTrustWhenThePotIsEmpty; FieldAndRoad.PloughingIsSeenTheSameDay.
