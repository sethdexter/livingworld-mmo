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
