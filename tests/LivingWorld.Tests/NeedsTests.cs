using LivingWorld.Sim;
using Xunit;
namespace LivingWorld.Tests;

/// <summary>What people build, pay and fear follows from what happens to them, and not from how many they are or how long they have been there.</summary>
public class WhatPeopleNeed
{
    static Realm Land(int seed, bool trolls, int years) { var r = new Realm(new RealmOptions { Seed = seed, Trolls = trolls }); r.RunDays(years * World.DaysPerYear); return r; }

    [Fact]
    public void WithNothingToFearNobodyBuildsAWallOrATower()
    {
        var calm = Land(2, false, 7); var haunted = Land(2, true, 7);
        Assert.DoesNotContain(calm.Works, w => w.Plan is "wall" or "watchtower");
        Assert.Contains(haunted.Works, w => w.Plan == "wall");
    }

    [Fact]
    public void ADaysPayStaysInStepWithWhatPeopleHavePutBy()
    {
        foreach (int seed in new[] { 1, 4 })
        {
            var r = Land(seed, true, 8); Assert.Equal(r.CoinsBrought, r.CountCoins()); Assert.True(r.People > 100, $"{r.People} people");
            var pays = r.Markets.Where(m => r.Places[m.Seat].Living && r.Places[m.Seat].Market == m && r.Places[m.Seat].People > 30).Select(m => m.DaysPay).ToList();
            Assert.NotEmpty(pays); Assert.All(pays, p => Assert.InRange(p, 40, 2500));
            Assert.All(r.Places, s => Assert.InRange(s.Dues, 0, 0.25));
            Assert.All(r.Souls.Where(p => p.Alive && p.Calling == Job.Guard), g => Assert.True(g.Pay > 0));
        }
    }

    [Fact]
    public void PeopleWorkForOneAnotherAndAMarketComesToHaveItsDay()
    {
        var r = Land(3, false, 6); long coins = r.CountCoins(); int hired = r.Hired; Assert.True(hired > 100, $"{hired} days of hired work in six years");
        bool known = false; int plough = 0, harvest = 0;
        for (int d = 0; d < 2 * World.DaysPerYear; d++) { r.StepDay(); foreach (var p in r.Souls) if (p.Alive && p.For >= 0) { Assert.NotEqual(p.Family, p.For); if (r.Byname(p) is { } by) { known = true; if (by == "ploughman") plough++; if (by == "harvest hand") harvest++; } } }
        Assert.True(known, "nobody is known for working by the day"); Assert.Equal(r.CoinsBrought, r.CountCoins());
        Assert.Contains(r.Markets.Where(m => r.Places[m.Seat].Living), m => m.Crowd.Max() > 1.5 * m.Crowd.Average());
    }

    [Fact]
    public void VillagesFillInFieldsKeepOffTheBanksAndWoodsAreWorkToClear()
    {
        var r = Land(2, false, 1); double most = 0;
        for (int d = 0; d < 7 * World.DaysPerYear; d++) { r.StepDay(); if (d % 10 == 0) foreach (var x in r.Fields) { most = Math.Max(most, x.Rough); if (x.Rough > 0) Assert.True(x.Sown <= 0, "sown before the trees were down"); } }
        Assert.True(most > 3, $"the hardest strip took {most:0.0} days to clear"); Assert.Contains(r.Fields, x => x.Sown > 0);
        foreach (var x in r.Fields) { Assert.False(r.Land.Wet(x.At)); foreach (var p in x.Edge) Assert.False(r.Land.Wet(p), $"a field runs into the water at {p}"); }
        // A house in a village stands against another, and the well is not left in the middle of a wide green.
        foreach (var s in r.Places.Where(s => s.Living && s.Streets.Built.Count >= 12))
            Assert.True(s.Streets.Built.Min(p => Map.Distance(p.Middle, s.Centre)) < 26, $"{s.Name} keeps away from its own well");
    }

