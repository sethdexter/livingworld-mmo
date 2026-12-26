using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Going out against trolls: who puts coin up, who comes, and what becomes of it.</summary>
public class Marches
{
    static Realm Grown(int seed, int years) { var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(years * World.DaysPerYear); return r; }
    static (Settlement S, int Clan)? Near(Realm r) { foreach (var s in r.Places.Where(p => p.Living).OrderByDescending(p => p.People)) if (r.Threats(s.Id).Where(t => !t.Road && t.Trolls is > 2 and < 40).ToList() is { Count: > 0 } all) return (s, all[0].Clan); return null; }

    [Fact]
    public void PeopleComeWhenThePurseIsWhatTheyAskAndNotBefore()
    {
        int tried = 0, marched = 0;
        for (int seed = 1; seed <= 12 && (tried < 2 || marched == 0); seed++)
        {
            // Any village with a camp in reach where nobody musters yet, and where enough people hear of it that a purse could bring them out.
            var r = Grown(seed, 8); var who = r.Settle(3_000_000); Muster? m = null; (Settlement S, int Clan) n = default;
            foreach (var s in r.Places.Where(p => p.Living).OrderByDescending(p => p.People))
            {
                if (m != null || r.Musters.Any(o => o.Place == s.Id)) continue;
                foreach (var t in r.Threats(s.Id).Where(t => !t.Road && t.Trolls is > 2 and < 40)) { var call = r.CallOut(who, s.Centre, t.Clan, false, 0); if (call != null && call.Asks > 0 && call.Willing < call.Wants) { m = call; n = (s, t.Clan); break; } }
            }
            if (m == null) continue; tried++; Assert.True(m.Willing < m.Wants);
            long asks = m.Asks; Assert.Same(m, r.CallOut(who, n.S.Centre, n.Clan, false, asks)); Assert.Equal(3_000_000 - asks, who.Coins); Assert.Equal(r.CoinsBrought, r.CountCoins()); Assert.True(r.TakeBack(who, m)); Assert.Equal(3_000_000, who.Coins); Assert.DoesNotContain(m, r.Musters);
            m = r.CallOut(who, n.S.Centre, n.Clan, false, asks + 500)!; int won = r.MarchesWon + r.MarchesLost; for (int d = 0; d < 12 && r.Musters.Contains(m); d++) r.StepDay();
            // It is over within twelve days one way or another: won, lost, the camp gone, or called off because nobody was at the camp to meet.
            // Or it waits, with the coin still lying there, because no troll at that camp is fit to fight any more: a clan grown past what its valley feeds starves, and there is nobody to march on.
            bool nobodyFit = r.Threats(n.S.Id).Where(t => !t.Road && t.Clan == n.Clan).All(t => t.Trolls == 0);
            Assert.True(r.MarchesWon + r.MarchesLost > won || !r.Clans[n.Clan].Living || !r.Musters.Contains(m) || nobodyFit && m.Party.Count == 0 && m.Purse == asks + 500); Assert.Equal(r.CoinsBrought, r.CountCoins());
            if (r.MarchesWon + r.MarchesLost > won) marched++;
        }
        Assert.True(tried > 0); Assert.True(marched > 0, "no purse brought a march out");
    }

    [Fact]
    public void WhoeverIsThereHasTheirShareAndWhoeverIsNotHasNone()
    {
        for (int seed = 1; seed <= 12; seed++)
        {
            var frames = new RealmFrames(new Realm(new RealmOptions { Seed = seed })); var r = frames.Realm; frames.Skip(24 * 8 * World.DaysPerYear); var here = r.Settle(3_000_000); var away = r.Settle(0);
            // Any village with a camp in reach where nobody musters yet and enough people hear of it, the weakest camp first. A camp with nothing in its hoard leaves nothing to share.
            Muster? m = null; (Settlement S, int Clan) n = default;
            foreach (var c in (from s in r.Places.Where(p => p.Living) from t in r.Threats(s.Id) where !t.Road && t.Trolls is > 2 and < 40 && r.Clans[t.Clan].Coins > 0 orderby t.Trolls, s.People descending select (S: s, t.Clan)).ToList())
            {
                if (r.Musters.Any(o => o.Place == c.S.Id)) continue; var call = r.CallOut(here, c.S.Centre, c.Clan, false, 0); if (call != null && call.Asks >= 0) { m = call; n = c; break; }
            }
            if (m == null) continue; r.CallOut(here, n.S.Centre, n.Clan, false, m.Asks + 5000); r.GoAlong(here, m, true); r.GoAlong(away, m, true); long had = here.Coins; int won = r.MarchesWon; bool seen = false; r.Stands(here, r.Clans[n.Clan].Camp); r.Stands(away, new(0, 0));
            for (int h = 0; h < 24 * 8 && r.Musters.Contains(m); h++) { var f = frames.Next(); seen |= f.Fights.Any(x => x.Clan == n.Clan); }
            if (r.MarchesWon == won || r.Musters.Contains(m)) continue; Assert.True(seen, "nobody saw the fight"); Assert.True(here.Coins > had); Assert.Equal(0, away.Coins); Assert.Equal(r.CoinsBrought, r.CountCoins()); return;
        }
        Assert.Fail("no march was won");
    }

