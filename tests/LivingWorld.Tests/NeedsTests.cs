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
}
