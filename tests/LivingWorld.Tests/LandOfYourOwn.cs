using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>The player holds land and beasts in a village, by the rules everybody there lives by.</summary>
public class LandOfYourOwn
{
    static Realm Grown(int years, int seed = 3) { var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.RunDays(years * World.DaysPerYear); return r; }
    /// <summary>Takes a strip near a village, in or beside a field others plough if there is room, or else on new ground.</summary>
    static Croft? Takes(Realm r, Settler who, Settlement s, bool shared = false)
    {
        var all = new List<(Point At, Turf G)>(); void Look(Point p) { var g = r.GroundAt(who, p); if (g.No == null && (g.What is Footing.Free or Footing.Beside || g.What == Footing.New && !shared)) all.Add((p, g)); }
        foreach (var c in r.Commons.Where(c => Map.Distance(c.At, s.Centre) < 1200)) foreach (var x in c.Strips) foreach (double off in new[] { 0, -c.Broad, c.Broad }) { var (a, y) = c.Local(x.At); Look(c.On(a, y + off)); }
        for (int i = 0; i < 120; i++) { double a = i * 2.4, q = 80 + i * 5; Look(new(s.Centre.X + q * Math.Cos(a), s.Centre.Y + q * Math.Sin(a))); }
        foreach (var (p, g) in all.OrderBy(x => x.G.What == Footing.New).ThenBy(x => x.G.Price)) if (r.TakeGround(who, p) is { } x) return x; return null;
    }
    static Settlement Largest(Realm r) => r.Places.Where(s => s.Living).OrderByDescending(s => s.People).First();
    static void Season(Realm r, int day) { while (r.Day % World.DaysPerYear != day) r.StepDay(); }

    [Fact]
    public void AStripIsTakenPloughedSownAndReaped()
    {
        var r = Grown(6); Season(r, 1); var s = Largest(r); var who = r.Settle(20_000); who.Take(Ware.Sickle, 2); long coins = r.CountCoins() - r.CoinsBrought; var x = Takes(r, who, s)!; Assert.NotNull(x); Assert.Contains(x, r.HoldingOf(who)!.Strips); Assert.Equal(Footing.Yours, r.GroundAt(who, x.At).What); Assert.Contains(x, x.In.Strips); Assert.Equal(-1, x.Family); Assert.Equal(coins, r.CountCoins() - r.CoinsBrought);
        // No seed, no corn.
        while (x.Rough > 0) { if (!r.TillHere(who, x.At).Done) { who.Take(Ware.Bread, 3); r.StepDay(); } }
        if (r.Season != 0) return; r.StepDay(); Assert.False(r.TillHere(who, x.At).Done); Assert.Equal(0, x.Sown);
        var (seed, brings) = r.Grows(x); who.Take(Ware.Grain, seed + 20); int spells = 0, days = 0;
        while (x.Sown < 1 && days < 25) { if (r.TillHere(who, x.At).Done) spells++; else { who.Take(Ware.Bread, 3); r.StepDay(); days++; } }
        Assert.Equal(1, x.Sown, 3); Assert.InRange(who.Has(Ware.Grain) + r.HoldingOf(who)!.Has(Ware.Grain), 0, 21); Assert.True(spells + days >= 2, $"{spells} spells and {days} days");        // a small strip can be ploughed and sown before dark
        Season(r, 55); Assert.True(r.TillHere(who, x.At).Done); Assert.Equal(Footing.Yours, r.GroundAt(who, x.At).What);
        Season(r, 60); who.Take(Ware.Bread, 20); double before = r.HoldingOf(who)!.Has(Ware.Grain); for (days = 0; x.Reaped < 1 && days < 25;) if (!r.TillHere(who, x.At).Done) { who.Take(Ware.Bread, 3); r.StepDay(); days++; }
        double got = r.HoldingOf(who)!.Has(Ware.Grain) - before; Assert.InRange(got, brings * 0.3, brings * 1.5); Assert.True(got > seed);
        // It lies on the heap until they fetch it, and no more goes on the back than it can carry.
        Assert.Equal(0, r.PickUp(who, new(x.At.X + 900, x.At.Y), Ware.Grain, 5)); int took = r.PickUp(who, x.At, Ware.Grain, 10_000); Assert.True(took > 0); Assert.True(who.Weight <= who.Limit); Assert.Equal(coins, r.CountCoins() - r.CoinsBrought);
    }