    [Fact]
    public void SomeMarchesAreLostAndTownsPayForSome()
    {
        int won = 0, lost = 0, paid = 0; Parallel.For(1, 5, seed => { var r = new Realm(new RealmOptions { Seed = seed }); int p = 0; for (int d = 0; d < 18 * World.DaysPerYear; d++) { r.StepDay(); foreach (var m in r.Musters) if (m.Out == r.Day && m.Purse > 0) p++; } Assert.Equal(r.CoinsBrought, r.CountCoins()); Interlocked.Add(ref won, r.MarchesWon); Interlocked.Add(ref lost, r.MarchesLost); Interlocked.Add(ref paid, p); });
        Assert.True(won > lost && paid > 0, $"{won} won, {lost} lost, {paid} for coin");
    }

    /// People set out only when they reckon themselves strong enough, so of their own marches about one in a hundred is lost: too few to look for in four lands.
    /// Here sixty strangers say they will come and stay away. The village counts on them and sends few of its own. At the camp those few see that nobody has come, and go home without a blow struck.
    [Fact]
    public void AMarchThatThoseWhoSaidTheyWouldComeStayAwayFromTurnsBackWithoutABlowAndTheCallStandsWithoutThem()
    {
        for (int seed = 1; seed <= 6; seed++)
        {
            var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(8 * World.DaysPerYear); var frames = new RealmFrames(r); var here = r.Settle(3_000_000); var friends = Enumerable.Range(0, 60).Select(_ => r.Settle(0)).ToList();
            foreach (var c in (from s in r.Places.Where(p => p.Living) from t in r.Threats(s.Id) where !t.Road && t.Trolls > 4 orderby t.Trolls descending, s.Id select (S: s, t.Clan)).ToList())
            {
                if (r.Musters.Any(o => o.Place == c.S.Id) || r.CallOut(here, c.S.Centre, c.Clan, false, 0) is not { } m) continue;
                foreach (var f in friends) { r.GoAlong(f, m, true); r.Stands(f, new(0, 0)); } r.Stands(here, new(0, 0)); long purse = Math.Max(0, m.Asks) + 2000; r.CallOut(here, c.S.Centre, c.Clan, false, purse);
                long had = here.Coins; int turned = r.MarchesTurnedBack; var party = new List<int>(); bool fought = false;
                // A blow at the camp, that is: trolls may come to the home village of one of them the day before, and that is another fight.
                bool AtTheCamp(Fight x) => x.Place == m.Place && x.Clan == c.Clan && Map.Distance(x.At, r.Clans[c.Clan].Camp) < 400 && x.Defenders.Intersect(party).Any();
                for (int h = 0; h < 24 * 6 && r.MarchesTurnedBack == turned && r.Musters.Contains(m); h++) { var f = frames.Next(); if (m.Party.Count > 0) party = m.Party.ToList(); fought |= f.Fights.Any(AtTheCamp); }
                if (party.Count == 0) continue;
                for (int h = 0; h < 24 && frames.Next() is var f; h++) fought |= f.Fights.Any(AtTheCamp);
                Assert.Equal(turned + 1, r.MarchesTurnedBack); Assert.False(fought, "they were shown fighting"); Assert.All(party, i => Assert.True(r.Souls[i].Alive)); Assert.InRange(party.Count, 1, m.Wants / 2);
                Assert.Contains(r.Events, e => e.Kind == "battle" && e.Text.Contains($"from {c.S.Name} go out") && e.Text.Contains("60 who said they would be there are not") && e.Text.Contains("turn back"));
                // The call stands, without the sixty, and the coin still lies ready for whoever goes in their place.
                Assert.Contains(m, r.Musters); Assert.Empty(m.With); Assert.Equal(had, here.Coins); Assert.Equal(purse, m.Purse); Assert.Equal(r.CoinsBrought, r.CountCoins());
                if (m.Out < 0) { Assert.True(r.TakeBack(here, m)); Assert.Equal(had + purse, here.Coins); Assert.Equal(r.CoinsBrought, r.CountCoins()); }
                return;
            }
        }
        Assert.Fail("no camp anybody went out against");
    }

