# System 5: wear and mending

Patch `05-wear.patch`, on top of 9a1a3e4. New: `Wear.cs`, `WearTests.cs`. Hooks in `Economy.cs`, `Town.cs`, `Errands.cs`, `HireBoard.cs`, `Model.cs`, `Trades.cs`, `Professions.cs`, `Fray.cs`, and the list of pack names in `godot/Hud.cs`. Every number is at the top of `Wear.cs` in `Upkeep`.

## What happens by itself

- A townsperson's tool lasts 45 days of work. When it is worn out they have it mended or buy a new one, whichever costs less for each day of use. Each mending lasts half as long as the last.
- Smiths charge what their time is worth. Mending takes time from making tools.
- Clothes wear by the day, faster outdoors and in winter. A household sews at home if somebody has the day free, uses cloth if it has some, and otherwise puts a paper on the hire board. That is the first work for the profession Textiles and leather. Rags make illness likelier in the cold months.
- In two 360-day worlds with trolls, about 76% of worn tools were mended rather than replaced, against about 71% without. About 2% of people were in rags with trolls and 1% without.

## Changed in system 1

- Going rates used to climb to their ceiling and stay there. A household now pays no more than the hours are worth to it, and people looking for work look at one kind of job and then another. In the same worlds, letters paid about 1.7 times the starting rate without trolls and 1.1 with them, and carrying about 2.2 and 0.2. The range is now 0.15 to 3. Firewood and new tools still sit near the top: few idle people can find the goods to bring.
- A family that has moved into an empty house no longer pays to finish its old plot.

## What the screen calls

- `settler.Stroke(gear)` for each stroke of the axe, pick or hammer at work. True on the stroke that dulls it. Blows in a fight count themselves, and clothes wear by the day.
- `settler.Keenness(gear)`: multiply the pace of work by it (1, down to 0.6). A fight already uses it.
- `settler.Condition(gear)`, `Best(gear)`, `InRags`.
- `settler.PatchUp(gear)`: by hand, anywhere, free, up to 45 of 100. `settler.Renew(gear)`: uses a tool from the pack, or cloth for clothes.
- `world.HaveMended(settler, smith, gear, point, hourPart)` and `world.MendingFee(smith)`; `world.MendAtForge(settler, gear, point)`, which takes one ore.
- `RecordGear()` and `Restore(GearRecord)` for the save file.

Worn things never break or stop working. Carts and vehicles do not wear yet.
