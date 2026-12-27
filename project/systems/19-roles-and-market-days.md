# 19: roles, market days and job pay from needs

Apply on 8cfad57 (`git am`).

## What it does
- **Work for others** (`Realm/RealmHire.cs`). Each morning a family with coin and more to do than hands offers a day's work: ploughing or reaping strips that would not be done in time, firewood, sitting with the sick, or helping in a workshop that people ask more of than it can make. Whoever wants least for their day, set against how well they do it and how often they have done it, takes it if it beats what their own day is worth. Helpers learn the trade they help in, and may take it up later.
- Nobody is given a role. Somebody asked often enough is known for it: "ploughman", "harvest hand", "wood carrier", "nurse", "builder's hand", "fisher's hand". Somebody who does better by the day than at their own trade drops the trade.
- **Market days** (`GoesToMarket`, `MarketDay`). The fixed 7-day and 4-day rules are gone. Families outside the market walk in when they run short, or have waited, sooner on a weekday when others tend to come. `Market.Crowd[7]` holds how many come on each weekday.
- **Your job pay** (`Board`): what the goods cost, the time to fetch them at what the readiest person there asks, and more the worse it is for the family to go without. Nursing, letters likewise.

## Faults mended
- When a trader stopped part of the way along a road and then walked to an inn in the same hour, the walk drawn went on down the whole road. Now joined from the parts really walked (`RealmFrames.Part`). 0 of 70,331 walks over 8 lands end in the wrong place; before, 59.
- `godot/MainFolk.cs`: the "a guard comes after them" check now watches the whole chase.

## For the screen
Nothing you must change. New if wanted: `Soul.For` (family they work for today, or -1), `Realm.Byname(soul)`, `Realm.MarketDay(market)`, `Realm.HiredFor`. `Describe` already shows the byname, and the diary says who they work for.

## Still fixed by hand
Seven-day week; how much each chore counts; people expect a market on the busiest weekday (each place finds its own). Many places settle on two busy days a week, not one.

## Checked
All 168 older and land tests and the 3 in `WhatPeopleNeed` pass; godot builds with 0 errors; the play-through passes, but no guard met the player in it, so the mended chase check did not run. 9 years on 3 seeds: 341, 287 and 300 people, hunger 0.01, no coin made or lost; 7 people starved in the third over its ninth year.
