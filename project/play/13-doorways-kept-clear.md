# Play 13: doorways kept clear

odyssues, 27 Dec 2026, 09:56 UK: "make sure people dont put funiture thats blocks people getting into houses". One commit on d849039.

- Found: what villagers put in their own houses does not block the door. `--wayin-shots` walks in at the door of every finished house and one step on: 89 and 69 houses on lands 2 and 3, none stopped. The pieces of 292 villager houses are the same with and without the new rule.
- Missing was a rule for whoever builds by hand. Now: nothing loose (bed, table, barrel, bench...) within 0.95 m of the middle of a doorway on the same floor, and no doorway where such a thing stands (`Lots.Refusal`, `Lots.WayClear`, so alone and online); nothing at all built within 2.2 m of the step before a household's door (`Realm.WhyNotBuild`, "That is the way in to the X family's house.").
- Check: `--fixed-fps 20 -- --wayin-shots <dir> --seed 2` (tools/wayin.sh, 2 minutes), exit 0 on lands 2 and 3.
- Not looked at: things villagers set down out of doors (stalls, works, tents) near doors. Not run: unit tests, Windows.
