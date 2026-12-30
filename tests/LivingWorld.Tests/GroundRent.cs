using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Ground somebody builds on inside a village costs what it costs the village to do without it.</summary>
public class GroundRent
{
    static IEnumerable<Point> Square(Point at, int side) { for (int x = 0; x < side; x++) for (int y = 0; y < side; y++) yield return new(Math.Round(at.X / 2) * 2 + 1 + 2 * x, Math.Round(at.Y / 2) * 2 + 1 + 2 * y); }
    static (Realm R, Settlement S) Grown() { var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(6 * World.DaysPerYear); return (r, r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First()); }
    /// <summary>A free patch of so many squares a side, as near the middle of the place as there is one.</summary>
    static Point[] Room(Realm r, Settler who, Settlement s, int side, double from = 10) => RoomIn(r, who, s, side, from) ?? throw new Exception("no room in the village");
    static Point[]? RoomIn(Realm r, Settler who, Settlement s, int side, double from = 10)
    {
        for (int i = 0; i < 600; i++) { var p = new Point(s.Centre.X + (from + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (from + i * 0.2) * Math.Sin(i * 2.4)); var all = Square(p, side).ToArray(); if (all.All(c => r.WhyNotBuild(who, c) == null && r.GroundRent(c) > 0) && r.WouldBeInTheWay(who, all) == null) return all; }
        return null;
    }
    /// <summary>Somebody come to a land with so many coins, a village of it where a patch of rented ground is free and in nobody's way, and the patch. How tight a village has built is its own history, so the first that has room serves.</summary>
    static (Realm R, Settlement S, Settler Who, Point[] Cells) WithRoom(long coins, int side)
    {
        foreach (int seed in new[] { 3, 1, 2 })
        {
            var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.RunDays(6 * World.DaysPerYear); var who = r.Settle(coins);
            foreach (var s in r.Places.Where(p => p.Living).OrderByDescending(p => p.People)) if (RoomIn(r, who, s, side) is { } cells) return (r, s, who, cells);
        }
        throw new Exception("no room in any village");
    }

    [Fact]
    public void GroundIsDearByTheWellCheapAtTheEdgeAndFreeBeyondTheLastHouse()
    {
        var (r, s) = Grown(); double reach = s.Streets.Reach; Point Out(double d) => new(s.Centre.X + d, s.Centre.Y);
        double near = r.GroundRent(Out(reach * 0.1)), edge = r.GroundRent(Out(reach * 0.9)); Assert.True(near > edge * 3 && edge > 0, $"{near:0.000} by the well, {edge:0.000} at the edge"); Assert.Equal(0, r.GroundRent(Out(reach + 30))); Assert.Equal(0, r.GroundRent(new(-9000, 0)));
        // A house's worth of ground by the well costs something a newcomer notices, and less than a day's pay.
        Assert.InRange(near * 16, 0.2, s.Market.DaysPay);
    }

    [Fact]
    public void TheVillageIsPaidByTheDayForWhatStandsOnItsGround()
    {
        var (r, s, who, cells) = WithRoom(5_000, 4); r.SetBuilt(who, cells); var st = r.SteadOf(who)!; who.Take(Ware.Bread, 30); long had = who.Coins, chest = s.Treasury; double asked = 0; int taxed = s.TaxedOn;
        for (int d = 0; d < 20; d++) { r.StepDay(); asked += st.Rent; if (s.TaxedOn == r.Day - 1 || s.TaxedOn == r.Day && s.TaxCalls.Count > 0) asked += taxed == s.TaxedOn ? 0 : s.TaxCalls.Where(c => c.Family < 0).Sum(c => c.Paid); taxed = s.TaxedOn; Assert.True(st.Rent > 0); }
        Assert.InRange(had - who.Coins, (long)asked - 1, (long)asked + 1); Assert.True(st.Owes < 1); Assert.True(asked >= 2, $"{asked:0.00} in 20 days"); Assert.DoesNotContain("owe", r.WhyNotBuild(who, cells[0]) ?? ""); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // Out beyond the houses the same building costs nothing.
        var far = Square(new(s.Centre.X + s.Streets.Reach + 200, s.Centre.Y), 4).ToArray(); r.SetBuilt(who, far); r.StepDay(); Assert.Equal(0, st.Rent, 9);
    }

    [Fact]
    public void WhoDoesNotPayBuildsNoMoreAndThenTheVillageHoldsItUntilTheyDo()
    {
        var (r, s, who, cells) = WithRoom(0, 4); r.SetBuilt(who, cells); var st = r.SteadOf(who)!; var next = Room(r, who, s, 1, 14).Single();
        int waited = 0; while (r.WhyNotBuild(who, next)?.Contains("owe") != true && waited < 400) { who.Take(Ware.Bread, 2); r.StepDay(); waited++; }
        Assert.InRange(waited, Realm.RentWaits, 399); Assert.Contains("owe", r.WhyNotBuild(who, next)); Assert.False(r.GroundHeld(who, cells[0])); Assert.Contains("owe", st.Word);
        // Further on they hold it: it cannot be pulled down, and the debt is not got rid of that way.
        int held = 0; while (!r.GroundHeld(who, cells[0]) && held < 600) { who.Take(Ware.Bread, 2); r.StepDay(); held++; }
        Assert.True(r.GroundHeld(who, cells[0])); Assert.Contains("holds", st.Word); r.SetBuilt(who, Array.Empty<Point>()); Assert.Equal(cells.Length, st.Cells.Count); Assert.Same(st, r.SteadOf(who));
        // Paid, it is theirs again.
        double owed = st.Owes; long chest = s.Treasury; r.Bring(who, (long)owed + 50); r.StepDay(); Assert.True(st.Owes < 1); Assert.True(s.Treasury >= chest + (long)owed - 1 || s.Treasury != chest); Assert.False(r.GroundHeld(who, cells[0])); Assert.DoesNotContain("owe", r.WhyNotBuild(who, next) ?? "");
        // A household that came to walk round it in those years is made good first: until then what was built is not forgotten.
        foreach (var h in st.Hinders.ToList()) { r.Bring(who, (long)h.Owed + 2); r.MakeGood(who, h.Family); }
        r.SetBuilt(who, Array.Empty<Point>()); if (r.SteadOf(who) != null) { r.StepDay(); r.SetBuilt(who, Array.Empty<Point>()); }
        Assert.Null(r.SteadOf(who)); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }
}