    [Fact]
    public void TrollsWeighSomebodyUpAndAPlacePaysForWhatItFears()
    {
        var r = Land(1, true, 2); var who = r.Settle(5000); var clan = r.Clans.Where(c => c.Living).OrderByDescending(c => c.Members.Count).First(); int one = clan.Members.First(i => r.Souls[i].Years(r.Day) >= 14); var away = new Point(clan.Camp.X + 500, clan.Camp.Y);
        double food = clan.Food; clan.Food = 0; double hungry = r.Nerve(one, 1, 0, who, Arm.Spear, 0, away); clan.Food = clan.Members.Count * 40; double fed = r.Nerve(one, 1, 0, who, Arm.Spear, 0, away);
        Assert.True(hungry > fed, "hunger does not drive it on"); Assert.True(r.Nerve(one, 1, 3, who, Arm.Spear, 0, away) > fed); Assert.True(r.Nerve(one, 0.2, 0, who, Arm.Spear, 0, away) < fed); Assert.True(r.Nerve(one, 1, 0, who, Arm.Spear, 4, away) < fed); Assert.True(r.Nerve(one, 1, 0, who, Arm.Spear, 0, clan.Camp) > fed);
        // Some would come for a lone stranger and some would not.
        clan.Food = food; int n = clan.Members.Count; Give(1000); clan.Coins += 1000;
        Assert.True(r.Slay(who, one) >= 1000 / n); Assert.Equal(-1, r.Slay(who, one)); Assert.Equal(n - 1, clan.Members.Count); Assert.Equal(1, who.Trophies); Assert.Equal(r.CoinsBrought, r.CountCoins());
        if (clan.Living) Assert.True(clan.Fears[who] > 0);
        var s = r.Places.Where(p => p.Living).OrderBy(p => Map.Distance(p.Centre, clan.Camp)).First(); Give(2000); s.Treasury += 2000; s.Dread = 0.1; long calm = r.RewardIn(who, s.Id); s.Dread = 0.9; long afraid = r.RewardIn(who, s.Id);
        if (Map.Distance(s.Centre, clan.Camp) < 10_000) { Assert.True(afraid > calm); long before = who.Coins; Assert.Equal(afraid, r.ClaimReward(who, s.Id)); Assert.Equal(before + afraid, who.Coins); Assert.Equal(0, who.Trophies); Assert.True(s.Dread < 0.9); }
        // Beaten, they lose food and coin to whoever was hungry.
        if (clan.Living) { who.Take(Ware.Fish, 10); clan.Food = 0; long coins = who.Coins; who.Restore(1); int foe = clan.Members[0]; var fray = new Fray(who); fray.Join(foe, new(1.5, 0), Math.PI); for (int i = 0; i < 400 && who.Health > 0; i++) fray.Step(0.05, new(0, 0), 0, false); Assert.Equal(0, who.Health); var b = r.Beaten(who, foe, away); Assert.Equal(10, b.Food); Assert.True(clan.Food > 0); Assert.Equal(coins - b.Coins, who.Coins); Assert.Equal(Combat.WakesWith, who.Health); }
        Assert.Equal(r.CoinsBrought, r.CountCoins());
        // A smith makes a spear out of what they have, for what it is worth to them.
        foreach (var f in r.Families.Where(f => !f.Gone)) f.Stock[(int)Ware.Tool] += 5; var made = r.Families.SelectMany(f => r.Forges(who, f.Id).Select(x => (f.Id, x))).FirstOrDefault(x => x.x.Arm == Arm.Spear);
        if (made.x.Price > 0 && made.x.Price <= who.Coins) { Assert.False(who.Owns(Arm.Spear)); Assert.True(r.Forge(who, made.Id, Arm.Spear)); Assert.True(who.Owns(Arm.Spear)); }

        // Coin out of the richest purse, so that none is made.
        void Give(long coins) { foreach (var f in r.Families.Where(f => !f.Gone).OrderByDescending(f => f.Coins)) { long n = Math.Min(coins, Math.Max(0, f.Coins)); f.Coins -= n; coins -= n; } Assert.Equal(0, coins); }
    }
}
