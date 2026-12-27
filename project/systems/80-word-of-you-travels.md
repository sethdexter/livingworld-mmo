# 80: word of you travels

**What was missing.** Since 78 a village counts on a played person's promise to march by how they kept it there. But only the village that called the march knew. Break your word at Hazellaw, walk an hour to Marley, and your word was as good as new. (Listed under 78: "news of a broken word does not travel".)

**Measured first.** Who goes between villages at all? Carters only drive between the market villages (seed 1: four of eleven villages, 53 households on the road in 16 months, none from the other seven villages). The other villages reach the world on foot: a household walks in to its market about once a week. With carters alone, 6 in 10 broken words never left their village in over a year.

**The change. No chance in it.**
- `RealmMuster.cs` `Settles`: everybody who walked out saw who came and who did not, and tells it at home. A kept or broken word is remembered in the village that called and in every village somebody in the party came from.
- New `WordWith` (`RealmMuster.cs`), called where a household walks in to market (`RealmMarket.cs`) and where a carter arrives at the far market or comes home (`RealmTravel.cs`): what their village knows of people's word is told at the other end, and what is known there comes back with them. Whether they tell it on that journey goes by how much they like to talk (`Nature.Sociable` is the share of their journeys on which they do).
- The village that hears it knows as much as the one it came from, kept and broken. Told many times, it counts once.
- `godot/MainMuster.cs`: the page now says "Marley knows that you said you would be there and stayed away once" (was "remembers", which is wrong for hearsay).

**What it does.** Four lands at year eight, a broken word set at every village in turn: after 10 days it is known in 2 to 8 of the other 6 to 10 villages, after 30 days in more than half everywhere, within two months in all of them. Before: nowhere, ever.

**Lands with nobody playing do not change** (seeds 1 and 4 identical to 79's references): only played people give their word.

**Tests.** `Marches.TakingOnesWordBackOnceTheOthersAreOnTheRoadIsBreakingIt` goes on: the villages the marchers came from know it the same day, within 60 days it is known further off, and 30 days later no village counts it twice. Fails without the change, passes with it (25 s). The 14 tests on marches, camps and raids pass, and the 33 tests of online play on shared dealings and fights. The whole suite was not run, since lands with nobody playing are the same.

**Play-through.** `--away-only`, seed 2: the player stays behind at Hazellaw once 75 are on the road. A day later Marley, 4.5 km off, has heard of it and counts their word for 50%. 8 of 10 villages know, 7 of them because their own people marched.

![Heard of in another village](80-shots/06-heard-of-in-another-village.png)

**For the online thread.** No new public names. `src/LivingWorld.Net/DealingsCraft.cs` line 136 has its own copy of the sentence with "remembers"; "knows" fits hearsay better. `Realm.WordKept/WordBroken/WordCounts(place, who)` now answer for villages the person has never been to.

**Still open (in BUGS.md).**
- News of a wrong (theft, killing) still travels only with carters, out to the far market and never home, so it never reaches or leaves a village without carters. The same two lines would carry it; left alone because the law rules are not confirmed.
- A village never forgets. Nothing fades with the years.
- A good name travels as fast as a bad one. People do not tell bad news sooner.
- Whether a talkative household tells it goes by the day and the household, not by whom it is about or whether they know them.
