using LivingWorld.Sim;
namespace LivingWorld.Tests;

public class Homes
{
    static readonly World W = new(new WorldOptions { Seed = 5 });
    static readonly Job[] Trades = { Job.None, Job.Farmer, Job.Smith, Job.Baker, Job.Healer, Job.Carter, Job.Miner };
    static Needs Family(int n) => new(n * 7919 + 13, 1 + n % 7, Trades[n % Trades.Length], 9000 + n * 977L % 55_000);
    /// <summary>All the room a house can have, and what is left to somebody in a crowded row.</summary>
    static readonly Pitch Ample = new(default, -2, 4, 4);
    static Pitch Tight(int n) => new(default, -(n % 3), 2 + n % 3 / 2, 2 + n % 4 % 3);
    static Role RoleOf(Laid p) => Lots.PartOf(p.Piece)!.Role;

    [Fact]
    public void Every_house_they_draw_stands_by_the_rules_a_player_builds_by()
    {
        for (int n = 0; n < 400; n++)
        {
            var on = n % 2 == 0 ? Ample : Tight(n); var d = Architect.For(Family(n), on); var plan = Architect.Draw(d, out int shell);
            // Put up again on open ground, in the same order: nothing is refused.
            var lots = new Lots();
            foreach (var p in plan)
            {
                var part = Lots.PartOf(p.Piece); Assert.NotNull(part);
                Assert.True(lots.Put(new Aim(part!, null, p.X, p.Y, p.Z, p.Turn, p.Floor ?? 0), snug: true), $"{d}: {p}");
                Assert.True(Math.Abs(p.X) <= 4.01 && Math.Abs(p.Z) <= 4.01, $"{d}: {p} is off the plot");
                Assert.True(p.X >= on.Left * 2 - 0.01 && p.X <= (on.Left + on.Wide) * 2 + 0.01 && p.Z >= 4 - 2 * on.Deep - 0.01, $"{d}: {p} is on a neighbour's ground, off {on}");
            }
            var door = plan[..shell].First(p => p.Piece.Contains("_door") && p.Y == 0 && p.Z == 4);
            // Nothing stands in the way of somebody coming in.
            Assert.DoesNotContain(plan[shell..], p => p.Y == 0 && Math.Abs(p.X - door.X) < 0.9 && p.Z > 2);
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
        var shapes = Enumerable.Range(0, 400).Select(n => Architect.For(Family(n), Ample)).Select(d => (d.Wide, d.Storeys, d.Behind)).ToList();
        Assert.True(shapes.Distinct().Count() >= 8);
        Assert.True(shapes.GroupBy(s => s).Max(g => g.Count()) < 200);
        var poor = Architect.For(new Needs(1, 6, Job.None, 5000), Ample); var rich = Architect.For(new Needs(1, 6, Job.None, 60_000), Ample);
        Assert.True(rich.Beds > poor.Beds && Architect.Cost(rich) > Architect.Cost(poor));
    }

    static void BuildAll(House h, bool lived)
    {
        for (int i = 0; i < 2000 && !h.Complete; i++) { h.Planks += h.PlanksWanted(1); h.Build(1, lived); }
    }

    [Fact]
    public void A_house_goes_up_one_piece_at_a_time_and_only_from_planks_on_the_plot()
    {
        var h = new House(); h.Begin(Architect.For(Family(6), Ample));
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
            var d = Architect.For(new Needs(n * 31, 2, Job.None, 20_000), Ample);
            if (Architect.Larger(d, new Needs(n * 31, 6, Job.None, 60_000), Ample) is not { } larger) continue;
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
    [Fact]
    public void A_house_refitted_for_a_trade_is_done_when_nothing_is_left_to_do()
    {
        int same = 0, differs = 0;
        for (int n = 0; n < 60; n++)
        {
            var d = Architect.For(new Needs(n * 31, 1 + n % 5, Job.None, 12_000 + n * 800), Ample); var refit = d with { Trade = n % 2 == 0 ? Job.Smith : Job.Shoemaker };
            var was = Architect.Draw(d, out _).Order(Order).ToArray(); var drawn = Architect.Draw(refit, out _).Order(Order).ToArray();
            var h = new House { Stage = House.Finished, Design = d }; Assert.True(h.Complete); h.Redraw(refit); Assert.Equal(refit, h.Design); Assert.Equal(House.Finished, h.Stage);
            if (was.SequenceEqual(drawn))
            {
                // A small house has no room for a bench: the drawing is the one that stands, and there is nothing to wait for.
                same++; Assert.True(h.Complete, $"{refit} draws nothing new and is not done"); Assert.Equal(0, h.PlanksWanted(1000)); Assert.Equal(0, h.Build(1, true)); Assert.Equal(drawn, h.Standing().Order(Order).ToArray());
            }
            else
            {
                // Where there is room, the bench is work and planks like anything else, and then it is done.
                differs++; Assert.False(h.Complete); for (int i = 0; i < 200 && !h.Complete; i++) { h.Planks += h.PlanksWanted(1); h.Build(1, true); }
                Assert.True(h.Complete); Assert.Equal(drawn, h.Standing().Order(Order).ToArray());
            }
            // Drawn again as it is, a house is as done as it was.
            h.Redraw(h.Design); Assert.True(h.Complete);
        }
        Assert.True(same > 5, $"only {same} houses without room for a bench"); Assert.True(differs > 5, $"only {differs} houses with room for one");
    }
    [Fact]
    public void A_low_house_with_a_bench_grows_by_two_steps_at_once_where_one_makes_no_room()
    {
        int low = 0;
        for (int n = 0; n < 80; n++)
        {
            var d = Architect.For(new Needs(n * 31, 2, Job.None, 9_000 + n * 150), new Pitch(default, -2 + n % 3, 2, 4)) with { Trade = Job.Smith }; if (d.Storeys != 1 || d.Wide != 2 || d.Behind != Behind.Nothing) continue;
            // One floor more, or one bay more, sleeps nobody more while the bench takes the room: only both together do.
            low++; var larger = Architect.Larger(d, new Needs(n * 31, 5, Job.Smith, 60_000), Ample);
            Assert.True(larger != null, $"{d} cannot grow"); Assert.True(larger!.Value.Beds > d.Beds); Assert.Equal(2, larger.Value.Storeys); Assert.True(larger.Value.Wide == 3 || larger.Value.Behind != Behind.Nothing);
            var h = new House { Stage = House.Finished, Design = d }; Assert.Equal(d.Beds, h.Beds); h.Redraw(larger.Value);
            // While it is added to they sleep in the beds it had: the new ones are there with the last piece.
            for (int i = 0; i < 2000 && !h.Complete; i++) { Assert.Equal(d.Beds, h.Beds); h.Planks += h.PlanksWanted(1); h.Build(1, true); Assert.Equal(House.Finished, h.Stage); }
            Assert.True(h.Complete); Assert.Equal(larger.Value.Beds, h.Beds); Assert.Equal(Architect.Draw(larger.Value, out _).Order(Order).ToArray(), h.Standing().Order(Order).ToArray());
            // On ground with room for neither a bay nor anything behind, there is nothing to be done, as before.
            Assert.Null(Architect.Larger(d, new Needs(n * 31, 5, Job.Smith, 60_000), new Pitch(default, d.Left, 2, 2)));
        }
        Assert.True(low > 3, $"only {low} low houses two bays wide");
    }
    static readonly Comparer<Laid> Order = Comparer<Laid>.Create((a, b) => (a.Piece, a.X, a.Y, a.Z, a.Turn).CompareTo((b.Piece, b.X, b.Y, b.Z, b.Turn)));

    [Fact]
    public void Fire_takes_the_roof_and_builders_put_back_what_is_gone()
    {
        var h = new House { Stage = House.Finished, Design = Architect.For(Family(9), Ample) }; int all = h.Standing().Count; var rng = new Rng(4);
        h.Burn(c => rng.Chance(c));
        Assert.True(h.Stage < House.Finished && h.Standing().Count < all * 0.8 && h.Standing().Count > all * 0.1);
        BuildAll(h, false);
        Assert.Equal((House.Finished, all), (h.Stage, h.Standing().Count));
    }

    [Fact]
    public void Families_build_up_against_each_other_and_leave_everyone_a_way_out()
    {
        var homes = W.Ground.Homes;
        Assert.Equal(W.Houses.Count, homes.Count);
        Assert.Equal(homes.OrderBy(h => h.Place.At.X).ToArray(), W.Houses.Select(h => h.Pitch).OrderBy(h => h.Place.At.X).ToArray());
        int byPath = 0, joined = 0;
        for (int i = 0; i < homes.Count; i++)
        {
            var h = homes[i]; var at = h.Middle;
            Assert.True(TownPlan.Radius(at) < TownPlan.WallAt(Map.Bearing(at)) - 9); Assert.Null(TownPlan.LandmarkAt(at, 0));
            // Hardly room for a cat between it and somebody else's side wall.
            bool against = false;
            foreach (var q in homes)
            {
                if (q == h || Map.Distance(q.Middle, at) > 20) continue;
                foreach (var z in new[] { h.Of(h.Middle).Z, 3.5 }) foreach (var side in new[] { h.Left * 2 - 1.0, (h.Left + h.Wide) * 2 + 1.0 }) if (q.Covers(h.On(side, z))) against = true;
                for (double x = h.Left * 2 + 0.3; x < (h.Left + h.Wide) * 2; x += 0.7) for (double z = 4.3 - 2 * h.Deep; z < 4; z += 0.7) Assert.False(q.Covers(h.On(x, z)), $"home {i} overlaps another");
                Assert.False(q.Covers(h.Door), $"somebody has built on the doorstep of home {i}");
            }
            if (against) joined++;
            for (double m = 1.5; m <= 6; m += 1.5) if (W.Ground.WearAt(h.On(0, 4 + m)) > 0.1) { byPath++; break; }
        }
        Assert.True(joined > homes.Count * 0.7, $"{joined} of {homes.Count} against a neighbour");
        Assert.True(byPath > homes.Count * 0.7, $"{byPath} of {homes.Count} by a path");
        // And from every door there is a way to the market.
        foreach (var h in homes.Where((_, i) => i % 10 == 0)) Assert.True(W.Ground.Way(h.Place.At, TownPlan.Stalls[0].Front, 1).Count > 3, $"no way from {h}");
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
        foreach (var h in w.Houses) Assert.Equal((h.Pitch.Place, h.Complete ? null : (int?)h.Standing().Count), (f.Homes[h.Id].Place, f.Homes[h.Id].Standing?.Length));
        Assert.Contains(f.Homes, h => h.Standing is { Length: > 0 });
    }
}
