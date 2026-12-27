# 82: news of a wrong goes where people go

**Not confirmed by odyssues**, like the law rules it rests on (fines, who knows a face). It is twelve lines and comes out by putting two lines back.

**What was wrong.** A village that is told who robbed or killed knows them by face. That news was meant to travel, but it went only with carters, only out to the far market and never home with them, and carters drive only between market villages. Measured in three lands at year eight, a robbery by a stranger at every village in turn:

| | known in other villages after 10 days | after a month | after 8 months | never leaves its village |
|---|---|---|---|---|
| before | 0.2 to 0.5 of 10 | 0.5 to 0.8 | 0.9 to 1.1 | 7 to 9 of 11 |
| with 82 | 2.6 to 4.8 | 4.2 to 8.2 | 5.7 to 9.1 | 0 to 2 of 11 |

Before, a wrong done in a village that has no market of its own was heard of nowhere else, ever. So a robber only had to walk to the next village, and the price on a head (81) was known in one place.

**The rule. No new numbers.** News of a wrong goes with the same people who carry word of a kept or broken promise since 80: a carter takes it to the far market and brings it home, and a household that walks in to market tells what its village knows and takes home what the market knows. As before, of any one wrong a quarter of them have something to say, more of them the graver it is (`Justice.Weighs`), and which households those are is fixed by the household and the day it was done, with no dice. They tell the name where their village knows a name and the clothes where it only knows those. What is settled is told no further.

**Where.** `RealmPlayer.cs`: the old line in the daily round is gone, new `WrongsWith(Family, from, to)`. `RealmMuster.cs`: `WordWith` calls it first, so it runs wherever word of a promise already travels (the market line in `RealmMarket.cs` and the two carter lines in `RealmTravel.cs` from 80).

**Lands with nobody playing do not change**: seeds 1 and 4 are line for line the same as before. Wrongs are only ever done by or to played people. The whole suite was not run.

**Tests.** New `Complaint.NewsOfAWrongGoesToMarketAndHomeAgainWithThoseWhoWalkThere`: a killing told in a village without a market is known at its market within 40 days, one told at the market is known in the village, and once the fine is paid no village holds it. Without the change it fails ("Netherfield has not heard what was done at its market in Langcrag"). With it the 15 tests on complaints, bounties, law and disguise pass.

**Play-through.** `--bounty-only` goes on (seed 2, script `/home/user/bountyshots.sh`, 3 minutes): after the robber is handed over at Marley, a second stranger kills by the same well. A day later Stanlaw, 4.1 km off, is looking for them too, and the page at its well says so.

![Looked for in another village](82-shots/05-looked-for-in-another-village.png)

**For the online thread.** No new public names. `FineOn`, `PriceOn`, `WantedIn` and `LookedFor` now answer for more villages, sooner.

**Still open (in BUGS.md).**
- One or two wrongs in ten still never leave: in a small village it can happen that none of the few households that walk to market has anything to say of that wrong.
- The page shows a price in a village that has only heard of the deed, and whoever is brought in there pays the fine there. Nothing of it goes back to the village where it was done unless the one harmed is paid first (they are).
- News travels at the pace of market days, about a week. A robber on a horse is ahead of it.
