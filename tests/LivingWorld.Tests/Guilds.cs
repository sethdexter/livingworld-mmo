using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>First tools, benches lent, and guilds that begin and end by what they are to those in them.</summary>
public class Guilds
{
    // Guilds are rare: none to four begin in a land in twelve years, and in most lands none helps anybody. These three have had some of each.
    static readonly Lazy<Realm[]> Grown = new(() => new[] { 3, 4, 8 }.AsParallel().AsOrdered().Select(seed => { var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.RunDays(12 * World.DaysPerYear); return r; }).ToArray());

    [Fact]
    public void NewcomersBringTheLightThingsForTheirTradeAndNoMore()
    {
        int with = 0; for (int seed = 1; seed <= 4; seed++) foreach (var g in new Realm(new RealmOptions { Seed = seed, Trolls = false }).Families.SelectMany(f => f.Gear))
        {
            Assert.False(g.Ready); with++; var kit = Callings.Of(g.Job)!.Kit; Assert.Equal(kit.Length, g.In.Count); for (int k = 0; k < kit.Length; k++) if (g.In[k] > 0) Assert.True(Callings.Weighs[(int)kit[k].W] <= 12, $"{kit[k].W} on a cart");
        }
        Assert.True(with > 5, $"{with} brought any");
    }

    [Fact]
    public void WhoeverHasNoGearHiresABenchThatStandsIdle() => Assert.All(Grown.Value, r => { Assert.True(r.BenchesLent > 20, $"{r.BenchesLent}"); Assert.Equal(r.CoinsBrought, r.CountCoins()); });

    [Fact]
    public void GuildsBeginAmongPeopleOfOneCraftAndKeepTheirChest()
    {
        Assert.True(Grown.Value.Sum(r => r.GuildsBegun) > 2 && Grown.Value.Sum(r => r.Guilds.Count) > 0 && Grown.Value.Sum(r => r.GuildHelp) > 0);
        foreach (var r in Grown.Value)
        {
            foreach (var g in r.Guilds) { Assert.True(g.Chest >= 0); Assert.True(g.Fellows.Count >= 3); foreach (var x in g.Fellows.Where(x => !r.Families[x.Family].Gone)) Assert.Same(g, r.Families[x.Family].Guild); }
            Assert.Equal(r.Guilds.Count, r.Guilds.Select(g => (g.Market, g.Job)).Distinct().Count()); Assert.All(r.Families.Where(f => !f.Gone && f.Guild != null), f => Assert.Contains(f.Guild, r.Guilds));
        }
    }

    [Fact]
    public void APlayerWithTheGearCanJoinAndIsHelpedAndRemembered()
    {
        for (int seed = 1; seed < 12; seed++)
        {
            var frames = new RealmFrames(new Realm(new RealmOptions { Seed = seed, Trolls = false })); var r = frames.Realm; r.RunDays(4 * World.DaysPerYear); Guild? g = null;
            for (int d = 0; d < 1200 && g == null; d++) { r.StepDay(); g = r.Guilds.FirstOrDefault(x => Realm.OwnCrafts.Any(c => c.Job == x.Job)); }
            if (g == null) continue;
            var who = r.Settle(1500); Assert.NotNull(r.NotInGuild(who, g)); var c = r.Places[r.Markets[g.Market].Seat].Centre; Bench? x = null;
            for (int i = 0; i < 600 && x == null; i++) x = r.BeginShop(who, new(c.X + (8 + i * 0.2) * Math.Cos(i * 2.4), c.Y + (8 + i * 0.2) * Math.Sin(i * 2.4)), g.Job); if (x == null || r.Places[x.Place].Market.Id != g.Market) continue;
            x.Gear.Ready = true; long chest = g.Chest, had = who.Coins, due = g.Due; Assert.True(r.JoinGuild(who, g)); Assert.Equal(chest + due, g.Chest); Assert.Equal(had - due, who.Coins); Assert.False(r.JoinGuild(who, g));
            var back = Keeping.Read(Keeping.Write(new Kept { Land = frames, You = who })); Assert.NotNull(back.Land.Realm.GuildOf(back.You)); Assert.Equal(g.Chest, back.Land.Realm.GuildOf(back.You)!.Chest);
            x.Gear.Worn = 1; Assert.Equal(0, r.AskGuild(who)); for (int d = 0; d < 31; d++) { while (who.Has(Ware.Bread) < 2 && who.Take(Ware.Bread, 2) > 0) { } r.StepDay(); }
            if (r.GuildOf(who) == null || g.Chest == 0 || who.Coins > 14 * r.Markets[g.Market].DaysPay) continue; had = who.Coins; long gave = r.AskGuild(who); Assert.True(gave > 0); Assert.Equal(had + gave, who.Coins); Assert.True(r.LeaveGuild(who)); Assert.Null(r.GuildOf(who)); return;
        }
        Assert.Fail("no guild of a craft a player can follow");
    }
}
