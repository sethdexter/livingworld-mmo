# Living world prototype

One town of 10,000 people, its farms, two bridges and a troll clan, simulated hour by hour and shown in Godot. It is one continuous map with no zones. The simulation is plain C# with no engine code in it, so the same library can later run on a server.

## Work on it from any computer

    git clone https://github.com/sethdexter/livingworld-mmo.git

Then see [Run it from the code](#run-it-from-the-code). Pull before you start and push when you stop.

| Folder | Holds |
| --- | --- |
| `src`, `tests`, `godot`, `tools` | the game |
| `assets` | the art as it was made; `tools/sync_kit.sh` and `tools/sync_figures.sh` copy it into the game |
| `design` | the design decisions |
| `project` | patches, notes, test runs and screenshots from the work so far, kept as a record |

To play the newest built game on Windows, double-click `Play the game.cmd`: it pulls the code and the newest game from git if there is one, then starts it. `Update the game.cmd` does the same without starting it. The game is on its own branch, `game-build`, put there with `tools/pack_windows.sh` and then `tools/push_build.sh`.

Not in git, because they can be fetched again: the Godot editor and the .NET SDK.

## See it on Windows

Unzip `LivingWorld-windows.zip` and run `LivingWorld.exe` in the `Living World` folder. Nothing needs installing.

| Do this | To |
| --- | --- |
| WASD or the arrow keys, or drag with the middle mouse button | move over the land |
| Mouse wheel | zoom |
| Q and E | turn |
| T | switch to the tactical view from high above |
| Click a person, or press R | follow them and read about their life (right click or Esc stops) |
| Space, and 1 to 4 | pause, and set the pace (1 is real pace: 15 minutes to the hour) |
| N | skip ahead to the next troll attack |
| B, H, C | find a warband on the march, go to the town, go to the troll camp |
| The East gate button | go to where the next attack will land |
| F11 | full screen |

Nobody has a name over their head. You tell people apart by size, shape, clothes and what they are doing.

## Who is who

| Look for | They are |
| --- | --- |
| A straw hat and a hay fork | a farmer. Farm women wear the straw hat with a shawl and an apron |
| A leather apron and a hammer | a builder, in a cap, or a smith, bald and broad |
| A hood and an axe | a woodcutter |
| A cap, a satchel and a pick | a miner |
| A white coif and an apron | a baker if a man, an innkeeper if a woman |
| A long robe, a hood and a staff | a healer |
| A coat, a beret and a belly | a merchant: a carter at home between journeys |
| A kettle hat, a spear and the town's red tabard | a guard |
| A kettle hat over their own clothes, with a spear, a sword and round shield, or a maul | townsfolk called out to fight who have no tool to swing. Woodcutters, miners, smiths, builders and farmers fight with what they work with |
| A hooded cloak, or a headscarf, shawl and apron | townsfolk with no trade just now. Children are small, with a big head for their size |
| Green and twice a man's height, with the clan's red cloth at the waist | a troll. Warriors carry a club. One in two of the others is a porter with crates on its back |
| A beret and a mantle in ochre | you |

People stand, walk, run, work, fight and fall in the movements the art thread drew: a woodcutter swings an axe, a miner a pick, smiths and builders hammer at bench height, a baker kneads, an innkeeper holds out a plate, and farmers toss hay with the fork. Their feet keep step with the ground they cover.

## Walk the town

Press Tab, or the Walk the town button, to step down into the town as a traveller in ochre. Tab again takes you back up. While you are on foot the world goes at real pace, so the townsfolk walk beside you rather than fly past. Keys 1 to 4 still change the pace, and going back up restores the pace you had.

| Do this | To |
| --- | --- |
| WASD or the arrow keys | walk, as seen through the camera |
| Shift | run |
| Click the ground | walk there |
| Mouse wheel, Q and E, or drag with the middle mouse button | zoom and turn the camera |
| Click a person | see who they are |
| F | work at whatever is nearest, or trade at a market stall (see Work and trade) |
| G | take up something to fight with (see Stand with the town) |

Walls, furniture, the town wall and the market stalls stop you. Doors are open to walk through and stairs can be climbed. When you are inside a house its walls are drawn only waist high so you can see the room, and whatever stands between you and the camera gets a hole in it.

You step down wherever the view from above was looking, so the Woods and Quarry buttons followed by Tab put you there. In the woods the leaves of the trees round you are thinned out, so you see trunks, stumps and the ground and are never hidden under a treetop. Trunks and rocks stop you like walls.

## Build by hand

On foot, press B, or the Build button, to take a building piece in hand. A panel on the right lists the pieces under eleven headings. Timber and Stone are the walls, with seven kinds of window, three kinds of door and two shop fronts. Angles are the pieces that cut a corner off at 45 degrees. Frame is floors, a floor with a hatch and the ladder that comes up through it, posts, beams and the knee braces under them, stairs for indoors and for the outside of a wall (climbing either way), and a balcony. Thatch and Slate are the roofs: slopes and their ends, outer and inner corners, a dormer, a low pitch, a spire and a ridge. Roof is gables and three chimneys. Yard is fences, a gate, a hedge and a drystone wall. Yard also has a gravestone and a grave cross. Street, Indoors and Work are stalls, a shop sign, furniture, inside walls, a fireplace and benches to work at. The piece shows as a pale shape where it would go, and turns red where it cannot.

| Do this | To |
| --- | --- |
| Click a piece in the panel | take it in hand |
| Move the mouse | choose where it goes: it jumps to the grid of 2 m cells |
| Click | put it up |
| Right click | take down the piece nearest the mouse, on the floor you are building on |
| R | turn it: a quarter turn for floors, stairs and roofs, the other face for a wall |
| PgUp and PgDn | build on the floor above or below; everything higher is hidden while you do |
| Ctrl+Z | take back the last piece |
| B or Esc | put the piece away |

A wall turns its face away from the room. A beam goes outside its wall. A roof slope put one cell further in than another sits one step higher, and a ridge, gable or chimney finds its height from the roof beside it, so a roof goes up by clicking along it. What you build is crooked in the same way as the town's houses, solid in the same way, and has doors and stairs you can use. It is saved, and is there the next time you open the game.

Houses need not be boxes:

- **A cut corner.** A diagonal wall stands across the middle of a cell. Put a corner floor in the corner cell of a floor and it cuts off the house's own corner by itself; on bare ground it cuts off the corner of the cell you point into, and R turns it. The diagonal wall, beam, gable and roof for that cell then line up with whatever diagonal piece is already there, on that storey or the one below.
- **A hipped roof.** An outer corner piece (a hip) goes at each corner of the eaves in place of a gable; R turns it a quarter. Further in, a hip sits a step higher like a slope does.
- **An L-shaped roof.** Where two roofs meet in the angle of an L, an inner corner piece (a valley) joins them, and the slopes behind it on both roofs climb on from it.
- **Low roofs.** A low pitch climbs half as fast, for a lean-to or a shed. Its gable has a face, and the game takes the left-handed or right-handed one so that the face looks outward at either end.
- **Outside stairs** are two cells long and stand with their middle on a corner of the grid, on the line of the wall they climb. R turns them a quarter; the landing is at the high end, where the upper door goes.
- **A balcony** or a **hanging sign** takes the face of the wall it is put on, and shares the place with it.
- **A spire** covers one cell and stands on its own: nothing climbs on from it.

The self-test builds one house that uses all of these (`Angled` in `Main.cs`), and it is the quickest thing to read to see how they go together.

You can build on any open ground within 14 m of where you stand: the square, the streets, the empty plots at the edge of town and the land outside the walls. You cannot build on a house of the town or on the next plots it will build on.

Pieces are made of planks and cut stone from your pack, and the panel shows what the piece in hand takes and whether you have it. Taking a piece down, or taking it back with Ctrl+Z, puts its planks and blocks back in the pack. The Build for free switch at the foot of the panel turns the cost off for trying things out; a piece put up for free gives nothing back when it comes down.

## Work and trade

This is the first loop of a profession: gather, make, sell, and build with what is left. You start with 30 planks and 10 blocks and no coins. The pack panel on the left shows what you carry, its weight, your coins and your level in two professions.

| Do this | To |
| --- | --- |
| F beside a tree | fell it: a few strokes of the axe, then it falls away from you and its logs are in your pack |
| F beside a rock | quarry it: every fourth stroke of the pick breaks off a load of two stones, and about one load in three has a lump of ore in it |
| F at a sawhorse or workbench | saw your logs into planks, two to a log |
| F at a mason's bench | dress your rough stone into blocks |
| F at a market stall | open the stall: sell logs, planks or ore to the stallholder, or buy logs |
| F again, or walk away | stop |

There is a sawyers' yard at the edge of the north woods and a masons' yard by the old quarry over the east bridge, each with benches to work at. A sawhorse or bench you build yourself works the same. A felled tree leaves a stump and grows back after 8 days. A rock shrinks as it is worked and rests for 6 days when it is worked out.

The stallholders are the simulated woodcutters and miners of the town, selling that day. The price is theirs: it rises when trolls hold the bridge their goods come over and falls when they are overstocked. They pay you 80% of what they sell at, out of their own household's purse, the town takes its sixteenth, and what you sell goes on their stall for the townsfolk to buy. So a load of logs carried in while the north bridge is held is worth more, and selling a great many at once runs the stallholder out of room or coins. No coin is made or lost anywhere: the self-test counts every coin in the world after a sale.

Felling and quarrying are practice in the Resources profession, sawing, dressing and building in Infrastructure. Each level makes that work an eighth quicker. The pack, your coins and your practice are saved.

## Stand with the town

A warband that comes in sight of the town or the farms no longer strikes at once. The bell rings, and it is two hours before they move: one in which they come up the last of the road and into line, and one in which they stand there. The news says so, the pace drops to Fast if it was quicker, and the East gate button shows the place. That is the time to step down with Tab and go out to meet them, or to stay behind the wall.

| Do this | To |
| --- | --- |
| G | take something in hand to fight with. Each press changes it: spear, sword and shield, maul, felling axe, pick, mason's hammer, then empty hands |
| Click, or V | strike toward the pointer. You stand where you are until the blow has landed |
| Hold the right mouse button, or Ctrl | raise the shield, if you have one. You walk slowly behind it and cannot run |
| Walk backwards or aside | get out of the way of a club |

What you hold decides how you fight. There is no fighting class, no healer and no tank: every one of these brings some offence, some defence or some use to others, and all the numbers are in one table (`Combat` in `Fray.cs`).

| In hand | Reach | Takes from a troll's 100 | A blow takes | What it brings |
| --- | --- | --- | --- | --- |
| Spear | 3.3 m | 20 | 0.7 s | Reach. A club reaches 2.7 m, so a spear strikes a troll that cannot yet strike you |
| Sword and shield | 2.4 m | 17 | 0.55 s | The shield. Raised and turned toward the blow, it lets 9 of a club's 34 through |
| Maul | 2.6 m | 34 | 1.15 s | It lays a troll on its back for two seconds, for anyone to strike, and stops a club that is already swinging |
| Felling axe | 2.3 m | 27 | 0.85 s | A heavy cut |
| Pick | 2.3 m | 31 | 1.05 s | The heaviest blow of the working tools, and the slowest |
| Mason's hammer | 2.1 m | 13 | 0.5 s | Quick, and it stops a club in mid-swing |

A troll warrior that sees you within nine metres leaves its place and comes for you, and no more than three come at once. It walks up, swings, and rests for a moment before the next. Its blow is aimed when the swing starts and lands a little under half a second later, on whoever is still within 2.7 m in front of it. So you stay alive by the things the concept doc names: reach, timing, what is in your hand, the ground and knowing when to leave. Step back as the club comes up and it hits the air. A blow that lands takes 34 of your 100, spoils your own blow if it was on its way, and leaves you winded for a moment. Walls stop a troll, its club and your own blow alike, and up a stair you are out of their reach and they are out of yours. So a house or a stair is a place to get your breath, not a place to kill from, and a troll that cannot get at you for four seconds gives up and goes back to its line. An open door stops nobody. It also gives up if you get more than 18 m away, and it never goes further than 34 m from its place. A troll that went back hurt is still hurt when it comes again.

Nothing mends you during a fight. Wounds last: after two quiet hours you mend 3 an hour, so a bad beating takes more than a day to get over. Below 40 you limp and cannot run. The pack panel shows your health and what is in your hand. Nothing is ever drawn over anyone's head, so a troll's hurt shows only in how it stoops.

A troll you fell is dead in the simulation too: its band is one fewer when the fight for the town is worked out, the last troll of a band takes the band with it, and the town pays you 300 coins from its treasury for each. If you are struck down the screen goes dark and you wake on the market square with 20 health and everything you carried.

The same goes anywhere there are troll warriors: at a bridge they hold, on the road as they march, and in their camp. A held bridge can be cleared by hand, one troll at a time.

## Buildings

Every house, shop and inn is put together from the art kit in `godot/kit`: walls, floors, posts, beams, doors, stairs and roof slopes on a grid of 2 m cells and 3 m storeys. `kit.json` lists the pieces and the plans as lists of pieces in the order they are built. The town uses fifteen of the plans: the cottage, the cottage with a porch and the house with a lean-to toward the edge; the shop near the market; and among the houses the small, long, brick, shuttered and tall ones, one with a hipped roof, an L and a T with a wing toward the street, a hall with a hipped wing, one with a turret and one with stairs up the outside. Inns stand round the market.

A plan with a wing is not a rectangle, so the game reads each plan's outline from its floor pieces (`Measure` in `Kit.cs`). That outline decides where indoors is. On its plot such a house is set back by the depth of its wing, up to 4 m, so the wing stands on the building line and the main part behind a small yard; a house with something on one side, such as a turret or outside stairs, is moved so the whole of it is in the middle of the plot. The pieces are straight. A shader bends each building as a whole from its own seed, so no two lean the same way and the pieces still meet. Close to the camera a house is all of its pieces. Further off than 260 m it is a stand-in of a few dozen triangles with the same outline. A house being built shows the pieces the builders have put up so far.

The people and trolls are art files too: a body, a head, two arms and two legs each, with no skeleton. There are two sets. `godot/figures_v2` holds the round figures, one for each trade, of about 700 triangles each. They are drawn within 130 m of the camera, and for at most about 1,400 people at once. `godot/figures` holds the first, plainer figures of about 200 triangles, which stand in for everyone further off. `Figures.cs` bakes each figure into one mesh in which every corner knows its part.

The movements are in `godot/figures_v2/animations.json`, as the art thread wrote them: eight poses to a movement, each a turn of the body, head, arms and legs about their joints. `Figures.cs` lays them out in a small texture, a column for each joint and a row for each moment, with a smooth curve through the poses. `figure.gdshader` reads it on the graphics card, so each person costs eight numbers a frame whatever they are doing, and one movement fades into the next. Both sets of figures move by the same poses.

To take a newer kit or newer figures from the art folder, run `tools/sync_kit.sh <path to assets/v1/kit>`, `tools/sync_figures.sh <path to assets/v1/figures>` or `tools/sync_figures.sh <path to assets/v1/figures_v2>` and then open the project in Godot once, or run `godot --headless --path godot --import`.

## Run it from the code

You need [Godot 4.7.2 .NET](https://godotengine.org/download) and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

On Windows, double-click `open-in-godot.cmd`. It opens the project in the Godot editor it finds in a `tools` folder beside this one (`..\tools\Godot_v4.7.2-stable_mono_win64`), and if there is a .NET SDK in `..\tools\dotnet` it uses that one, for that window only. Nothing else on the PC is changed. The first time, Godot spends a minute or two reading the art, and the first build fetches a few packages from nuget.org. Then press F5 to play. `open-in-godot.cmd --check` only says what it found.

Anywhere else, open the `godot` folder in Godot and press F5, or from a terminal:

    cd godot
    dotnet build
    godot --path .
    godot --path . -- --seed 2            another world; the same seed always gives the same world
    godot --path . -- --selftest          presses every control, reports, and exits with 0 if all is well
    godot --path . -- --shots shots       saves 74 screenshots of set moments into a folder (add --only world, town, walk, build, work, people, siege or landmarks for one group)

The simulation alone, with no graphics, from this folder:

    dotnet run -c Release --project src/LivingWorld.Run -- run 360       three years, a line every ten days
    dotnet run -c Release --project src/LivingWorld.Run -- follow 30     three days in one family's life, from day 30
    dotnet run -c Release --project src/LivingWorld.Run -- report 480 3  three worlds, each with and without trolls
    dotnet run -c Release --project src/LivingWorld.Run -- crowd 60      how many people a player would see, by hour
    dotnet test -c Release                                               the checks

A year is 120 days: four seasons of 30.

## Where things are

| File | What it holds |
| --- | --- |
| `src/LivingWorld.Sim/World.cs` | The hourly step, a person's day, memory |
| `src/LivingWorld.Sim/Economy.cs` | Stalls, prices, work, carters, choosing a trade |
| `src/LivingWorld.Sim/Town.cs` | Food, families, building, health, the town's purse |
| `src/LivingWorld.Sim/Trolls.cs` | The clan's director, marches, fights, the town's response |
| `src/LivingWorld.Sim/TownPlan.cs` | Streets, house plots, gates, and routes along them |
| `src/LivingWorld.Sim/Map.cs` | Where everyone is, in metres, at any moment |
| `src/LivingWorld.Sim/Frames.cs` | Turns each simulated hour into paths a view can play back smoothly |
| `godot/Main.cs` | Works out each hour of the simulation on another thread, just before it is needed, and plays it back; keys and mouse; the self-test |
| `src/LivingWorld.Sim/Wonk.cs` | The rule that makes a building crooked, shared with the kit shader |
| `godot/Kit.cs` | Reads the building kit: pieces, plans, materials |
| `godot/Houses.cs` | The town's houses from the kit: full pieces near the camera, stand-ins far away, building sites piece by piece |
| `godot/kit.gdshader` | Stands each piece in its place and bends the whole building |
| `godot/Scenery.cs` | The wall, bridges, market, mine, camp and trees, built in code |
| `godot/Player.cs` | The player on foot: a body that walls stop, and feet that find floors and stairs |
| `src/LivingWorld.Sim/Building.cs` | Building by hand: the pieces to choose from, how each jumps to the grid, what may stand where, saving |
| `godot/Built.cs` | Draws what is built by hand, makes it solid, and shows the piece in the builder's hand |
| `src/LivingWorld.Sim/Trades.cs` | Work and trade: what a pack holds, what trees and rocks give and when they come back, practice and levels, selling to and buying from a stallholder |
| `godot/Gather.cs` | Every tree and rock as a thing that can be worked: felling, stumps, shrinking rocks, and trunks that stop the walker |
| `godot/MainLabour.cs` | The F key: what is in reach, the strokes of the work, the two yards, the stall, paying for building pieces, saving the pack |
| `src/LivingWorld.Sim/Fray.cs` | A fight between one person and the trolls who come at them: what each thing to fight with does, how a troll closes, swings and gives up, wounds and mending, and the bounty for a troll |
| `godot/MainFray.cs` | The fight on screen: taking up arms, striking, the shield, which trolls come, where the fallen lie, being struck down and coming round |
| `godot/Figures.cs`, `godot/figure.gdshader` | The art thread's people and trolls, and the movements they are given |
| `godot/Crowd.cs` | Every person and troll in sight, drawn in a batch for each kind of body: who wears what, what each is seen doing, and who is drawn round or plain |
| `godot/Rig.cs` | Camera, sun and moon, rain and fog |
| `godot/Hud.cs` | The panels round the edge of the screen |
| `open-in-godot.cmd` | Opens the project in the Godot editor on Windows, with the editor and .NET SDK kept in a `tools` folder beside this one |
| `godot/ground.gdshader` | The whole land painted from position: moor, forest, fields, streets, roads, river |

## Landmarks and ladders

The town has its own buildings as well as its houses, all from the kit's plans and all listed in `TownPlan.Landmarks` in the simulation library: a market hall on posts in the square, a chapel facing the square with a graveyard beside it, a watchtower inside each of the twelve gates and one at each bridge, a waystation on each bridge road, three windmills and fourteen barns among the farms. Nobody is sent to stand where one is, and nothing can be built by hand on the town's ground round one. The view draws them like finished houses, so they are walked into the same way.

A ladder is climbed by walking into it the way it leans, or by clicking on its foot. At the top the player steps off beside the hatch. Walking at the hatch, or clicking on it, goes down again, and leaning on the keys the other way turns round half way. The watchtowers, the windmills, the chapel tower and the turret house have ladders storey by storey, and the watchtower has a balcony round its top. A ladder built by hand works when there is a floor with a hatch over it: the second of the two to go in lines itself up with the first. Where the feet go on a ladder comes from the art thread's list of use spots in `kit.json` (`use_spots`: also where people would sit, sleep and work, which nothing uses yet).

The sails of a windmill go round, and so will a water wheel (`Spins` in `Kit.cs`, and the kit shader).

## Choices that are easy to change

- Where each landmark stands, which way it faces and how much ground it keeps clear are the numbers in `Mark` in `TownPlan.cs`. The chapel takes the place of the two inns nearest it. The graveyard is twelve graves in three rows (`Graves` in `MainLabour.cs`).
- Climbing speed is 1.7 m a second (`ClimbSpeed` in `Player.cs`). How near a ladder's foot or hatch the feet must come is `LadderReach` there.
- Buildings get no more crooked above two storeys, so towers lean less than they did (`h` in `Wonk.cs` and in `kit.gdshader`, which must say the same).
- Furniture that a plan puts within a metre inside a door is left out, so nobody is shut in (`InDoorway` in `Kit.cs`).

- Buildings are drawn at their true size, so a door is 2 m high. House plots were narrowed from 15 m to 9 m to suit (`PlotWidth`, `StreetGap` and `HouseSetback` in `TownPlan.cs`). The wall still stands 780 m out, which leaves common land between the last street and the stones.
- Which plan stands on which plot is `PlanOf` in `Houses.cs`: shops and slate-roofed houses near the market, cottages toward the edge. The share of each plan is in the two lists in `_Ready` just above it: of every hundred houses, ten are L-shaped, six T-shaped, nine hipped, five have a turret.
- A house with a wing is set back at most 4 m (`MostSetBack` in `Kit.cs`). Set it to 0 and wings reach toward the street instead.
- What each new piece costs is my guess in proportion to the old ones: a diagonal wall as much as a straight one, a hip or valley as much as a slope, outside stairs 14 planks, a balcony 6.
- When several pieces share a spot, right click takes the wall first and then whatever went up last (`Near` in `Building.cs`).
- The town starts with about one household in sixty still building its house and with no empty houses, so there is always building to watch (`HomesUnderWay` in `Town.cs`).
- Houses are drawn in full within 260 m of the camera and up to 3.2 million triangles (`DetailDistance` and `TriangleBudget` in `Houses.cs`).

- On foot the player walks at 4.2 m/s and runs at 7.5 (`WalkSpeed` and `RunSpeed` in `Player.cs`), climbs anything up to 0.6 m without help, and is solid only from knee to shoulder, so low things are stepped onto and the head can pass through a low beam.
- Stairs never block the way: you can step onto a flight from the side where it is low and walk under it where it is high.
- Houses within 20 m of the player are solid (`SolidWithin` in `Houses.cs`). Indoors the walls are cut 1.3 m above your floor (`CutAbove`).
- Building by hand uses one grid for the whole world, lined up with north, not with the nearest street. Pieces within 10 m of each other join into one lot, which leans as one building (`Lot.Reach` in `Building.cs`); anything further off starts its own.
- A builder reaches 14 m (`ArmsReach` in `Built.cs`). The town keeps its houses and the next 150 plots it will build on (`PlotsKeptFree`). Building goes up to the fourth floor (`TopFloor`).
- Nothing checks that a piece is held up, so a floor can hang in the air, and taking down a lower roof slope leaves the ones above it where they were.
- Reach is measured along the ground, so an upper floor can be built from the street below it.
- Work and trade, all in `Labour` in `Trades.cs` unless said otherwise: one key does whatever is nearest; one press keeps the work going until it is done or you walk off; tools never wear out and you always have them; the pack holds 400 kg (`CarryLimit`); a newcomer starts with 30 planks and 10 blocks; a tree gives 2 to 6 logs by its size and grows back in 8 days; a rock rests 6 days; one load of stone in three has ore; a log makes 2 planks and a stone 1 block; each level is an eighth quicker and takes 40, 160, 360 practice and so on.
- A stall pays 80% of the stallholder's own price and takes planks by the pair at a fifth more than a log (`StallPaysShare` and `SawnPremium`). Nobody buys rough stone or blocks yet: they are for building. The market never closes to the player.
- Building costs materials unless Build for free is on. Each piece's price in planks and blocks is in the parts list in `Building.cs`.
- Stepping down with Tab puts you where the view from above was looking if that is more than 60 m from where you last stood. This stands in for travel while there is one small map: the real game has no fast travel.
- The pack, coins, practice and the free-building switch are kept in `settler.json` beside `built.json`. Delete it to start as a newcomer.
- What is built is kept in `built.json` in the game's own data folder. Delete that file to start with clear ground.
- Who wears what is `DressOf` in `Crowd.cs`, and what each trade is seen doing at work is `WorkOf` beside it. The player wears the art's courier dress, which nobody in town has, so you can find yourself in a crowd (`Player.cs`).
- A stride covers 1.9 m walking and 2.9 m running for a grown person (`WalkStride` and `RunStride` in `Crowd.cs`), and legs make at most 2.2 turns a second walking and 2.8 running. Faster than that, at the quicker paces, people slide: that is time hurrying, not them.
- Stepping down into the town sets the pace to real pace (`Walk` in `Main.cs`).
- Round figures are drawn within 130 m and for at most about 1,400 people (`RoundWithin` and `RoundAtMost` in `Crowd.cs`).
- Fighting, all in `Combat` in `Fray.cs`: every number in the table above; a troll has 100 health, hits for 34, reaches 2.7 m and walks at 2.6 m/s, which is slower than you; three come at once from within 9 m; a wounded player mends 3 an hour after two quiet hours and limps below 40.
- All six things to fight with are yours from the start and never break, like the working tools. The real game would have you make, buy and carry them.
- Being struck down costs nothing but the walk back and the wound: you wake on the market square with 20 health and your whole pack. What a dead player drops is one of the concept doc's open decisions, so the prototype takes nothing.
- The town pays 300 coins for a troll (`TrollBounty` in `Fray.cs`), out of its treasury and only while it has the coins. This stands in for the concept doc's rewards for defenders and its contracts to clear a bridge.
- A warband strikes two hours after it comes in sight (`FormsUpHours` in `Trolls.cs`). The clan still times its marches so that the strike lands between three in the afternoon and nine at night, counting those hours.
- When a warband forms up the pace drops to Fast (`Heed` in `MainFray.cs`).

## Known simplifications

- The land is flat. People keep to streets, gates, roads and bridges, but nothing steers round anything else.
- The wall, its gates, the bridges, market stalls, mine and troll camp are still whole shapes made in code. Houses, shops, inns and the landmarks come from the kit. The kit also has a stone gatehouse, wall pieces and workshops for nine trades, which load but stand nowhere yet.
- Only the player climbs ladders. The townsfolk and the guards stay on the ground, so the watchtowers are empty.
- From far off a windmill is its stand-in, whose sails stand still. They turn once the mill is near enough to be drawn in full.
- The sawmill, the smithy, the workshops and the kit's ready layouts for the troll camp and a harbour load but stand nowhere yet. Nobody sits, sleeps or works at the furniture.
- A gate in a fence is always open to walk through and does not swing. A hedge, a washing line and a hitching rail stop you like a fence.
- A hip, a valley and a low pitch do not check that the pieces round them suit: a roof can be put together wrongly, and it is for the builder to see that it meets.
- A hand-built chimney stands in the middle of its cell, not to one side as in the town's houses.
- The town grows its own food but needs timber from the north woods and ore from the eastern hills, so a held bridge stops that trade.
- The outside world is one purse of coins that carters trade with.
- The fight between a warband and the town is still settled as groups when the forming-up is over, then acted out. Only the player's own fight is blow by blow. The two meet in one place: a troll the player has felled is missing from its band when the groups are counted.
- Only the nearest three troll warriors break ranks for the player. The rest of the line stands and watches, and the townsfolk in the line do not help the player or get helped.
- A troll the player is fighting that the town's side kills in the same hour falls where it stands, and pays nothing.
- A troll walks straight at the player. A wall stops it, and it does not look for the door. Where the door is on its way it walks through, though it is twice the door's height, and a troll is stopped only by what stands at chest height: it walks through a fence or a bench.
- The player's blows hurt trolls only. Townsfolk cannot be struck, though the real game has fighting between players everywhere.
- The medical profession has no part yet. The concept doc gives it the mending after a fight.
- Trolls live, work and fight as individuals but have no families or moods yet.
- It always rains.
- The player is a visitor: the simulated people do not see, avoid or talk to them yet, and the player walks through them.
- Doors stand ajar and do not swing.
- The townsfolk do not know about hand-built things yet: they walk through them, and the town's builders could one day reach a plot the player has built on.
- A hand-built building has no far-away stand-in: it is drawn in full at any distance.
- Indoors, walls drawn waist high still stop you at full height, and an open door leaf is not solid.
- Once you have started on a rock you keep at it from where you stand, even as it shrinks away from the pick.
- Only the player gathers by hand. The simulated woodcutters and miners still make their goods as numbers, and do not fell the trees you see.
- Only troll warriors go for the player. Trolls who are not warriors ignore them, and the woods themselves are safe to work while the north bridge is held: the danger is at the bridge, on the way home with the timber.
- Felled trees and worked rocks are remembered only until the game is closed.
- Healers, merchants and guards stand at their work.
- Tools are always in the hand: a farmer brings the fork to market. Far off, children are grown figures made small. The oxen and carts on the road are still shapes made in code, though the art thread has an ox, a horse and their movements ready.
- Where each of the townsfolk is in a stride, a fall or a blow is worked out from the hour, not remembered for each of them. So when the pace of time is changed, some jump to another moment of their movement for an instant.
- A sale, or a troll felled, acts on the simulation as it stands, which is the end of the hour on screen. The next hour is worked out only in the last second and a half of the one being shown, so what the player does in an hour counts in the next. A troll felled in that last second and a half is counted from the hour after.
- The Pause button stops the world and, in the middle of a fight, the player too. Otherwise the player can still walk about while time stands still, to look round.
- One player and no server. What is built by hand and what the player carries are saved; the town starts again on day 1 each time.

## Elbows and knees

People and trolls near the camera are the art thread's third set of figures (`godot/figures_v3`): forearms hang from
the arms and shins from the legs, and every movement bends them. The figure shader turns a forearm or shin about
its elbow or knee first and then with the limb above it. The set before, with straight limbs, is still there:
start the game with `-- --straight-limbs`, or double-click `Straight limbs.cmd` beside the game.
