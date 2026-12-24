using LivingWorld.Sim;

namespace LivingWorld.Tests;

public class TownLandmarks
{
    static double Far(Point a, Point b) => Map.Distance(a, b);

    [Fact]
    public void The_town_has_a_hall_a_chapel_towers_waystations_mills_and_barns()
    {
        int Count(string plan) => TownPlan.Landmarks.Count(m => m.Plan == plan);
        Assert.Equal((1, 1, TownPlan.Gates.Length + 2, 2, 3, 14), (Count("market_hall"), Count("chapel"), Count("watchtower"), Count("waystation"), Count("windmill"), Count("barn")));
        // Every one is built to a plan the art kit has.
        string kit = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "godot", "kit", "kit.json"));
        using var doc = System.Text.Json.JsonDocument.Parse(kit);
        var plans = doc.RootElement.GetProperty("plans").EnumerateObject().Select(p => p.Name).ToHashSet();
        Assert.All(TownPlan.Landmarks, m => Assert.Contains(m.Plan, plans));
        // No two stand in each other's way.
        for (int i = 0; i < TownPlan.Landmarks.Length; i++)
            for (int j = i + 1; j < TownPlan.Landmarks.Length; j++)
                Assert.True(Far(TownPlan.Landmarks[i].At, TownPlan.Landmarks[j].At) > TownPlan.Landmarks[i].Reach + TownPlan.Landmarks[j].Reach, $"{TownPlan.Landmarks[i]} and {TownPlan.Landmarks[j]}");
    }

    [Fact]
    public void No_house_plot_is_under_a_landmark_and_the_chapel_faces_the_market()
    {
        // A house reaches four and a half metres from the middle of its plot.
        Assert.All(TownPlan.Plots, plot => Assert.Null(TownPlan.LandmarkAt(plot.At, 4.5)));
        var chapel = TownPlan.Landmarks.Single(m => m.Plan == "chapel");
        var front = new Point(chapel.At.X + 30 * Math.Cos(chapel.Facing), chapel.At.Y + 30 * Math.Sin(chapel.Facing));
        Assert.True(TownPlan.Radius(front) < TownPlan.Radius(chapel.At) - 28);
        Assert.Null(TownPlan.LandmarkAt(new Point(0, 0)));
        var hall = TownPlan.Landmarks.Single(m => m.Plan == "market_hall");
        Assert.Equal("market_hall", TownPlan.LandmarkAt(hall.At)?.Plan);
        Assert.True(TownPlan.OnSquare(hall.At, -hall.Reach), "the hall stands on the open square");
    }

    [Fact]
    public void Landmarks_keep_off_the_streets_the_roads_and_the_wall()
    {
        var raidTurn = new Point(700, -800);
        var roads = new (Point A, Point B, double Mud)[]
        {
            (TownPlan.NorthGate, Map.NorthBridge, 7.2), (Map.NorthBridge, Map.Forest, 6.7), (TownPlan.EastGate, Map.EastBridge, 7.2), (Map.EastBridge, Map.Mine, 6.7),
            (Map.EastBridge, Map.Camp, 4.4), (TownPlan.FarmGate, Map.Farms, 6.2), (Map.EastBridge, raidTurn, 4), (raidTurn, Map.Of(Site.Farms), 4),
        };
        foreach (var mark in TownPlan.Landmarks)
        {
            double r = TownPlan.Radius(mark.At), body = mark.Reach - 2;      // its walls are well inside its reach
            Assert.True(Math.Abs(r - TownPlan.WallAt(Math.Atan2(mark.At.Y, mark.At.X))) > body + 4, $"{mark} is in the wall");
            foreach (var (a, b, mud) in roads) Assert.True(TownPlan.FromLine(mark.At, a, b) > mud + body, $"{mark} is on the road from {a} to {b}");
            // Inside the wall: off every street. The hall alone stands on the open square.
            if (TownPlan.InTown(mark.At) && mark.Plan != "market_hall") Assert.True(TownPlan.StreetDistance(mark.At) > 4.5 + body, $"{mark} is on a street");
        }
        // The towers at the bridges stand on the bank, short of the water.
        Assert.All(TownPlan.Landmarks.Where(m => m.Plan == "watchtower" && !TownPlan.InTown(m.At)),
            m => Assert.True(Math.Min(Math.Abs(m.At.Y - Map.RiverNorth), Math.Abs(m.At.X - Map.RiverEast)) > 44));
    }

    [Fact]
    public void Nobody_is_drawn_up_to_fight_inside_a_landmark()
    {
        // Where two sides draw up to fight: at the east gate, on either bridge, and at the farms.
        foreach (var site in new[] { Site.Town, Site.EastBridge, Site.NorthBridge, Site.Farms })
            foreach (bool town in new[] { true, false })
                for (int i = 0; i < 400; i++)
                    Assert.True(TownPlan.LandmarkAt(Ranks.Spot(site, i, 400, town).At, -1) == null, $"fighter {i} at {site}");
        Assert.Null(TownPlan.LandmarkAt(new Point(20, -50), -1));       // the jail
    }
}

