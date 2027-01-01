using LivingWorld.Sim;
namespace LivingWorld.Tests;

/// <summary>What a player could work towards: read off what they have and have done, and nothing else.</summary>
public class Longer
{
    static Ambition Of(Realm land, Settler me, Point at, string id) => land.Ambitions(me, at).Single(a => a.Id == id);

    [Fact]
    public void A_roof_of_ones_own_goes_from_timber_to_a_night_at_home_and_can_be_lost()
    {
        var land = new Realm(new RealmOptions { Seed = 1 }); land.RunDays(60); var s = land.Places.First(p => p.Living); var me = land.Settle(500); var at = s.Centre;
        Assert.All(land.Ambitions(me, at), a => { Assert.Equal(0, a.Steps); Assert.NotNull(a.Next); }); Assert.Equal(9, land.Ambitions(me, at).Count);
        me.Take(Ware.Plank, Realm.PlanksForAHut / 2); var roof = Of(land, me, at, "roof"); Assert.Equal(0, roof.Steps); Assert.InRange(roof.Part, 0.05, 0.15); me.Take(Ware.Plank, Realm.PlanksForAHut); Assert.Equal(1, Of(land, me, at, "roof").Steps);
        Point c = default; for (int i = 0; i < 900; i++) { double w = s.Streets.Reach + 30 + i * 0.2; var p = new Point(Math.Round((at.X + w * Math.Cos(i * 2.4)) / 2) * 2 + 1, Math.Round((at.Y + w * Math.Sin(i * 2.4)) / 2) * 2 + 1); if (land.WhyNotBuild(me, p) == null && land.WhyNotBuild(me, new(p.X, p.Y + 2)) == null) { c = p; break; } }
        var d = new Point(c.X, c.Y + 2);
        var floor = new[] { c, d };
        (Point, Point)[] walls = { (c, new(c.X + 2, c.Y)), (c, new(c.X - 2, c.Y)), (d, new(d.X + 2, d.Y)), (d, new(d.X - 2, d.Y)), (d, new(d.X, d.Y + 2)) };
        (Point, Point)[] door = { (c, new(c.X, c.Y - 2)) };
        land.SetBuilt(me, floor, walls, null, Array.Empty<Point>()); Assert.Equal("Four walls and a door", Of(land, me, at, "roof").Next!.Value.What);
        land.SetBuilt(me, floor, walls, door, Array.Empty<Point>()); Assert.Equal("A roof over it", Of(land, me, at, "roof").Next!.Value.What);
        land.SetBuilt(me, floor, walls, door, floor); Assert.Equal("A bed in it", Of(land, me, at, "roof").Next!.Value.What);
        me.Take(Ware.Hammer, 1); me.Take(Ware.Cloth, 2); me.Take(Ware.Plank, 6); Assert.Null(land.WhyNoBed(me, d)); Assert.NotNull(land.MakeBed(me, d)); Assert.Equal("A night slept at home", Of(land, me, at, "roof").Next!.Value.What);
        // The roof comes off again, and it says so.
        land.SetBuilt(me, floor, walls, door, Array.Empty<Point>()); Assert.Equal("A roof over it", Of(land, me, at, "roof").Next!.Value.What);
    }

    [Fact]
    public void What_was_done_is_remembered_and_kept_with_the_land_and_reading_it_changes_nothing_in_it()
    {
        var land = new Realm(new RealmOptions { Seed = 2, Wolves = true }); var frames = new RealmFrames(land); frames.Skip(24 * 60); var at = land.Places.First(p => p.Living).Centre; var me = land.Settle(500);
        var boar = land.Tracks(at, 12, 1500)!.Value; land.Kill(me, boar.Id); land.Kill(me, land.Packs[0].Wolves[0].Id); me.Practise(Arm.Spear, 0.9); me.Practise(Arm.Spear, 0.9);
        var feared = Of(land, me, at, "feared"); Assert.Equal(new[] { false, true, true, false, true }, feared.Rungs.Select(r => r.Done)); Assert.Equal("feared", Realm.Foremost(land.Ambitions(me, at), me)!.Id);
        land.SetHeart(me, "land"); Assert.Equal("land", Realm.Foremost(land.Ambitions(me, at), me)!.Id);
        var kept = Keeping.Read(Keeping.Write(new Kept { Land = frames, You = me })); var you = kept.You!; Assert.Equal("land", you.HeartOn); Assert.Equal(feared.Rungs.Select(r => r.Done), Of(kept.Land.Realm, you, at, "feared").Rungs.Select(r => r.Done));
        // One land is asked every day and the other never.
        for (int d = 0; d < 20; d++) { land.Ambitions(me, at); frames.Skip(24); kept.Land.Skip(24); } Assert.Equal(land.People, kept.Land.Realm.People); Assert.Equal(land.CountCoins(), kept.Land.Realm.CountCoins()); Assert.Equal(land.Families.Select(f => f.Coins), kept.Land.Realm.Families.Select(f => f.Coins));
        land.SetHeart(me, "land"); Assert.Equal("", me.HeartOn);
    }
}

/// <summary>Planks split by hand, and houses there is a plan for.</summary>
public class ByHand
{
    [Fact]
    public void A_day_splits_so_many_logs_and_no_more()
    {
        var land = new Realm(new RealmOptions { Seed = 1 }); var me = land.Settle(0); me.Take(Ware.Log, 20); int planks = 0; while (land.Cleave(me).Done) planks++;
        Assert.Equal(Realm.CleavesADay * (int)Settler.ADay, planks); Assert.Equal(planks, me.Has(Ware.Plank)); Assert.Equal(20 - planks, me.Has(Ware.Log)); Assert.NotNull(land.WhyNotCleave(me)); land.StepDay(); Assert.True(land.Cleave(me).Done);
    }

    [Fact]
    public void Every_plan_goes_together_whichever_way_it_is_turned_and_is_shut_in()
    {
        foreach (var plan in HousePlan.All)
            for (int turns = 0; turns < 4; turns++)
            {
                var lots = new Lots(); var (x, z) = plan.MiddleAt(40.3f, -17.2f); foreach (var p in plan.At(x, z, turns)) Assert.True(lots.Put(lots.AimAt(Lots.PartOf(p.Piece)!, p.X, p.Z, p.Floor, p.Turns), true), $"{plan.Id} turned {turns}: {p}");
                int squares = plan.Pieces.Count(p => p.Piece.StartsWith("floor")); Assert.Equal(squares, Realm.RoofsIn(lots.All).Length); Assert.Equal(squares == 1 ? 4 : 8, Lots.Shut(lots.All).Length + Realm.DoorsIn(lots.All).Length);
            }
    }
}