    /// A village remembers who was there when it went out counting on them, and counts on a word by how it was kept. Another village knows nothing of it.
    [Fact]
    public void AVillageCountsOnAWordByHowItWasKeptThere()
    {
        for (int seed = 1; seed <= 6; seed++)
        {
            var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(8 * World.DaysPerYear); var frames = new RealmFrames(r); var here = r.Settle(3_000_000); var friends = Enumerable.Range(0, 20).Select(_ => r.Settle(0)).ToList(); var early = r.Settle(0);
            foreach (var c in (from s in r.Places.Where(p => p.Living) from t in r.Threats(s.Id) where !t.Road && t.Trolls > 4 orderby t.Trolls descending, s.Id select (S: s, t.Clan)).ToList())
            {
                if (r.Musters.Any(o => o.Place == c.S.Id) || r.CallOut(here, c.S.Centre, c.Clan, false, 0) is not { } m) continue;
                // Twenty say they will come and stay away. One comes. One takes their word back the same evening, before anybody has set out.
                foreach (var f in friends) { r.GoAlong(f, m, true); r.Stands(f, new(0, 0)); Assert.Equal(1, r.WordCounts(c.S, f)); } r.GoAlong(here, m, true); r.Stands(here, r.Clans[c.Clan].Camp); r.GoAlong(early, m, true); Assert.False(r.OnTheRoad(m)); r.GoAlong(early, m, false);
                if (m.Asks < 0) continue; r.CallOut(here, c.S.Centre, c.Clan, false, m.Asks + 2000);
                int turned = r.MarchesTurnedBack, first = 0; for (int h = 0; h < 24 * 6 && r.MarchesTurnedBack == turned && r.Musters.Contains(m); h++) { frames.Next(); if (m.Party.Count > 0) first = m.Party.Count; }
                if (r.MarchesTurnedBack == turned) continue;
                Assert.All(friends, f => { Assert.Equal(1, r.WordBroken(c.S, f)); Assert.Equal(0, r.WordKept(c.S, f)); Assert.Equal(1 / 3.0, r.WordCounts(c.S, f), 6); Assert.DoesNotContain(f, m.With); });
                Assert.Equal(1, r.WordKept(c.S, here)); Assert.Equal(0, r.WordBroken(c.S, here)); Assert.Equal(1, r.WordCounts(c.S, here)); Assert.Contains(here, m.With); Assert.Equal(0, r.WordBroken(c.S, early)); Assert.Equal(1, r.WordCounts(c.S, early));
                // Elsewhere it is known only where somebody of the party came from: a village that has not heard counts on them in full.
                var others = r.Places.Where(p => p.Living && p.Id != c.S.Id).ToList(); Assert.Contains(others, p => r.WordCounts(p, friends[0]) == 1); Assert.All(others, p => Assert.True(r.WordCounts(p, friends[0]) is 1 or < 0.34, $"{r.WordCounts(p, friends[0])} at {p.Name}"));
                // Twenty strangers nobody has cause to doubt say they will come, and then these twenty in their place. With these the village wants more of its own, so it takes more coin, or cannot be done at all.
                // (How many walk out is no measure: that goes by what lies in the purse as well.)
                var trusted = Enumerable.Range(0, 20).Select(_ => r.Settle(0)).ToList(); foreach (var f in trusted) r.GoAlong(f, m, true); long onTheirWord = m.Asks; foreach (var f in trusted) r.GoAlong(f, m, false);
                foreach (var f in friends) r.GoAlong(f, m, true); Assert.True(m.Asks < 0 || onTheirWord >= 0 && m.Asks > onTheirWord, $"it takes {onTheirWord} with twenty who are trusted and {m.Asks} with twenty who stayed away; {first} went the first time");
                // They have said so again, and whatever it lacks is put up.
                if (m.Asks > m.Purse) r.CallOut(here, c.S.Centre, c.Clan, false, m.Asks - m.Purse);
                turned = r.MarchesTurnedBack; for (int h = 0; h < 24 * 6 && r.MarchesTurnedBack == turned && r.Musters.Contains(m); h++) frames.Next();
                if (r.MarchesTurnedBack > turned) Assert.All(friends, f => Assert.Equal(1 / 5.0, r.WordCounts(c.S, f), 6));
                Assert.Equal(r.CoinsBrought, r.CountCoins()); return;
            }
        }
        Assert.Fail("no march turned back");
    }

