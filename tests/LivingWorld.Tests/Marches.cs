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
            var r = Grown(seed, 8); if (Near(r) is not { } n) continue; var who = r.Settle(3_000_000); foreach (var o in r.Musters.ToList()) if (o.Place == n.S.Id) goto next;
            var m = r.CallOut(who, n.S.Centre, n.Clan, false, 0)!; if (m.Asks <= 0) continue; tried++; Assert.True(m.Willing < m.Wants);
            long asks = m.Asks; Assert.Same(m, r.CallOut(who, n.S.Centre, n.Clan, false, asks)); Assert.Equal(3_000_000 - asks, who.Coins); Assert.Equal(r.CoinsBrought, r.CountCoins()); Assert.True(r.TakeBack(who, m)); Assert.Equal(3_000_000, who.Coins); Assert.DoesNotContain(m, r.Musters);
            m = r.CallOut(who, n.S.Centre, n.Clan, false, asks + 500)!; int won = r.MarchesWon + r.MarchesLost; for (int d = 0; d < 12 && r.Musters.Contains(m); d++) r.StepDay();
            // It is over within twelve days one way or another: won, lost, the camp gone, or called off because nobody was at the camp to meet.
            Assert.True(r.MarchesWon + r.MarchesLost > won || !r.Clans[n.Clan].Living || !r.Musters.Contains(m)); Assert.Equal(r.CoinsBrought, r.CountCoins()); next: ;
        }
        Assert.True(tried > 0);
    }

    [Fact]
    public void WhoeverIsThereHasTheirShareAndWhoeverIsNotHasNone()
    {
        for (int seed = 1; seed <= 12; seed++)
        {
            var frames = new RealmFrames(new Realm(new RealmOptions { Seed = seed })); var r = frames.Realm; frames.Skip(24 * 8 * World.DaysPerYear); if (Near(r) is not { } n) continue; var here = r.Settle(3_000_000); var away = r.Settle(0); if (r.MusterFor(n.S.Id, n.Clan, false) != null) continue;
            var m = r.CallOut(here, n.S.Centre, n.Clan, false, 0)!; if (m.Asks < 0) continue; r.CallOut(here, n.S.Centre, n.Clan, false, m.Asks + 5000); r.GoAlong(here, m, true); r.GoAlong(away, m, true); long had = here.Coins; int won = r.MarchesWon; bool seen = false; r.Stands(here, r.Clans[n.Clan].Camp); r.Stands(away, new(0, 0));
            for (int h = 0; h < 24 * 8 && r.Musters.Contains(m); h++) { var f = frames.Next(); seen |= f.Fights.Any(x => x.Clan == n.Clan); }
            if (r.MarchesWon == won || r.Musters.Contains(m)) continue; Assert.True(seen, "nobody saw the fight"); Assert.True(here.Coins > had); Assert.Equal(0, away.Coins); Assert.Equal(r.CoinsBrought, r.CountCoins()); return;
        }
        Assert.Fail("no march was won");
    }

    [Fact]
    public void SomeMarchesAreLostAndTownsPayForSome()
    {
        int won = 0, lost = 0, paid = 0; Parallel.For(1, 5, seed => { var r = new Realm(new RealmOptions { Seed = seed }); int p = 0; for (int d = 0; d < 18 * World.DaysPerYear; d++) { r.StepDay(); foreach (var m in r.Musters) if (m.Out == r.Day && m.Purse > 0) p++; } Assert.Equal(r.CoinsBrought, r.CountCoins()); Interlocked.Add(ref won, r.MarchesWon); Interlocked.Add(ref lost, r.MarchesLost); Interlocked.Add(ref paid, p); });
        Assert.True(won > lost && lost > 0 && paid > 0, $"{won} won, {lost} lost, {paid} for coin");
    }
}
