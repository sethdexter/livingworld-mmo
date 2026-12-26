using LivingWorld.Sim;
namespace LivingWorld.Tests;

/// <summary>Finding land to plough, and letting the days go by while it grows.</summary>
public class Plots
{
    static Realm Grown(int seed, int years) { var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(years * World.DaysPerYear); return r; }

    [Fact]
    public void Ground_that_is_offered_can_be_had_and_asking_changes_nothing()
    {
        foreach (int seed in new[] { 1, 2, 3 })
        {
            var land = new RealmFrames(Grown(seed, 6)); var r = land.Realm; var me = r.Settle(5000); string was = Keeping.Write(new Kept { Land = land, You = me }).ToString()!; int offered = 0;
            foreach (var s in r.Places.Where(p => p.Living))
            {
                for (double x = -300; x <= 300; x += 30) for (double y = -300; y <= 300; y += 30) r.GroundAt(me, new(s.Centre.X + x, s.Centre.Y + y));
                if (r.LandFor(me, s.Centre) is not { } to) continue; offered++; var g = r.GroundAt(me, to.At); Assert.Null(g.No); Assert.Equal(to.Price, g.Price); Assert.InRange(to.Size, 0.03, 2.5); Assert.InRange(to.Brings, 5, 900); Assert.Equal(4, to.Edge.Length);
            }
            Assert.True(offered > 0); Assert.Equal(was, Keeping.Write(new Kept { Land = land, You = me }).ToString());
            foreach (var s in r.Places.Where(p => p.Living).ToList()) { var who = r.Settle(5000); if (r.LandFor(who, s.Centre) is not { } to) continue; var x = r.TakeGround(who, to.At); Assert.NotNull(x); Assert.InRange(x!.Size, to.Size * 0.99, to.Size * 1.01); Assert.Equal(5000 - to.Price, who.Coins); }
        }
    }

    [Fact]
    public void Somebody_who_lets_the_days_go_by_looks_up_when_the_corn_wants_them_or_the_food_runs_out()
    {
        var land = new RealmFrames(Grown(1, 6)); var r = land.Realm; var me = r.Settle(5000); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var x = r.TakeGround(me, r.LandFor(me, s.Centre)!.Value.At)!; me.Take(Ware.Tool, 1); me.Take(Ware.Grain, 90);
        Assert.Contains(r.LandAsks(me)!.Value.What, new[] { "clear", "plough and sow" }); for (int d = 0; d < 28 && x.Sown < 1; d++) { while (r.TillHere(me, x.At).Done) { } r.StepDay(); }
        Assert.Equal(1, x.Sown, 3); Assert.Null(r.LandAsks(me)); string? why = null; for (int d = 0; d < 60 && why == null; d++) { r.StepDay(); why = r.LooksUp(me); } Assert.NotNull(why); Assert.True(me.DaysHungry == 0);
        me.Spend(Ware.Grain, me.Has(Ware.Grain)); Assert.Contains("eat", r.LooksUp(me));
    }

    [Fact]
    public void Half_a_strip_ploughed_looks_like_half_a_strip_ploughed_at_once()
    {
        var land = new RealmFrames(Grown(2, 6)); var r = land.Realm; var me = r.Settle(5000); var x = r.TakeGround(me, r.LandFor(me, r.Places.First(p => p.Living).Centre)!.Value.At)!; me.Take(Ware.Grain, 90); while (x.Rough > 0) { while (r.TillHere(me, x.At).Done && x.Rough > 0) { } if (x.Rough > 0) r.StepDay(); }
        var now = land.Next(); Assert.False(land.SeesFields(now)); r.StepDay(); Assert.True(r.TillHere(me, x.At).Done); Assert.InRange(x.Sown, 0.02, 0.9); Assert.True(land.SeesFields(now));
        var mine = now.Commons.SelectMany(c => c.Strips).Where(q => q.Family == -2).ToList(); Assert.Equal(2, mine.Count); Assert.Equal(1, mine[0].State); Assert.Equal(0, mine[1].State); Assert.Equal(mine[0].To, mine[1].From); Assert.Equal(x.Sown, (mine[0].To - mine[0].From) / (mine[1].To - mine[0].From), 2);
    }
}