    [Fact]
    public void OxenMakeTheFurrowGoQuickerAndNeighboursLendTheirs()
    {
        var r = Grown(8); Season(r, 1); int lent = 0; long asked = 0;
        foreach (var s in r.Places.Where(s => s.Living).ToList())
        {
            var who = r.Settle(100_000); if (Takes(r, who, s, true) is not { } x) continue; var h = r.HoldingOf(who)!; Assert.Equal(0, r.TeamOf(h)); double alone = r.DaysOn(h, x) - x.Rough; var loan = r.Lends(who, x); if (loan.Oxen <= 0) continue;
            long coins = r.CountCoins(), had = who.Coins; Assert.True(r.Borrow(who, x)); Assert.False(r.Borrow(who, x)); Assert.Equal(had - loan.Price, who.Coins); Assert.Equal(coins, r.CountCoins()); Assert.True(r.DaysOn(h, x) - x.Rough < alone); lent++; asked += loan.Price;
            // Bringing oxen of their own, they get the others' for less.
            who.Take(Ware.Beast, 4); if (r.TurnOut(who, x.At, 4) < 4) continue; Assert.True(r.BreakIn(who, x.At)); Assert.True(r.BreakIn(who, x.At)); Assert.False(r.BreakIn(who, x.At)); Assert.Equal(2, h.Oxen); Assert.True(r.Lends(who, x).Price <= loan.Price);
            r.StepDay(); Assert.True(r.TeamOf(h) < 2.01);
        }
        Assert.True(lent > 0, "nobody lent an ox"); Assert.True(asked > 0);
    }

    [Fact]
    public void BeastsGrazeWithTheVillagesAndCalveAndDie()
    {
        var r = Grown(6); Season(r, 0); var s = r.Places.Where(s => s.Living).OrderByDescending(s => s.Fat).First(); var who = r.Settle(50_000); for (int i = 0; i < 10; i++) { Assert.Equal(4, who.Take(Ware.Beast, 9)); Assert.Equal(0, who.Weight); Assert.Equal(4, r.TurnOut(who, s.Centre, 4)); }
        var h = r.HoldingOf(who)!; Assert.Equal(40, h.Beasts); double flock = s.Flock; r.StepDay(); Assert.True(s.Flock > flock + 30); r.RunDays(59);
        Assert.InRange(h.Beasts, 26, 75);      // where nobody herds, one in five strays in that time
        // Minding them brings the wool and the milk to one's own heap.
        who.Take(Ware.Bread, 40); who.Take(Ware.Crook, 1); for (int i = 0; i < 3; i++) { var did = r.Mind(who, r.Pasture(s.Id)!.Value); Assert.True(did.Done, did.Say); for (int k = 0; k < 3; k++) r.Mind(who, r.Pasture(s.Id)!.Value); r.StepDay(); } Assert.True(h.Has(Ware.Wool) + h.Has(Ware.Cheese) > 0);
        int had = h.Beasts; Assert.Equal(2, r.Lead(who, s.Centre, 2)); Assert.Equal(had - 2, h.Beasts); int meat = h.Has(Ware.Meat); Assert.True(r.Butcher(who, s.Centre)); Assert.True(h.Has(Ware.Meat) > meat); Assert.Equal(had - 3, h.Beasts);
    }

    [Fact]
    public void AShedOfYourOwnGoesUpByTheLoadOfPlanks()
    {
        var r = Grown(6); Season(r, 20); var s = Largest(r); var who = r.Settle(0); who.Take(Ware.Beast, 2); r.TurnOut(who, s.Centre, 2); var h = r.HoldingOf(who)!;
        Assert.Equal("You carry no planks.", r.ShedPlanks(who, s.Centre)); Assert.Null(r.ShedOf(who));
        who.Take(Ware.Plank, 40); r.ShedPlanks(who, s.Centre); var shed = r.ShedOf(who); Assert.NotNull(shed); Assert.False(shed!.Done); Assert.Equal(0, who.Has(Ware.Plank)); Assert.Equal(40, shed.Planks);
        who.Take(Ware.Plank, 40); r.ShedPlanks(who, s.Centre); Assert.True(shed.Done); Assert.Equal(2, who.Has(Ware.Plank));
        for (int i = 0; i < 40; i++) r.StepDay(); Assert.True(r.ShedOf(who) is { Done: true, Keeper: not null }); Assert.DoesNotContain(r.Families, f => f.Byre == shed);
    }

