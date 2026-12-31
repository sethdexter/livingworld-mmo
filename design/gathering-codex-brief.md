# Codex brief: wood, stone and ore gathering

Owner's ask (31 Dec 2026): get woodcutting, stone gathering and ore gathering really working, each with a source, equipment, skill, refinement and use. Code read on main at version 77.

## Rules for every task
- Read `CLAUDE.md` first. Multiplayer only: work goes in `src/LivingWorld.Sim`, `src/LivingWorld.Net` and `godot/Online*.cs`.
- A thing is not done until it shows on screen, for the player and for other players.
- Whatever a player can do, a villager can, and the reverse.
- Smallest change that does the job. Reuse what is there. No new framework.
- Anything new that is sent needs `Protocol.Version` + 1 (now 77). `Does` is sent in 6 bits.
- Kept lands must still open: add saved fields only at the end of a class or struct.
- Edit only; do not commit or push. One task per run. End by listing changed files and anything you could not check.

## What is there now
| | Wood | Stone | Ore |
|---|---|---|---|
| Player action | `DealingsFell.cs`, `godot/OnlineFell.cs`: walk up, timed strokes | `Hand.Rock` in `Dealings.cs`: one F press, `Realm.Quarries` | knob `mineore` on the purse page, `DealingsMoney.cs`, `Realm.Mines` |
| Player tool | none needed | none needed | none needed |
| Player skill | `Job.Woodcutter` | none | none |
| Villager | `RealmWork.Fell` | `RealmWork.Toil`, `Job.Quarryman` | `RealmWork.Toil`, `Job.Miner` |

Also: `Quarries` and `Mines` are in `Realm/RealmCoinage.cs`; seams are `Land.Seams` (`Realm/Land.cs`), drawn by `godot/LandRocks.cs`; tools per trade are `Callings.ToolsOf` (`Realm/Callings.cs`), tool effect and wear in `Realm/RealmTools.cs`, `Strength(who, part, tool)` in `Realm/RealmHolding.cs`; splitting logs is `Realm/RealmCleave.cs`.

## Tasks, in order
**1. Tools help, never required** (owner, 31 Dec: "gathering tools only make it easier"). Anyone can fell, split, quarry and mine with bare hands, slowly; an axe (wood) or pick (stone, ore) makes it clearly faster, for players and villagers alike, and wears with use. Villagers already get this from `Tooled`; players do not get it for felling or stone and ore.
Done when: with and without the tool both work, the tool is faster, and it wears.

**2. Stone and ore like chopping.** F at a rock or ore seam starts a swing with the same timing bar, chips and sound as felling, pick in hand, seen by others (`Does.Mine`). Server checks reach, tool and pace, as `DealingsFell` does. Remove the `mineore` button from the purse page. Keep the poaching check (`Poached`).
Done when: both can be gathered by walking up and pressing F, and another player sees the swing.

**3. Skill.** Quarrying and mining get a skill like felling's (`Practise`, `Mastery`): faster strokes and a chance of more per go. Villagers already have `SkillAt`.
Done when: the skill rises with use and shows on the skills page.

**4. Villagers at the rock.** A quarryman or miner who is working is drawn walking up to a real rock and swinging a pick, as `AtTheTree` does for woodcutters. Check the quarryman gets the pick and the mining pose at all.
Done when: seen on screen at a rock, not in mid-air.

**5. Rocks empty.** A seam looks smaller as `Seam.Left` falls and is gone at 0. Today a worked-out seam looks full. Needs the amount sent to the client.

**6. Refinement.** Rough stone is cut into blocks at a mason's bench (`Stuff.Block` and `mason_bench` exist; find what already cuts blocks before adding). Ore and charcoal become iron bars at an anvil (`Realm/RealmHandwork.cs` has "pair of iron bars"; check players can do it). Each shows in the hands. Logs to planks already works.
Done when: player and villager can do both and see them.

**Use** needs no new work: planks and blocks build, iron makes tools including the axe and pick.

Start with 1, then 2. Numbers (stroke counts, yields, wear) are yours to guess; mark them.