    /// Whoever takes their word back once the others are on the road has broken it: the others turn back all the same, and it is remembered.
    [Fact]
    public void TakingOnesWordBackOnceTheOthersAreOnTheRoadIsBreakingIt()
    {
        for (int seed = 1; seed <= 6; seed++)
        {
            var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(8 * World.DaysPerYear); var frames = new RealmFrames(r); var here = r.Settle(3_000_000); var friends = Enumerable.Range(0, 60).Select(_ => r.Settle(0)).ToList();
            foreach (var c in (from s in r.Places.Where(p => p.Living) from t in r.Threats(s.Id) where !t.Road && t.Trolls > 4 orderby t.Trolls descending, s.Id select (S: s, t.Clan)).ToList())
            {
                if (r.Musters.Any(o => o.Place == c.S.Id) || r.CallOut(here, c.S.Centre, c.Clan, false, 0) is not { } m) continue;
                foreach (var f in friends) { r.GoAlong(f, m, true); r.Stands(f, new(0, 0)); } r.Stands(here, new(0, 0)); if (m.Asks < 0) continue; r.CallOut(here, c.S.Centre, c.Clan, false, m.Asks + 2000);
                for (int h = 0; h < 24 * 6 && r.Musters.Contains(m) && !r.OnTheRoad(m); h++) frames.Next(); if (!r.OnTheRoad(m)) continue;
                // Whoever goes with them can be told when they leave: in time to be there at their hour, by the length of the walk, and not before the day has begun.
                double leaves = r.LeavesAt(m), walk = Map.Distance(c.S.Centre, r.Clans[c.Clan].Camp) / Map.WalkMetresPerHour; Assert.True(leaves >= 0.5 && (leaves == 0.5 || leaves <= m.Hour - 0.35 - walk + 1e-6), $"land {seed}, {c.S.Name}: they leave at {leaves:0.00} to be {walk:0.00} hours away at {m.Hour}");
                var party = m.Party.ToList(); int turned = r.MarchesTurnedBack; foreach (var f in friends) r.GoAlong(f, m, false); Assert.Empty(m.With); Assert.All(friends, f => Assert.Equal(0, r.WordBroken(c.S, f)));
                for (int h = 0; h < 24 && r.MarchesTurnedBack == turned; h++) frames.Next();
                Assert.Equal(turned + 1, r.MarchesTurnedBack); Assert.All(party, i => Assert.True(r.Souls[i].Alive)); Assert.All(friends, f => { Assert.Equal(1, r.WordBroken(c.S, f)); Assert.Equal(1 / 3.0, r.WordCounts(c.S, f), 6); });
                Assert.Contains(m, r.Musters); Assert.False(r.OnTheRoad(m));
                // Everybody who walked out tells it at home, and from there it goes round with those who walk in to market and with the carters: told many times, counted once.
                var homes = party.Select(i => r.Families[r.Souls[i].Family].Place).Distinct().ToList(); Assert.All(homes, h => Assert.Equal(1, r.WordBroken(r.Places[h], friends[0])));
                int Know() => r.Places.Count(p => p.Living && r.WordBroken(p, friends[0]) == 1); int first = Know(), days = 0; for (; days < 60 && Know() <= first; days++) frames.Skip(24);
                Assert.True(days < 60, $"after 60 days it is known in no more villages than the {first} that knew it the day it happened");
                frames.Skip(24 * 30); Assert.All(r.Places, p => Assert.InRange(r.WordBroken(p, friends[0]), 0, 1)); Assert.All(friends, f => Assert.Equal(Know(), r.Places.Count(p => p.Living && r.WordBroken(p, f) == 1)));
                return;
            }
        }
        Assert.Fail("nobody set out");
    }
}
