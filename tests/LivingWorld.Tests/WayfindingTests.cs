using LivingWorld.Sim;
namespace LivingWorld.Tests;

public class FindingTheirWay
{
    static readonly World W = Lived();
    static World Lived() { var w = new World(new WorldOptions { Seed = 3 }); w.RunDays(6); while (w.Hour != 10) w.StepHour(); return w; }
    static Point Home(int n) => TownPlan.Plots[(100 + n * 37) % 3000].At;

    [Fact]
    public void Ways_go_round_houses_and_through_gates()
    {
        int blocked = 0, seen = 0;
        for (int i = 0; i < 300; i++)
        {
            var to = i % 3 == 0 ? Home(i + 7) : i % 3 == 1 ? TownPlan.Stalls[i % TownPlan.Stalls.Length].Front : Map.Scatter(i, Map.Farms, 25);
            var way = W.Ground.Way(Home(i), to, i);
            Assert.Equal((Home(i), to), (way[0], way[^1]));
            for (int k = 3; k < way.Count - 2; k++)
            {
                seen++; if (!W.Ground.Open(Map.Between(way[k - 1], way[k], 0.5))) blocked++;
                if (TownPlan.InTown(way[k - 1]) != TownPlan.InTown(way[k])) Assert.Contains(TownPlan.Gates, g => TownPlan.FromLine(g, way[k - 1], way[k]) < 12);
            }
        }
        Assert.True(blocked < seen * 0.01, $"{blocked} of {seen}");
    }

    [Fact]
    public void Feet_make_paths_and_grass_takes_them_back()
    {
        var ground = Ground.Of(3440);
        Point a = new(-1500, 900), b = new(-1100, 1000), middle = Map.Between(a, b, 0.5);
        Assert.True(ground.WearAt(middle) < 0.05);
        for (int i = 0; i < 30; i++) ground.Walked(new() { a, b });
        float worn = ground.WearAt(middle);
        Assert.True(worn > 0.9);
        for (int i = 0; i < 60; i++) ground.Grow(3440);
        Assert.True(ground.WearAt(middle) < worn * 0.1);
    }

    [Fact]
    public void People_would_sooner_use_a_worn_path()
    {
        var ground = Ground.Of(3440);
        Point a = new(-1650, 700), b = new(-1000, 1000), by = new(-1330, 960);
        double Off(List<Point> way) => Enumerable.Range(1, way.Count - 1).Min(i => TownPlan.FromLine(by, way[i - 1], way[i]));
        double before = Off(ground.Way(a, b, 1));
        for (int i = 0; i < 40; i++) ground.Walked(new() { a, by, b });
        ground.Grow(3440);
        double after = Off(ground.Way(a, b, 1));
        Assert.True(after < 26 && after <= before, $"passes {before:0} m away before the path was there and {after:0} m after");
    }

    [Fact]
    public void Two_people_need_not_go_the_same_way()
    {
        int differ = 0;
        for (int i = 0; i < 60; i++) if (!W.Ground.Way(Home(i), Map.Market, 1).SequenceEqual(W.Ground.Way(Home(i), Map.Market, 2))) differ++;
        Assert.True(differ > 20, $"{differ} of 60");
    }

    [Fact]
    public void They_keep_away_from_a_gate_with_trolls_before_it()
    {
        Point home = TownPlan.InsideWall(0.05, 60), mine = Map.Mine;
        double Near(List<Point> way, Point gate) => Enumerable.Range(1, way.Count - 1).Min(i => TownPlan.FromLine(gate, way[i - 1], way[i]));
        Assert.True(Near(W.Ground.Way(home, mine, 1), TownPlan.EastGate) < 12);
        Assert.True(Near(W.Ground.Way(home, mine, 1, shun: 1), TownPlan.EastGate) > 12);
    }

    [Fact]
    public void They_stop_on_the_way_and_friends_who_meet_stand_together()
    {
        var w = new World(new WorldOptions { Seed = 5 }); w.RunDays(8); while (w.Hour != 9) w.StepHour();
        var frames = new FrameMaker(w); int stops = 0, met = 0;
        for (int h = 0; h < 8; h++)
        {
            var f = frames.Next();
            for (int i = 0; i < f.Count; i++)
            {
                var x = f.Walkers[i];
                if (x.Path == null || x.Look >= Look.Troll) continue;
                Assert.True(x.Start >= 0 && x.Stop <= 1.0001);
                if (x.Halts == null) continue;
                stops++;
                foreach (var halt in x.Halts) { x.At((halt.From + halt.Until) / 2, out _, out _, out bool moving); Assert.False(moving); }
                // What is seen and what the rules go by are the same.
                x.At(0.5, out var seen, out _, out _);
                if (Map.Distance(x.From, w.OutingOf(w.People[x.Id])!.Path[0]) < 0.01) Assert.True(Map.Distance(seen, w.PositionOf(w.People[x.Id], 0.5)) < 4);
                if (w.OutingOf(w.People[x.Id]) is { Met: >= 0 }) met++;
            }
        }
        Assert.True(stops > 500 && met > 40, $"{stops} stopped on the way, {met} to talk");
    }
}