    [Fact]
    public void TheBeastsYouLeadAwayAreTheOnesThatStoodOnYourLand()
    {
        var r = Grown(6); Season(r, 20); var s = Largest(r); var who = r.Settle(0); who.Take(Ware.Beast, 4); r.TurnOut(who, s.Centre, 4); var h = r.HoldingOf(who)!;
        var stood = r.AnimalsOf(h).Select(a => a.Id).ToList(); Assert.Equal(4, stood.Count); Assert.Empty(r.AnimalsWith(who));
        Assert.Equal(2, r.Lead(who, s.Centre, 2)); var led = r.AnimalsWith(who).Select(a => a.Id).ToList(); Assert.Equal(2, led.Count); Assert.All(led, id => Assert.Contains(id, stood));
        Assert.Equal(2, r.AnimalsOf(h).Count); Assert.DoesNotContain(r.AnimalsOf(h), a => led.Contains(a.Id));
        r.StepDay(); Assert.True(led.OrderBy(i => i).SequenceEqual(r.AnimalsWith(who).Select(a => a.Id).OrderBy(i => i)), $"led {string.Join(",", led)} stood {string.Join(",", stood)} now with {string.Join(",", r.AnimalsWith(who).Select(a => a.Id))} at home {string.Join(",", r.AnimalsOf(h).Select(a => a.Id))} carries {who.Has(Ware.Beast)} herd {h.Beasts}");
    }

    [Fact]
    public void WhoCannotPayForHayLosesABeast()
    {
        var r = Grown(6); Season(r, 75); var s = r.Places.Where(s => s.Living && s.Fat > 0.65 && s.Flock > 10).OrderBy(s => s.Flock).First(); var who = r.Settle(0); for (int i = 0; i < 25; i++) { who.Take(Ware.Beast, 4); r.TurnOut(who, s.Centre, 4); }
        var h = r.HoldingOf(who)!; double owed = 0; bool took = false; for (int i = 0; i < 70 && !took; i++) { r.StepDay(); owed = Math.Max(owed, h.Owes); took |= h.Word.Contains("hay"); } Assert.True(owed > 0); Assert.True(took, $"owed {owed:0}, {h.Beasts} beasts");
    }

    [Fact]
    public void NeighboursWorkForAFairDaysPayAndNotForLess()
    {
        var r = Grown(6); Season(r, 1); var s = Largest(r); var who = r.Settle(200_000); var x = Takes(r, who, s)!; var h = r.HoldingOf(who)!; for (int i = 0; i < 2; i++) { who.Take(Ware.Grain, 60); r.PutDown(who, x.At, Ware.Grain, 60); }
        long coins = r.CountCoins(); r.FillPurse(who, 50_000); Assert.Equal(coins, r.CountCoins()); r.SeekHands(who, 3, 1); r.StepDay(); Assert.Equal(0, h.Came); Assert.Equal(0, x.Sown);
        who.Take(Ware.Beast, 2); int out_ = r.TurnOut(who, s.Centre, 2);      // with beasts on the grass, the first hand goes out with them
        r.SeekHands(who, 3, r.HandsAsk(s) * 3); long purse = h.Purse; int came = 0; double rough = x.Rough; for (int i = 0; i < 6; i++) { r.StepDay(); came += h.Came; } Assert.True(came > 0); Assert.True(out_ == 0 || r.HiredToHerd > 0); Assert.True(h.Purse < purse); Assert.True(x.Sown > 0 || x.Rough < rough);
        Season(r, 60); if (x.Sown > 0) { double grain = h.Has(Ware.Grain); for (int i = 0; i < 12; i++) r.StepDay(); Assert.True(x.Reaped > 0); Assert.True(h.Has(Ware.Grain) > grain); }
    }

