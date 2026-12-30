using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Danger on the road: who goes to it, what they take, who holds them, and what a player has to do with them.</summary>
public sealed class Robbers
{
    static RealmFrames Land(int seed, int years) { var f = new RealmFrames(new Realm(new RealmOptions { Seed = seed, Island = true, Wolves = true, Coaches = true })); f.Skip(24 * World.DaysPerYear * years + 7); return f; }
    static void Sound(Realm r)
    {
        foreach (var c in r.Clans) { Assert.Equal(c.Members.Count, c.Members.Distinct().Count()); Assert.True(c.Coins >= 0); foreach (int i in c.Members) { var p = r.Souls[i]; Assert.True(p.Alive && (p.Clan == c.Id || p.Gang == c.Id) && p.Jail < 0, $"{p.Name} alive {p.Alive} clan {p.Clan} gang {p.Gang} jail {p.Jail} in {c.Id} folk {c.Folk} day {r.Day} since {p.SinceDay}"); } Assert.All(c.Loot, n => Assert.True(n >= -0.01f)); }
        foreach (var p in r.Souls.Where(p => p.Alive && p.Clan < 0)) { if (p.Gang >= 0) Assert.Contains(p.Id, r.Clans[p.Gang].Members); if (p.Jail >= 0) Assert.Contains(p.Id, r.HeldNow); Assert.True(p.Calling != Job.Warrior || p.Gang >= 0, p.Name); }
        Assert.All(r.Families, f => Assert.True(f.Coins >= 0 || f.Gone));
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Theory, InlineData(1), InlineData(3)]
    public void PeopleTakeToTheRoadAndAnswerForIt(int seed)
    {
        var land = Land(seed, 4); var r = land.Realm; int stops = 0;
        for (int d = 0; d < 60; d++) { for (int h = 0; h < 24; h++) land.Next(); stops += r.Holdups.Count(x => x.Day == r.Day - 1); Sound(r); }
        Assert.True(r.TookToTheRoad > 3); Assert.True(stops > 3); Assert.True(r.Jailed > 0); Assert.True(r.CameHome > 0); Assert.True(r.GuardsHired > 0);
        Assert.True(r.Souls.Count(p => p.Alive && p.Gang >= 0) < r.People / 6);       // most people never do
    }

    [Fact]
    public void AGuardIsCalledAGuard()
    {
        foreach (var j in Enum.GetValues<Job>().Where(j => j != Job.None)) Assert.NotEqual("no trade", Callings.NameOf(j));
        var land = Land(3, 4); var r = land.Realm; List<Soul> guards; int hours = 0;
        do { land.Next(); guards = r.Souls.Where(p => p.Alive && p.Calling == Job.Guard && p.Family >= 0 && p.Gang < 0).ToList(); } while (guards.Count == 0 && hours++ < 24 * 60);
        Assert.NotEmpty(guards); Assert.All(guards, p => Assert.Matches("^(Guard|Hired guard), aged", land.Describe(p.Id).Line));
    }

    [Fact]
    public void ALandWithRobbersIsKeptAsItIs()
    {
        var land = Land(3, 4); string file = Path.Combine(Directory.CreateTempSubdirectory("robbers").FullName, "one.land"); var g = land.Realm.Clans.First(c => c is { Folk: true, Living: true }); var you = land.Realm.Settle(400); g.With.Add(you); g.Shares[you] = 7; land.Realm.Families.First(f => f.Coins > 7).Coins -= 7;
        Keeping.Save(Keeping.Write(new Kept { Land = land, Shown = land.Next(), Seed = 3, You = you }), file); var back = Keeping.Load(file, out _)!.Land; var same = back.Realm.Clans[g.Id]; Assert.True(same.Folk); Assert.Equal(g.Members, same.Members); Assert.Equal(7, same.Shares.Values.Single());
        for (int h = 0; h < 72; h++) { land.Next(); back.Next(); } Assert.Equal(land.Realm.CountCoins(), back.Realm.CountCoins()); Sound(back.Realm);
    }

    [Fact]
    public void APlayerPaysIsStrippedFightsAndLeads()
    {
        var r = Land(3, 4).Realm; var you = r.Settle(1000); you.Take(Ware.Bread, 10); var g = r.Clans.Where(c => c is { Folk: true, Living: true }).MaxBy(c => c.Members.Count)!; var here = g.Members.ToList(); long all = r.CountCoins();
        Assert.True(r.StepsOut(g, here, you, Arm.None, 0) || here.Count == 1); var (coins, what, _) = r.Demanded(g, you); Assert.Equal(250, coins); Assert.Equal(Ware.Bread, what);
        r.Yields(g, here, you); Assert.Equal(750, you.Coins); Assert.Equal(all, r.CountCoins()); Assert.False(r.StepsOut(g, here, you, Arm.None, 0));      // whoever has paid is let by
        r.StrippedBy(g, here, you, g.Camp); Assert.InRange(you.Coins, 180, 190); Assert.Equal(all, r.CountCoins());
        // One of them, and then the one they follow.
        if (r.WhyNotJoin(g, you, Arm.Axe) == null) { r.JoinsBand(g, you, Arm.Axe); Assert.Same(g, r.BandOf(you)); r.LeavesBand(you); Assert.Null(r.BandOf(you)); }
        int id = here[0]; var (died, taken) = r.Fells(you, id, 1000); Assert.True(died != (taken != null)); Assert.Equal(all, r.CountCoins()); if (!died) Assert.True(r.Souls[id].Jail >= 0); Assert.DoesNotContain(id, g.Members); Assert.True(you.Trophies == 1); Assert.Empty(r.Wrongs);
    }

    [Fact]
    public void SomebodyWalksWithAPlayerForPay()
    {
        var land = Land(3, 4); var r = land.Realm; var you = r.Settle(100_000); var at = r.Places.First(p => p.Living).Centre; r.Drink(you, at);
        int id = Enumerable.Range(0, r.Souls.Count).First(i => r.Souls[i].Family >= 0 && r.GuardAsks(you, i).No == null); long all = r.CountCoins(); r.HiresGuard(you, id); Assert.Contains(id, you.Guards); Assert.Equal(all, r.CountCoins()); Assert.True(you.Coins < 100_000);
        long had = you.Coins; for (int h = 0; h < 30; h++) { land.Next(); r.Drink(you, at); } Assert.Same(you, r.Follows(id)); Assert.True(you.Coins < had); r.SendsHome(you, id); Assert.Empty(you.Guards); Assert.False(r.OnHire(id));
    }

    [Fact]
    public void WhereSomebodyIsPutToDeathAGallowsStandsOnOpenGround()
    {
        // This land has its first about day 897. Where the dice fall otherwise there is nothing to see here.
        var land = Land(2, 7); var r = land.Realm;
        for (int d = 0; d < 90 && r.Dooms.Count == 0; d++)
        {
            for (int h = 0; h < 24; h++) { var f = land.Next(); if (f.Hour == 12) foreach (var x in r.Dooms.Where(x => x.Day == f.Day)) { var s = r.Places[x.Place]; int i = Enumerable.Range(0, f.Count).First(k => f.Walkers[k].Id == x.Who); Assert.True(f.Walkers[i].FallsAt < 1); if (s.GallowsDay > 0) { Assert.True(Map.Distance(f.Walkers[i].To, s.GallowsAt) < 3); Assert.Contains(f.Gallows, g => g.At == s.GallowsAt); } } }
        }
        Sound(r);
    }
}
