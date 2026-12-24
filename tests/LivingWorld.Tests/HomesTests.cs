using LivingWorld.Sim;
namespace LivingWorld.Tests;

public class Homes
{
    static readonly World W = new(new WorldOptions { Seed = 5 });
    static readonly Job[] Trades = { Job.None, Job.Farmer, Job.Smith, Job.Baker, Job.Healer, Job.Carter, Job.Miner };
    static Needs Family(int n) => new(n * 7919 + 13, 1 + n % 7, Trades[n % Trades.Length], 9000 + n * 977L % 55_000);
    static Role RoleOf(Laid p) => Lots.PartOf(p.Piece)!.Role;

    [Fact]
    public void Every_house_they_draw_stands_by_the_rules_a_player_builds_by()
    {
        for (int n = 0; n < 400; n++)
        {
            var d = Architect.For(Family(n)); var plan = Architect.Draw(d, out int shell);
            // Put up again on open ground, in the same order: nothing is refused.
            var lots = new Lots();
            foreach (var p in plan)
            {
                var part = Lots.PartOf(p.Piece); Assert.NotNull(part);
                Assert.True(lots.Put(new Aim(part!, null, p.X, p.Y, p.Z, p.Turn, p.Floor ?? 0)), $"{d}: {p}");
                Assert.True(Math.Abs(p.X) <= 4.01 && Math.Abs(p.Z) <= 4.01, $"{d}: {p} is off the plot");
            }
            Assert.Contains(plan[..shell], p => p.Piece.Contains("_door") && p.Y == 0 && p.Z == 4);
            Assert.Equal(d.Storeys - 1, plan.Count(p => RoleOf(p) == Role.Stairs));
            Assert.Equal(d.Beds, plan.Count(p => p.Piece == "bed"));
            Assert.Single(plan, p => RoleOf(p) == Role.Chimney);
            // Walls all the way round the ground floor.
            Assert.True(plan.Count(p => p.Y == 0 && RoleOf(p) == Role.Wall) >= 2 * d.Wide + 4);
        }
    }

    [Fact]
    public void Families_build_what_suits_them()
    {
        var shapes = Enumerable.Range(0, 400).Select(n => Architect.For(Family(n))).Select(d => (d.Wide, d.Storeys, d.Behind)).ToList();
        Assert.True(shapes.Distinct().Count() >= 8);
        Assert.True(shapes.GroupBy(s => s).Max(g => g.Count()) < 200);
        var poor = Architect.For(new Needs(1, 6, Job.None, 5000)); var rich = Architect.For(new Needs(1, 6, Job.None, 60_000));
        Assert.True(rich.Beds > poor.Beds && Architect.Cost(rich) > Architect.Cost(poor));
    }

    static void BuildAll(House h, bool lived)
    {
        for (int i = 0; i < 2000 && !h.Complete; i++) { h.Planks += h.PlanksWanted(1); h.Build(1, lived); }
    }

    [Fact]
    public void A_house_goes_up_one_piece_at_a_time_and_only_from_planks_on_the_plot()
    {
        var h = new House(); h.Begin(Architect.For(Family(6)));
        Assert.Empty(h.Standing());
        Assert.Equal(0, h.Build(5, false));             // no planks, no house
        int last = 0, used = 0;
        while (!h.Complete)
        {
            int bring = h.PlanksWanted(0.1); h.Planks += bring; used += bring;
            h.Build(0.1, false);
            int now = h.Standing().Count; Assert.InRange(now - last, 0, 3); last = now;
        }
        Assert.Equal(House.Finished, h.Stage);
        Assert.Equal(Architect.Draw(h.Design, out _).Sum(p => Lots.PartOf(p.Piece)!.Planks), used - h.Planks);
    }