/// <summary>The town is grown from a seed, not drawn with a compass: these hold whatever the seed.</summary>
public class GrownTown
{
    [Fact]
    public void Houses_have_room_stand_inside_the_wall_and_off_the_streets_and_the_square()
    {
        var plots = TownPlan.Plots;
        Assert.True(plots.Length > 3600, $"only {plots.Length} plots");
        var cells = plots.Select((p, i) => (p, i)).ToLookup(x => ((int)Math.Floor(x.p.At.X / 10), (int)Math.Floor(x.p.At.Y / 10)));
        for (int i = 0; i < plots.Length; i++)
        {
            var at = plots[i].At;
            Assert.True(TownPlan.InTown(at) && TownPlan.Radius(at) < TownPlan.WallAt(Math.Atan2(at.Y, at.X)) - 12, $"plot {i} is at the wall");
            Assert.False(TownPlan.OnSquare(at, 5), $"plot {i} is on the square");
            Assert.True(TownPlan.StreetDistance(at) > 7, $"plot {i} is on a street");
            Assert.True(TownPlan.StreetDistance(at) < 14 || TownPlan.OnSquare(at, 12), $"plot {i} has no street at its door");
            int cx = (int)Math.Floor(at.X / 10), cy = (int)Math.Floor(at.Y / 10);
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int y = cy - 1; y <= cy + 1; y++)
                    foreach (var (other, j) in cells[(x, y)]) Assert.True(j == i || Map.Distance(at, other.At) >= 8.99, $"plots {i} and {j} are {Map.Distance(at, other.At):0.0} m apart");
        }
        // The inns are the houses nearest the market.
        Assert.True(plots.Take(TownPlan.InnPlots).Max(p => p.StreetRadius) <= plots.Skip(TownPlan.InnPlots).Min(p => p.StreetRadius) + 0.001);
    }

    [Fact]
    public void Nothing_about_the_town_is_evenly_spaced()
    {
        // Gates at uneven bearings, a wall at uneven distances, a square with sides of uneven length.
        var bearings = TownPlan.Gates.Select(g => Math.Atan2(g.Y, g.X) * 180 / Math.PI).Select(b => (b + 360) % 360).OrderBy(b => b).ToArray();
        var gaps = bearings.Select((b, i) => (bearings[(i + 1) % bearings.Length] - b + 360) % 360).ToArray();
        Assert.True(gaps.Max() - gaps.Min() > 15);
        var reach = Enumerable.Range(0, 72).Select(i => TownPlan.WallAt(i * Math.PI / 36)).ToArray();
        Assert.True(reach.Max() - reach.Min() > 100, "the wall is as good as round");
        Assert.True(reach.Max() <= TownPlan.WallRadius + 8);
        var sides = TownPlan.Square.Select((c, i) => Map.Distance(c, TownPlan.Square[(i + 1) % TownPlan.Square.Length])).ToArray();
        Assert.True(sides.Max() / sides.Min() > 1.25);
        // Streets bend: few of them are straight from end to end, and they are of every length.
        var lanes = TownPlan.Streets.Where(s => s.Line.Length > 4).ToArray();
        int bent = lanes.Count(s => TownPlan.Length(s.Line.ToList()) > 1.01 * Map.Distance(s.Line[0], s.Line[^1]));
        Assert.True(bent > lanes.Length * 0.5, $"{bent} of {lanes.Length} streets bend");
        // Houses do not stand at a set distance from the market, as they did on ring streets: every ten metres out has some.
        var rings = TownPlan.Plots.Where(p => p.StreetRadius is > 120 and < 520).GroupBy(p => (int)(p.StreetRadius / 10)).Select(g => g.Count()).ToArray();
        Assert.Equal(40, rings.Length);
        Assert.True(rings.Max() < rings.Average() * 2.2, "houses bunch at one distance from the market");
    }

    [Fact]
    public void Every_house_can_be_walked_to_by_the_streets()
    {
        var plots = TownPlan.Plots;
        double worst = 0;
        for (int i = 0; i < plots.Length; i += 7)
        {
            var way = TownPlan.Route(Map.Market, plots[i].At);
            Assert.Equal(Map.Market, way[0]);
            Assert.Equal(plots[i].At, way[^1]);
            Assert.True(way.Count > 2 || TownPlan.OnSquare(plots[i].At, 12), $"no street leads to plot {i}");
            Assert.All(way, p => Assert.True(TownPlan.InTown(p)));
            double ratio = TownPlan.Length(way) / Math.Max(60, Map.Distance(Map.Market, plots[i].At));
            worst = Math.Max(worst, ratio);
            // Each step of the way follows a street: no leap across the backs of houses.
            for (int k = 2; k < way.Count - 1; k++) Assert.True(Map.Distance(way[k - 1], way[k]) < 130, $"a leap of {Map.Distance(way[k - 1], way[k]):0} m on the way to plot {i}");
        }
        Assert.True(worst < 3.2, $"the longest way round is {worst:0.0} times the straight line");
        // Out of town it leaves by a gate and crosses by a bridge.
        var out1 = TownPlan.Route(plots[100].At, Map.Forest);
        Assert.Contains(Map.NorthBridge, out1);
        Assert.Contains(out1, p => TownPlan.Gates.Any(g => Map.Distance(g, p) < 0.01));
        var back = TownPlan.Route(Map.Mine, plots[100].At);
        Assert.Contains(Map.EastBridge, back);
        Assert.Contains(TownPlan.EastGate, back);
    }
}
