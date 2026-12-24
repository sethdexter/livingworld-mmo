namespace LivingWorld.Sim;

/// <summary>A building plot: where it is, which way its door faces, and the street it stands on.</summary>
public readonly record struct Plot(Point At, double Facing, double StreetRadius);

/// <summary>
/// The town's streets: a market square, ring streets around it, and twelve avenues running out to the gates.
/// Houses stand on both sides of each ring street.
/// </summary>
public static class TownPlan
{
    public const double SquareRadius = 62;
    public const int Avenues = 12;
    public const int InnPlots = 60;
    /// <summary>The first ring street, and how far apart the rings are. Plots suit buildings of two to four 2 m cells.</summary>
    public const double FirstStreet = 92, StreetGap = 40;
    /// <summary>How far a house's middle stands back from the middle of its street.</summary>
    public const double HouseSetback = 9.5;
    const double PlotWidth = 9, AvenueHalfWidth = 12;
    /// <summary>The wall encloses the town as founded, with common land between the last street and the stones.</summary>
    public const double WallRadius = 780;
    public static readonly Plot[] Plots = Lay(9000);

    static Plot[] Lay(int count)
    {
        var plots = new List<Plot>(count);
        for (int s = 0; plots.Count < count; s++)
        {
            double street = StreetRadiusOf(s);
            foreach (double side in new[] { -HouseSetback, HouseSetback })
            {
                double r = street + side;
                int slots = (int)(2 * Math.PI * r / PlotWidth);
                for (int i = 0; i < slots && plots.Count < count; i++)
                {
                    double a = 2 * Math.PI * i / slots;
                    double gap = 2 * Math.PI / Avenues, off = Math.Abs(a - Math.Round(a / gap) * gap) * r;
                    if (off < AvenueHalfWidth) continue;
                    if (Math.Abs(r - WallRadius) < 16) continue;         // room for the wall
                    plots.Add(new Plot(Polar(r, a), side < 0 ? a : a + Math.PI, street));
                }
            }
        }
        return plots.ToArray();
    }

    /// <summary>
    /// True if a spot is within so many metres of the middle of one of the town's building plots. The town builds
    /// on its plots in order, so only the first so many are looked at: those built on, and those next in line.
    /// </summary>
    public static bool OnPlot(Point p, double within, int firstPlots)
    {
        if (Radius(p) > LastPlotRadius + within) return false;
        int count = Math.Min(firstPlots, Plots.Length);
        for (int i = 0; i < count; i++)
        {
            double dx = Plots[i].At.X - p.X, dy = Plots[i].At.Y - p.Y;
            if (dx * dx + dy * dy < within * within) return true;
        }
        return false;
    }
    static readonly double LastPlotRadius = Plots.Max(plot => Radius(plot.At));

    static double StreetRadiusOf(int s) => FirstStreet + StreetGap * s;
    public static Point Polar(double r, double a) => new(r * Math.Cos(a), r * Math.Sin(a));
    public static double Radius(Point p) => Math.Sqrt(p.X * p.X + p.Y * p.Y);
    static double Angle(Point p) => Math.Atan2(p.Y, p.X);
    static double Turn(double from, double to) { double d = (to - from) % (2 * Math.PI); return d > Math.PI ? d - 2 * Math.PI : d < -Math.PI ? d + 2 * Math.PI : d; }
    static double Avenue(double a) { double gap = 2 * Math.PI / Avenues; return Math.Round(a / gap) * gap; }
    public static Point Gate(int avenue) => Polar(WallRadius, avenue * 2 * Math.PI / Avenues);

    static bool InTown(Point p) => Radius(p) < WallRadius + 1;
    static double NearestStreet(double r) => r <= SquareRadius + 5 ? r : StreetRadiusOf((int)Math.Max(0, Math.Round((r - FirstStreet) / StreetGap)));

    /// <summary>A walk from one place to another that keeps to streets, gates and bridges.</summary>
    public static List<Point> Route(Point from, Point to)
    {
        var path = new List<Point> { from };
        Point? bridge = Map.BridgeBetween(from, to);
        bool a = InTown(from), b = InTown(to);
        if (a && b) Streets(path, from, to);
        else if (a) { var gate = GateToward(bridge ?? to); Streets(path, from, gate); if (bridge is { } x) path.Add(x); }
        else if (b) { if (bridge is { } x) path.Add(x); var gate = GateToward(path[^1]); path.Add(gate); Streets(path, gate, to); }
        else if (bridge is { } y) path.Add(y);
        path.Add(to);
        return path;
    }

    static Point GateToward(Point p) => Polar(WallRadius, Avenue(Angle(p)));

    static void Streets(List<Point> path, Point from, Point to)
    {
        double ra = NearestStreet(Radius(from)), rb = NearestStreet(Radius(to));
        if (Radius(from) > WallRadius - 2) ra = WallRadius;
        if (Radius(to) > WallRadius - 2) rb = WallRadius;
        double ta = Angle(from), tb = Angle(to);
        if (ra <= SquareRadius + 5 && rb <= SquareRadius + 5) return;            // across the open square
        if (ra == rb && Math.Abs(Turn(ta, tb)) < Math.PI / Avenues) { Arc(path, ra, ta, tb); return; }
        double a1 = ra <= SquareRadius + 5 ? Avenue(tb) : Avenue(ta), a2 = rb <= SquareRadius + 5 ? a1 : Avenue(tb);
        if (ra > SquareRadius + 5) Arc(path, ra, ta, a1); else path.Add(Polar(SquareRadius, a1));
        if (Math.Abs(Turn(a1, a2)) > 0.01)
        {
            // Short way round on the nearer ring, or in by the square and out again.
            double ring = Math.Abs(Turn(a1, a2)) > 2 ? SquareRadius : Math.Min(ra, rb);
            Arc(path, ring, a1, a2);
        }
        if (rb > SquareRadius + 5) Arc(path, rb, a2, tb); else path.Add(Polar(SquareRadius, a2));
    }

    static void Arc(List<Point> path, double r, double from, double to)
    {
        double turn = Turn(from, to);
        int steps = Math.Max(1, (int)(Math.Abs(turn) * r / 25));
        for (int i = 0; i <= steps; i++) path.Add(Polar(r, from + turn * i / steps));
    }

    public static double Length(List<Point> path) { double sum = 0; for (int i = 1; i < path.Count; i++) sum += Map.Distance(path[i - 1], path[i]); return sum; }

    public static Point Along(List<Point> path, double metres)
    {
        for (int i = 1; i < path.Count; i++)
        {
            double d = Map.Distance(path[i - 1], path[i]);
            if (metres <= d) return d < 1e-9 ? path[i] : Map.Between(path[i - 1], path[i], Math.Max(0, metres) / d);
            metres -= d;
        }
        return path[^1];
    }
}