    [Fact]
    public void Adding_to_a_house_leaves_the_rest_of_it_standing()
    {
        int grew = 0;
        for (int n = 0; n < 60; n++)
        {
            var d = Architect.For(new Needs(n * 31, 2, Job.None, 20_000));
            if (Architect.Larger(d, new Needs(n * 31, 6, Job.None, 60_000)) is not { } larger) continue;
            grew++;
            var h = new House { Stage = House.Finished, Design = d }; int before = h.Standing().Count(p => p.Y == 0);
            h.Redraw(larger);
            int low = before;
            for (int i = 0; i < 2000 && !h.Complete; i++) { h.Planks += h.PlanksWanted(1); h.Build(1, true); low = Math.Min(low, h.Standing().Count(p => p.Y == 0)); Assert.Equal(House.Finished, h.Stage); }
            Assert.True(h.Complete);
            Assert.True(low > before / 2, $"{d} to {larger}: {before} pieces on the ground floor, {low} at the worst");
            Assert.Equal(Architect.Draw(larger, out _).Order(Order).ToArray(), h.Standing().Order(Order).ToArray());
        }
        Assert.True(grew > 40);
    }
    static readonly Comparer<Laid> Order = Comparer<Laid>.Create((a, b) => (a.Piece, a.X, a.Y, a.Z, a.Turn).CompareTo((b.Piece, b.X, b.Y, b.Z, b.Turn)));

    [Fact]
    public void Fire_takes_the_roof_and_builders_put_back_what_is_gone()
    {
        var h = new House { Stage = House.Finished, Design = Architect.For(Family(9)) }; int all = h.Standing().Count; var rng = new Rng(4);
        h.Burn(c => rng.Chance(c));
        Assert.True(h.Stage < House.Finished && h.Standing().Count < all * 0.8 && h.Standing().Count > all * 0.1);
        BuildAll(h, false);
        Assert.Equal((House.Finished, all), (h.Stage, h.Standing().Count));
    }

    [Fact]
    public void Families_settle_by_paths_with_room_between_them()
    {
        var homes = W.Ground.Homes;
        Assert.Equal(W.Houses.Count, homes.Count);
        int byPath = 0, reached = 0;
        for (int i = 0; i < homes.Count; i++)
        {
            var h = homes[i];
            Assert.Equal(h, W.PlotOf(W.Houses[i]));
            Assert.True(TownPlan.Radius(h.At) < TownPlan.WallAt(Map.Bearing(h.At)) - 10); Assert.Null(TownPlan.LandmarkAt(h.At, 0));
            for (int k = i + 1; k < homes.Count; k++) Assert.True(Map.Distance(h.At, homes[k].At) >= 9.2, $"homes {i} and {k} overlap");
            for (int m = 7; m <= 14; m++) if (W.Ground.WearAt(new(h.At.X + m * Math.Cos(h.Facing), h.At.Y + m * Math.Sin(h.Facing))) > 0.1) { byPath++; break; }
            // Nobody has built on anybody's doorstep.
            Point door = new(h.At.X + 6.5 * Math.Cos(h.Facing), h.At.Y + 6.5 * Math.Sin(h.Facing));
            bool clear = true;
            foreach (var q in homes)
            {
                double dx = door.X - q.At.X, dy = door.Y - q.At.Y, cos = Math.Cos(q.Facing), sin = Math.Sin(q.Facing);
                if (Math.Abs(dx * cos + dy * sin) < 5 && Math.Abs(dy * cos - dx * sin) < 5) clear = false;
            }
            if (clear) reached++;
        }
        Assert.True(byPath > homes.Count * 0.85, $"{byPath} of {homes.Count} by a path");
        Assert.True(reached == homes.Count, $"{reached} doorsteps are clear");
    }

    [Fact]
    public void The_town_goes_on_building()
    {
        var w = new World(new WorldOptions { Seed = 8 }); var maker = new FrameMaker(w);
        var before = w.Houses.Select(h => h.Design).ToArray();
        w.RunDays(60);
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
        Assert.Contains(w.Houses.Take(before.Length), h => h.Design != before[h.Id] && h.Design.Beds > before[h.Id].Beds);        // somebody added to theirs
        var f = maker.Next();
        Assert.Equal(w.Houses.Count, f.Homes.Length);
        foreach (var h in w.Houses) Assert.Equal((h.Place, h.Complete ? null : (int?)h.Standing().Count), (f.Homes[h.Id].Place, f.Homes[h.Id].Standing?.Length));
        Assert.Contains(f.Homes, h => h.Standing is { Length: > 0 });
    }
}
