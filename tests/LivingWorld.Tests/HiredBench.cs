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
            var c = Callings.Of(o.Job)!; foreach (var (w, n) in c.Takes) Fill(who, w, (int)Math.Ceiling(n) + 1); Fill(who, Callings.ToolsOf(o.Job)[0], 1); int stuff = c.Takes.Sum(k => who.Has(k.W)); int spells = 0; while (r.WorkShop(who, x.At).Done) spells++; Assert.InRange(spells, 1, 4); Assert.True(gear.Worn > worn);
            Assert.True(c.Takes.Sum(k => who.Has(k.W) + x.Has(k.W)) < stuff, $"used nothing as {c.Name}");
            var back = Keeping.Read(Keeping.Write(new Kept { Land = frames, You = who })).Land.Realm; var y = Assert.Single(back.Benches); Assert.Contains(y.Gear, back.Families[o.Family].Gear);
            Fill(who, Ware.Bread, 3); r.StepDay(); Assert.False(r.WorkShop(who, x.At).Done); r.LeaveShop(x); Assert.Empty(r.Benches); Assert.Contains(gear, f.Gear); Assert.Equal(r.CoinsBrought, r.CountCoins()); return;
        }
        Assert.Fail("no bench stood idle anywhere");
    }

    /// <summary>Somebody played who has put their part in counts among a guild's fellows like any household: with two families left and the player, it holds at its next meeting.</summary>
    [Fact]
    public void AGuildOfTwoFamiliesAndSomebodyPlayedHolds()
    {
        foreach (int seed in new[] { 8, 3, 4, 5, 2 })
        {
            var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.RunDays(9 * World.DaysPerYear);
            bool Fits(Guild k) => Realm.OwnCrafts.Any(c => c.Job == k.Job) && k.Fellows.Count(x => x.Family >= 0) >= 3 && r.Places[r.Markets[k.Market].Seat].Living;
            for (int d = 0; d < 5 * World.DaysPerYear && !r.Guilds.Any(Fits); d++) r.StepDay();
            if (r.Guilds.FirstOrDefault(Fits) is not { } g) continue; var s = r.Places[r.Markets[g.Market].Seat]; var who = r.Settle(100_000); Bench? x = null;
            for (int i = 0; i < 600 && x == null; i++) x = r.BeginShop(who, new(s.Centre.X + (8 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (8 + i * 0.2) * Math.Sin(i * 2.4)), g.Job);
            if (x == null || r.Places[x.Place].Market.Id != g.Market) continue; x.Gear.Ready = true; Assert.Null(r.NotInGuild(who, g)); Assert.True(r.JoinGuild(who, g)); Assert.Same(g, r.GuildOf(who));
            // All but two of its families take up other work. The two that stay are kept short of coin, so that they are let off their part and do not reckon whether to leave.
            var families = g.Fellows.Where(f => f.Family >= 0).Select(f => r.Families[f.Family]).ToList(); var stay = families.Take(2).ToList(); var banked = stay.ToDictionary(f => f, _ => 0L);
            // They would be back at the bench within days, so it is said to them again every morning until the guild has met.
            void Leave() { foreach (var f in families.Skip(2)) foreach (int i in f.Members) if (r.Souls[i].Calling == g.Job) r.Souls[i].Calling = Job.Farmer; }
            long had = who.Coins; int days = 0, joined = r.Day;
            for (; days < 45 && who.Coins == had && r.Guilds.Contains(g); days++)
            {
                foreach (var f in stay) { long most = Math.Max(0, 2 * g.Due - 1); if (f.Coins > most) { banked[f] += f.Coins - most; f.Coins = most; } }
                Leave(); r.CoinsBrought = r.CountCoins(); if (who.Has(Ware.Bread) < 3) who.Take(Ware.Bread, 10); r.Drink(who, x.At); r.StepDay(); Assert.Equal(r.CoinsBrought, r.CountCoins());
            }
            foreach (var f in stay) f.Coins += banked[f]; r.CoinsBrought = r.CountCoins();
            if (stay.Any(f => f.Gone || r.Places[f.Place].Market.Id != g.Market || !f.Members.Exists(i => r.Souls[i].Calling == g.Job))) continue;        // one of the two went their own way: another land
            Assert.True(r.Guilds.Contains(g), $"the guild of {g.Job}s round {s.Name} was given up after {days} days with two families and somebody played in it"); Assert.True(who.Coins < had, "the guild never met"); Assert.Same(g, r.GuildOf(who)); Assert.All(stay, f => Assert.Contains(g.Fellows, k => k.Family == f.Id));
            // Whoever else is in it now came in after the meeting: when the fellows were counted there were the two families and the one played.
            if (g.Fellows.Exists(k => k.Family >= 0 && !stay.Contains(r.Families[k.Family]) && k.Since <= joined)) continue; return;
        }
        Assert.Fail("no guild of a craft a player can follow in five lands");
    }

    [Fact]
    public void AGuildBeginsWhenAskedOnlyIfTheOthersAreBetterOffForIt()
    {
        int begun = 0, refused = 0;
        for (int seed = 1; seed < 7; seed++)
        {
            var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.RunDays(6 * World.DaysPerYear);
            foreach (var c in Realm.OwnCrafts)
            {
                var m = r.Markets.OrderByDescending(k => k.Hands[(int)c.Job]).First(); if (r.Guilds.Any(g => g.Market == m.Id && g.Job == c.Job)) continue; var s = r.Places[m.Seat]; var who = r.Settle(3000); Bench? x = null;
                for (int i = 0; i < 600 && x == null; i++) x = r.BeginShop(who, new(s.Centre.X + (8 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (8 + i * 0.2) * Math.Sin(i * 2.4)), c.Job); if (x == null) continue;
                Assert.Null(r.CallGuild(who, x.At).Made); x.Gear.Ready = true; long had = who.Coins; Assert.True(r.GuildWouldAsk(who, x.At) >= 1); Assert.Equal(0, r.GuildWouldAsk(who, new Point(x.At.X + 300, x.At.Y))); var (made, would, craft) = r.CallGuild(who, x.At);
                if (made == null) { refused++; Assert.True(would < 2 || craft < 2); Assert.Equal(had, who.Coins); Assert.Null(r.GuildOf(who)); }
                else { begun++; Assert.True(would >= 2); Assert.Equal(had - who.Coins, made.Due); Assert.Same(made, r.GuildOf(who)); Assert.Equal(would + 1, made.Fellows.Count); Assert.Equal(had - made.Due, who.Coins); Assert.Equal(made.Due * (would + 1), made.Chest); Assert.Null(r.CallGuild(who, x.At).Made); }
                Assert.Equal(r.CoinsBrought, r.CountCoins());
            }
        }
        Assert.True(begun > 0, $"{begun} begun, {refused} refused"); Assert.True(refused > 0, $"{begun} begun, {refused} refused");
    }
}
