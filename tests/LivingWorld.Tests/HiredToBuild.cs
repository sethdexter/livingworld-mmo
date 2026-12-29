using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Building on somebody else's house for a day's pay: what a played person is asked to do, the people of the village are asked as well.</summary>
public class HiredToBuild
{
    [Fact]
    public void VillagersTakeADaysBuildingOnANeighboursHouseAndPiecesGoUp()
    {
        var r = new Realm(new RealmOptions { Seed = 1, Trolls = false }); int seen = 0;
        for (int day = 0; day < 4 * World.DaysPerYear; day++)
        {
            int before = r.HiredToBuild; r.StepDay(); if (r.HiredToBuild == before) continue;
            foreach (var p in r.Souls) if (p.Alive && p.Doing == Doing.Build && p.For >= 0 && p.For != p.Family && r.Families[p.For].Home is { } h) { seen++; Assert.False(p.AtHome); Assert.True(Map.Distance(p.At, h.Pitch.Door) < 6); }
        }
        Assert.True(seen > 5, $"{seen} seen at it, {r.HiredToBuild} days hired"); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void AHouseAPlayedPersonHasTheJobOnIsLeftToThem()
    {
        var r = new Realm(new RealmOptions { Seed = 1, Trolls = false }); int tried = 0;
        for (int day = 0; day < 4 * World.DaysPerYear && tried < 5; day++, r.StepDay())
            foreach (var s in r.Places.Where(p => p.Living).ToList())
            {
                if (r.Board(s.Id).FirstOrDefault(j => j.Kind == TaskKind.Build && j.Target < 0) is not { Client: >= 0 } job) continue;
                var t = r.TakeJob(r.Settle(0), job); if (t == null) continue; tried++; r.StepDay();
                Assert.DoesNotContain(r.Souls, p => p.Alive && p.Doing == Doing.Build && p.For == job.Client && p.Family != job.Client); r.GiveUp(t);
            }
        Assert.True(tried > 0);
    }
}
