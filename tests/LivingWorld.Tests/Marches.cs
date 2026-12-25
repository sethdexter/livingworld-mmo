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
        int tried = 0;
        for (int seed = 1; seed <= 12 && tried < 2; seed++)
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
            Assert.True(r.MarchesWon + r.MarchesLost > won || !r.Clans[n.Clan].Living || !r.Musters.Contains(m)); Assert.Equal(r.CoinsBrought, r.CountCoins());
        }
        Assert.True(tried > 0);
    }

    [Fact]
    public void WhoeverIsThereHasTheirShareAndWhoeverIsNotHasNone()
    {
        for (int seed = 1; seed <= 12; seed++)
        {
            var frames = new RealmFrames(new Realm(new RealmOptions { Seed = seed })); var r = frames.Realm; frames.Skip(24 * 8 * World.DaysPerYear); var here = r.Settle(3_000_000); var away = r.Settle(0);
            // Any village with a camp in reach where nobody musters yet and enough people hear of it, the weakest camp first.
            Muster? m = null; (Settlement S, int Clan) n = default;
            foreach (var c in (from s in r.Places.Where(p => p.Living) from t in r.Threats(s.Id) where !t.Road && t.Trolls is > 2 and < 40 orderby t.Trolls, s.People descending select (S: s, t.Clan)).ToList())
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

    /// People set out only when they reckon themselves strong enough, so of their own marches about one in a hundred is lost: too few to look for in four lands. Here one is lost for a reason: sixty strangers say they will come and stay away.
    [Fact]
    public void AMarchThatThoseWhoSaidTheyWouldComeStayAwayFromIsThrownBackAndTheCoinGoesHomeBarWhatTheDeadWereOwed()
    {
        for (int seed = 1; seed <= 6; seed++)
        {
            var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(8 * World.DaysPerYear); var here = r.Settle(3_000_000); var friends = Enumerable.Range(0, 60).Select(_ => r.Settle(0)).ToList();
            foreach (var c in (from s in r.Places.Where(p => p.Living) from t in r.Threats(s.Id) where !t.Road && t.Trolls > 4 orderby t.Trolls descending, s.Id select (S: s, t.Clan)).ToList())
            {
                if (r.Musters.Any(o => o.Place == c.S.Id) || r.CallOut(here, c.S.Centre, c.Clan, false, 0) is not { } m) continue;
                foreach (var f in friends) { r.GoAlong(f, m, true); r.Stands(f, new(0, 0)); } r.Stands(here, new(0, 0)); long purse = Math.Max(0, m.Asks) + 2000; r.CallOut(here, c.S.Centre, c.Clan, false, purse);
                long had = here.Coins; int won = r.MarchesWon, lost = r.MarchesLost; var party = new List<int>(); for (int d = 0; d < 6 && r.Musters.Contains(m); d++) { r.StepDay(); if (m.Party.Count > 0) party = m.Party.ToList(); }
                if (party.Count == 0) continue;
                Assert.False(r.Musters.Contains(m)); Assert.Equal(won, r.MarchesWon); Assert.Equal(lost + 1, r.MarchesLost); Assert.Contains(r.Events, e => e.Text.Contains($"from {c.S.Name} go out") && e.Text.Contains("thrown back"));
                bool dead = party.Any(i => !r.Souls[i].Alive); Assert.InRange(here.Coins - had, dead ? 2000 : purse, purse); Assert.All(friends, f => Assert.Equal(0, f.Coins)); Assert.Equal(r.CoinsBrought, r.CountCoins()); return;
            }
        }
        Assert.Fail("no camp anybody went out against");
    }
}
