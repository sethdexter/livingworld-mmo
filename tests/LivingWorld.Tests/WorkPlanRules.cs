using LivingWorld.Sim;

public class WorkPlanRules
{
    [Fact]
    public void WorkPiecesAreTheWorkSectionAndStalls()
    {
        Assert.True(Realm.IsWorkPiece("market_stall_red")); Assert.True(Realm.IsWorkPiece("workbench")); Assert.True(Realm.IsWorkPiece("plank_stack")); Assert.False(Realm.IsWorkPiece("wall_timber"));
        var r = new Realm(new RealmOptions { Seed = 1 }); var who = r.Settle(2000);
        Assert.Equal(Job.Smith, Realm.ShopJob(who, "anvil")); Assert.Equal(Job.Smith, Realm.ShopJob(who, "forge")); Assert.Equal(Job.Weaver, Realm.ShopJob(who, "loom")); Assert.Null(Realm.ShopJob(who, "plank_stack"));
    }

    [Fact]
    public void AStallMayStandOnTheSquareAndNothingElse()
    {
        var r = new Realm(new RealmOptions { Seed = 1 }); r.RunDays(World.DaysPerYear * 2); var who = r.Settle(2000);
        var s = r.Places.First(p => p.Living && p.Market.Seat == p.Id);
        for (int i = 0; i < 400; i++)
        {
            double a = i * 2.399963, sq = s.Streets.SquareAt(a), rad = Math.Max(1.5, (sq - 0.5) * Math.Sqrt(i / 400.0)); var at = new Point(s.Centre.X + rad * Math.Cos(a), s.Centre.Y + rad * Math.Sin(a));
            if (r.WhyNoStallPlan(who, at) != null || r.WhyNotBuild(who, at, stall: true) != null) continue;      // the well keeps its room
            Assert.Contains("market place", r.WhyNotBuild(who, at)); 
            int before = r.Booths.Count; Assert.True(r.StallStands(who, at, 0)); Assert.Equal(before + 1, r.Booths.Count); Assert.True(r.Booths[^1].Stands); Assert.Equal(who, r.Booths[^1].Keeper);
            Assert.NotNull(r.WhyNoStallPlan(who, at)); return;
        }
        Assert.Fail("no free spot on the square");
    }

    [Fact]
    public void WithoutThePaperInTheBagTheMenuSaysWhoSellsIt()
    {
        var r = new Realm(new RealmOptions { Seed = 1 }); r.RunDays(World.DaysPerYear * 2); var who = r.Settle(2000);
        foreach (var s in r.Places.Where(p => p.Living))
            for (int i = 0; i < 40; i++)
            {
                var at = new Point(s.Centre.X + 12 + i * 3, s.Centre.Y + 12); if (r.LacksLeave(who, at) is not { } v) continue;
                var said = r.WhyNoPaper(who, at); Assert.NotNull(said); Assert.Contains("sells it", said); Assert.Contains(v.Name, said); return;
            }
        Assert.Fail("no village asks for leave");
    }
}
