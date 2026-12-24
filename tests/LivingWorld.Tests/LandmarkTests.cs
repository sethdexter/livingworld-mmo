using LivingWorld.Sim;

namespace LivingWorld.Tests;

public class TownLandmarks
{
    static double Far(Point a, Point b) => Map.Distance(a, b);

    static double FromLine(Point p, Point a, Point b)
    {
        double bx = b.X - a.X, by = b.Y - a.Y, t = Math.Clamp(((p.X - a.X) * bx + (p.Y - a.Y) * by) / (bx * bx + by * by), 0, 1);
        return Far(p, new Point(a.X + bx * t, a.Y + by * t));
    }

    [Fact]
    public void The_town_has_a_hall_a_chapel_towers_waystations_mills_and_barns()
    {
        int Count(string plan) => TownPlan.Landmarks.Count(m => m.Plan == plan);
        Assert.Equal((1, 1, TownPlan.Avenues + 2, 2, 3, 14), (Count("market_hall"), Count("chapel"), Count("watchtower"), Count("waystation"), Count("windmill"), Count("barn")));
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
    public void Only_the_chapel_takes_plots_and_those_are_two_kept_for_inns()
    {
        var taken = new List<int>();
        for (int i = 0; i < TownPlan.Plots.Length; i++)
            if (TownPlan.LandmarkAt(TownPlan.Plots[i].At, 4.5) is { } mark)       // a house reaches four and a half metres from the middle of its plot
            {
                Assert.Equal("chapel", mark.Plan);
                taken.Add(i);
            }
        Assert.Equal(new[] { 20, 21 }, taken);
        Assert.True(taken.All(i => i < TownPlan.InnPlots));
        // It faces the market across the square.
        var chapel = TownPlan.Landmarks.Single(m => m.Plan == "chapel");
        var front = new Point(chapel.At.X + 30 * Math.Cos(chapel.Facing), chapel.At.Y + 30 * Math.Sin(chapel.Facing));
        Assert.True(TownPlan.Radius(front) < TownPlan.Radius(chapel.At) - 29);
        Assert.Null(TownPlan.LandmarkAt(new Point(0, 0)));
        Assert.Equal("market_hall", TownPlan.LandmarkAt(TownPlan.Polar(28, 135 * Math.PI / 180))?.Plan);
    }

    [Fact]
    public void Landmarks_keep_off_the_streets_the_roads_and_the_wall()
    {
        var raidTurn = new Point(700, -800);
        var roads = new (Point A, Point B, double Mud)[]
        {
            (TownPlan.Gate(3), Map.NorthBridge, 7.2), (Map.NorthBridge, Map.Forest, 6.7), (TownPlan.Gate(0), Map.EastBridge, 7.2), (Map.EastBridge, Map.Mine, 6.7),
            (Map.EastBridge, Map.Camp, 4.4), (TownPlan.Gate(7), Map.Farms, 6.2), (Map.EastBridge, raidTurn, 4), (raidTurn, Map.Of(Site.Farms), 4),
        };
        foreach (var mark in TownPlan.Landmarks)
        {
            double r = TownPlan.Radius(mark.At), body = mark.Reach - 2;      // its walls are well inside its reach
            Assert.True(Math.Abs(r - TownPlan.WallRadius) > body + 4, $"{mark} is in the wall");
            foreach (var (a, b, mud) in roads) Assert.True(FromLine(mark.At, a, b) > mud + body, $"{mark} is on the road from {a} to {b}");
            if (r > TownPlan.WallRadius) continue;
            // Inside the wall: off every avenue, and off every ring street. The hall alone stands on the open square.
            for (int avenue = 0; avenue < TownPlan.Avenues; avenue++)
                if (r > TownPlan.SquareRadius) Assert.True(FromLine(mark.At, new Point(0, 0), TownPlan.Gate(avenue)) > 7.6 + body, $"{mark} is on avenue {avenue}");
            if (mark.Plan == "market_hall") { Assert.True(r + mark.Reach < TownPlan.SquareRadius - 8); continue; }
            double street = TownPlan.FirstStreet + TownPlan.StreetGap * Math.Round((r - TownPlan.FirstStreet) / TownPlan.StreetGap);
            Assert.True(Math.Abs(r - street) > 5.4 + 2, $"{mark} is on the street at {street}");
        }
        // The towers at the bridges stand on the bank, short of the water.
        Assert.All(TownPlan.Landmarks.Where(m => m.Plan == "watchtower" && TownPlan.Radius(m.At) > TownPlan.WallRadius),
            m => Assert.True(Math.Min(Math.Abs(m.At.Y - Map.RiverNorth), Math.Abs(m.At.X - Map.RiverEast)) > 44));
    }

    [Fact]
    public void Nobody_is_sent_to_stand_in_a_landmark_except_under_the_open_hall()
    {
        var spots = new List<(string Who, Point At)>();
        for (int n = 0; n < 230; n++) spots.Add(("someone at the market", Map.Scatter(n, Map.Market, 3.6)));
        for (int n = 0; n < 40; n++) spots.Add(("a guard on the square", Map.Scatter(n, Map.Market, 8)));
        for (int n = 0; n < 360; n++) spots.Add(("a guard at the wall", TownPlan.Polar(TownPlan.WallRadius - 8, n * Math.PI / 180)));
        for (int n = 0; n < 120; n++) spots.Add(("a builder waiting for work", TownPlan.Polar(TownPlan.WallRadius - 10, n * Math.PI / 60)));
        for (int n = 0; n < 6000; n++) spots.Add(("a farmer", Map.Scatter(n, Map.Farms, 7.5)));
        for (int n = 0; n < 200; n++) spots.Add(("a miner", Map.Scatter(n, Map.Mine, 4)));
        for (int n = 0; n < 200; n++) spots.Add(("a family in the tents", Map.Scatter(n, new Point(-330, -880), 5)));
        spots.Add(("someone in the jail", new Point(20, -50)));
        // Where two sides draw up to fight: at the east gate, on either bridge, and at the farms.
        foreach (var site in new[] { Site.Town, Site.EastBridge, Site.NorthBridge, Site.Farms })
            foreach (bool town in new[] { true, false })
                for (int i = 0; i < 400; i++) spots.Add(($"fighter {i} at {site}", Ranks.Spot(site, i, 400, town).At));
        foreach (var (who, at) in spots)
            if (TownPlan.LandmarkAt(at, -1) is { } mark)       // within a metre of the edge of its reach is beside it, not in it
                Assert.True(mark.Plan == "market_hall", $"{who} stands at {at}, in {mark}");
    }
}
