using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Help at a player's bench, and the watering of their oxen: both cost somebody part of a day.</summary>
public class Help
{
    static void Fill(Settler who, Ware w, int n) { while (n > 0 && who.Take(w, n) is > 0 and var k) n -= k; }

    [Fact]
    public void AVillagerWorksADayAtTheBenchForWhatTheyAskWithWhatLiesThere()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(200); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var who = r.Settle(50_000); Bench? x = null; Point at = default;
        for (int i = 0; i < 400 && x == null; i++) { at = new Point(s.Centre.X + (8 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (8 + i * 0.2) * Math.Sin(i * 2.4)); x = r.BeginShop(who, at, Job.Weaver); }
        Assert.NotNull(x); Fill(who, Ware.Plank, 10); Fill(who, Ware.Iron, 1); Fill(who, Ware.Hammer, 1); for (int d = 0; d < 20 && !x!.Gear.Ready; d++) { while (r.WorkShop(who, at).Done) { } Fill(who, Ware.Bread, 2); r.StepDay(); }
        Assert.True(x!.Gear.Ready); void Morning() { Fill(who, Ware.Bread, 2); r.StepDay(); }
        // Nothing asked, nobody comes. Asked from somewhere else, nothing happens.
        Morning(); Assert.Equal(-1, x.Hand); long asks = r.HandAsks(x); Assert.True(asks > 0); Assert.False(r.SeekHand(who, new(at.X + 30, at.Y), asks)); Assert.True(r.SetShop(who, at, true)); Assert.True(r.SeekHand(who, at, asks * 2));
        // Nothing to work with.
        Morning(); Assert.Equal(-1, x.Hand); Assert.Contains("wool", x.Word);
        Fill(who, Ware.Wool, 12); Assert.Equal(12, r.LayBy(who, at, Ware.Wool, 12)); Assert.Equal(0, who.Has(Ware.Wool)); Assert.True(r.WorkLaidBy(x) > 1);
        // Nothing to pay them from.
        Morning(); Assert.Equal(-1, x.Hand); Assert.Contains("till", x.Word);
        Assert.Equal(5000, r.FillTill(who, at, 5000)); Assert.Equal(0, r.FillTill(who, new(at.X + 30, at.Y), 100)); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // Now somebody comes, is paid out of the till, and what they make stays by the bench.
        int wool = x.Has(Ware.Wool); double worn = x.Gear.Worn; r.SeekHand(who, at, r.HandAsks(x) * 2); Morning(); Assert.Equal(r.Day - 1, x.HandOn); var p = r.Souls[x.Hand]; long most = x.Most;
        Assert.InRange(x.HandPaid, 1, most); Assert.Equal(5000 - x.HandPaid, x.Till); Assert.True(x.Has(Ware.Cloth) > 0, x.Word); Assert.True(x.Has(Ware.Wool) < wool); Assert.True(x.Gear.Worn > worn); Assert.Contains(p.Name, x.Word);
        Assert.True(p.SkillAt(Job.Weaver) > 0.6); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // For next to nothing nobody leaves their own work.
        r.SeekHand(who, at, 1); long till = x.Till; Morning(); Assert.NotEqual(r.Day - 1, x.HandOn); Assert.Equal(till, x.Till); Assert.Contains("Nobody came for", x.Word);
        // What is in the till goes with them when they give the workshop up.
        long had = who.Coins; r.LeaveShop(x); Assert.Equal(had + till, who.Coins); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void OnesOwnOxenAreLedToWaterByOneselfOrByANeighbourForPay()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(6 * World.DaysPerYear + 1); int seen = 0;
        foreach (var s in r.Places.Where(s => s.Living).ToList())
        {
            var who = r.Settle(100_000); who.Take(Ware.Beast, 4); if (r.TurnOut(who, s.Centre, 4) < 4) continue; var h = r.HoldingOf(who)!; if (!r.BreakIn(who, s.Centre) || !r.BreakIn(who, s.Centre)) continue; Assert.Equal(2, h.Oxen);
            // Nobody has seen them about: a neighbour leads the oxen with their own, and wants paying for it.
            Fill(who, Ware.Bread, 4); long had = who.Coins; r.StepDay(); Assert.NotEqual(Spring.None, h.WaterFrom); Assert.InRange(h.Watering, 0.0005, 0.5); Assert.False(h.Led); Assert.True(who.Coins < had || h.Owes > 0); Assert.Equal(0, h.OxenDry);
            // About, and with the day to spare, it is their own walk and comes off their own day.
            Fill(who, Ware.Bread, 4); r.Drink(who, h.At); double owed = h.Owes; had = who.Coins; r.StepDay(); Assert.True(h.Led); Assert.Equal(h.Watering, Settler.ADay - who.DayLeft(r.Day - 1), 6);
            // About, but the day is spent: the neighbour again.
            Fill(who, Ware.Bread, 4); r.Drink(who, h.At); r.BreakIn(who, s.Centre); r.Unyoke(who, s.Centre); r.BreakIn(who, s.Centre); r.Unyoke(who, s.Centre); r.BreakIn(who, s.Centre); r.Unyoke(who, s.Centre); r.BreakIn(who, s.Centre); r.Unyoke(who, s.Centre); r.BreakIn(who, s.Centre); r.Unyoke(who, s.Centre); r.BreakIn(who, s.Centre); Assert.True(who.DayLeft(r.Day) < 0.01); r.StepDay(); Assert.False(h.Led);
            Assert.Equal(r.CoinsBrought, r.CountCoins()); seen++;
        }
        Assert.True(seen > 0, "no village took the beasts");
    }
}
