using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A played person at somebody else's bench for the day, and one who calls the craft together.</summary>
public class HiredBench
{
    static void Fill(Settler who, Ware w, int n) { while (n > 0 && who.Take(w, n) is > 0 and var k) n -= k; }

    [Fact]
    public void ADayAtSomebodysBenchIsPaidForWearsTheirGearAndKeepsThemFromIt()
    {
        for (int seed = 1; seed < 9; seed++)
        {
            var frames = new RealmFrames(new Realm(new RealmOptions { Seed = seed, Trolls = false })); var r = frames.Realm; r.RunDays(5 * World.DaysPerYear); var who = r.Settle(4000); Point at = default; (int Family, Job Job, long Price) o = default;
            for (int d = 0; d < 90 && o.Price == 0; d++) { foreach (var s in r.Places.Where(p => p.Living)) if (r.BenchesToHire(who, s.Centre).FirstOrDefault(b => Callings.Of(b.Job)!.Takes.Length > 0) is { Price: > 0 } b) { o = b; at = s.Centre; break; } if (o.Price == 0) r.StepDay(); }
            if (o.Price == 0) continue; var f = r.Families[o.Family]; var gear = f.GearFor(o.Job)!; long had = who.Coins, theirs = f.Coins; double worn = gear.Worn; Assert.Empty(r.Benches);
            var x = r.HireBench(who, at, o.Family, o.Job); Assert.NotNull(x); Assert.Same(gear, x!.Gear); Assert.Equal(had - o.Price, who.Coins); Assert.Equal(theirs + o.Price, f.Coins); Assert.Contains(gear, f.Gear);
            Assert.DoesNotContain(r.BenchesToHire(who, at), b => b.Family == o.Family && b.Job == o.Job); Assert.Null(r.GearFetches(x)); Assert.False(r.SellShop(x));
            var c = Callings.Of(o.Job)!; foreach (var (w, n) in c.Takes) Fill(who, w, (int)Math.Ceiling(n) + 1); Fill(who, Ware.Tool, 1); int stuff = c.Takes.Sum(k => who.Has(k.W)); int spells = 0; while (r.WorkShop(who, x.At).Done) spells++; Assert.InRange(spells, 1, 4); Assert.True(gear.Worn > worn);
            Assert.True(c.Takes.Sum(k => who.Has(k.W) + x.Has(k.W)) < stuff, $"used nothing as {c.Name}");
            var back = Keeping.Read(Keeping.Write(new Kept { Land = frames, You = who })).Land.Realm; var y = Assert.Single(back.Benches); Assert.Contains(y.Gear, back.Families[o.Family].Gear);
            Fill(who, Ware.Bread, 3); r.StepDay(); Assert.False(r.WorkShop(who, x.At).Done); r.LeaveShop(x); Assert.Empty(r.Benches); Assert.Contains(gear, f.Gear); Assert.Equal(r.CoinsBrought, r.CountCoins()); return;
        }
        Assert.Fail("no bench stood idle anywhere");
    }

    [Fact]
    public void AGuildBeginsWhenAskedOnlyIfTheOthersAreBetterOffForIt()
    {
        int begun = 0, refused = 0;
        for (int seed = 1; seed < 7; seed++)
        {
            var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.RunDays(9 * World.DaysPerYear);
            foreach (var c in Realm.OwnCrafts)
            {
                var m = r.Markets.OrderByDescending(k => k.Hands[(int)c.Job]).First(); if (r.Guilds.Any(g => g.Market == m.Id && g.Job == c.Job)) continue; var s = r.Places[m.Seat]; var who = r.Settle(3000); Bench? x = null;
                for (int i = 0; i < 600 && x == null; i++) x = r.BeginShop(who, new(s.Centre.X + (8 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (8 + i * 0.2) * Math.Sin(i * 2.4)), c.Job); if (x == null) continue;
                Assert.Null(r.CallGuild(who, x.At).Made); x.Gear.Ready = true; long had = who.Coins; var (made, would, craft) = r.CallGuild(who, x.At);
                if (made == null) { refused++; Assert.True(would < 2 || craft < 2); Assert.Equal(had, who.Coins); Assert.Null(r.GuildOf(who)); }
                else { begun++; Assert.True(would >= 2); Assert.Same(made, r.GuildOf(who)); Assert.Equal(would + 1, made.Fellows.Count); Assert.Equal(had - made.Due, who.Coins); Assert.Equal(made.Due * (would + 1), made.Chest); Assert.Null(r.CallGuild(who, x.At).Made); }
                Assert.Equal(r.CoinsBrought, r.CountCoins());
            }
        }
        Assert.True(begun > 0, $"{begun} begun, {refused} refused"); Assert.True(refused > 0, $"{begun} begun, {refused} refused");
    }
}