    [Fact]
    public void AnOxDrawsWhatABackCannotCarry()
    {
        var r = Grown(4); var s = Largest(r); var who = r.Settle(1000); Assert.False(r.MakeCart(who)); who.Take(Ware.Plank, Realm.PlanksForACart); who.Take(Ware.Hammer, 1); Assert.True(r.MakeCart(who)); Assert.Equal(0, who.Has(Ware.Plank)); Assert.False(r.Hitch(who, s.Centre));
        // By the shafts it takes less and goes slowly, slower still with a full cart, wants no ox and gives none back; set down with more on it than a back carries, the rest stays on it where it stands.
        int bare = who.Limit; Assert.True(r.TakeShafts(who)); Assert.Equal(bare + Settler.ByHandOnTheCart, who.Limit); Assert.True(who.Swifter < 0); double empty = who.Swifter; Assert.False(r.Hitch(who, s.Centre));
        who.Take(Ware.Log, who.RoomFor(Ware.Log)); Assert.True(who.Weight > bare); Assert.True(who.Swifter < empty - 0.1); int logs = who.Has(Ware.Log); Assert.True(r.Unhitch(who, s.Centre)); Assert.Equal(bare, who.Limit); Assert.Equal(0, who.Swifter); Assert.True(who.Weight <= bare); var stands = r.CartOf(who)!; Assert.Equal(logs, stands.Has(Ware.Log) + who.Has(Ware.Log)); Assert.True(stands.Has(Ware.Log) > 0);
        Assert.False(r.TakeShafts(who, new(s.Centre.X + 20, s.Centre.Y))); Assert.True(r.TakeShafts(who, s.Centre)); Assert.Null(r.CartOf(who)); Assert.Equal(logs, who.Has(Ware.Log)); who.Spend(Ware.Log, logs); Assert.True(r.Unhitch(who, s.Centre));
        who.Take(Ware.Beast, 1); if (r.TurnOut(who, s.Centre, 1) == 0) return; Assert.Single(r.AnimalsOf(r.HoldingOf(who)!)); Assert.StartsWith("A ", r.TellsHerd(r.AnimalsOf(r.HoldingOf(who)!))); Assert.True(r.BreakIn(who, s.Centre)); int limit = who.Limit; Assert.True(r.Hitch(who, s.Centre)); Assert.Equal(limit + Settler.OnTheCart, who.Limit); Assert.InRange(who.Swifter, empty + 0.1, -0.1);       // an ox goes faster than a back, and slower than somebody free
        who.Take(Ware.Stone, 1000); Assert.True(who.Weight > limit); int stone = who.Has(Ware.Stone); Assert.True(r.Unhitch(who, s.Centre)); Assert.Equal(1, r.HoldingOf(who)!.Oxen); Assert.Equal(stone, who.Has(Ware.Stone) + r.CartOf(who)!.Has(Ware.Stone)); Assert.Equal(r.CartOf(who)!.Load > Settler.ByHandOnTheCart, !r.TakeShafts(who, s.Centre));
    }

    [Fact]
    public void LandLeftLyingIsLostAndNoMoreIsGivenThanCanBePloughed()
    {
        var r = Grown(5); Season(r, 1); var s = Largest(r); var who = r.Settle(1_000_000); int n = 0; string? no = null; while (n < 60 && Takes(r, who, s) != null) n++;
        Assert.InRange(n, 1, 59); var mine = r.HoldingOf(who)!.Strips; Assert.True(mine.Sum(x => x.Size * Croft.SowDays / 1.6) < 32, $"{n} strips, {mine.Sum(x => x.Size):0.0} acres");      // even with a full team, which does 1.6 of a spade's day, it is a spring's work
        for (int i = 0; i < 100 && no == null; i++) if (r.GroundAt(who, new(s.Centre.X + 100 + 8 * i, s.Centre.Y)) is { What: Footing.New } g) no = g.No; Assert.NotNull(no);
        var h = r.HoldingOf(who)!; r.RunDays(2 * World.DaysPerYear); Assert.Empty(h.Strips); Assert.DoesNotContain(r.Fields, x => x.Holder != null);
    }

    [Fact]
    public void ALandWithSomebodysFieldsAndBeastsIsKept()
    {
        var land = new RealmFrames(new Realm(new RealmOptions { Seed = 5 })); land.Skip(24 * World.DaysPerYear * 4 + 24); var r = land.Realm; var who = r.Settle(90_000); var s = Largest(r); var x = Takes(r, who, s); who.Take(Ware.Beast, 3); r.TurnOut(who, s.Centre, 3); r.SeekHands(who, 2, 500); r.FillPurse(who, 5000);
        var a = Keeping.Write(new Kept { Land = land, You = who }); var back = Keeping.Read(a); var h = back.Land.Realm.HoldingOf(back.You!)!; Assert.Equal(r.HoldingOf(who)!.Strips.Count, h.Strips.Count); Assert.Equal(r.HoldingOf(who)!.Beasts, h.Beasts);
        land.Skip(24 * 40); back.Land.Skip(24 * 40); Assert.Equal(Keeping.Write(new Kept { Land = land, You = who }), Keeping.Write(back)); Assert.NotNull(x); Assert.Contains(land.Next().Commons, c => c.Strips.Any(q => q.Family == -2));
    }
}
