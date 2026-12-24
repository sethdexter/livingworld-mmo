namespace LivingWorld.Sim;

/// <summary>A building plot: where it is, which way its door faces, and how far it is from the market.</summary>
public readonly record struct Plot(Point At, double Facing, double StreetRadius);

/// <summary>
/// A building of the town that is nobody's home, built to one of the kit's plans: where its middle is, the way its
/// front faces, and how far from its middle it keeps other things off. Lit ones show a light at every hour.
/// </summary>
public readonly record struct Landmark(string Plan, Point At, double Facing, double Reach, bool Lit = false);

/// <summary>A street: the line down its middle, how wide it is, and whether it is one of the roads from the market to a gate.</summary>
public sealed record Street(Point[] Line, double Width, bool Main);

/// <summary>A market stall: where it stands, and the way its counter looks, which is where its customers are.</summary>
public readonly record struct Stall(Point At, double Facing)
{
    /// <summary>Where a customer stands, before the counter.</summary>
    public Point Front => new(At.X + 2.4 * Math.Cos(Facing), At.Y + 2.4 * Math.Sin(Facing));
}

/// <summary>
/// The town's streets. Nobody drew them with a compass: the town is grown. A road wanders from the market to each
/// gate, lanes branch off the roads and off one another where there is room, bend as they go, and end where they
/// meet another street, the wall, or nothing at all. Houses stand along both sides wherever one fits. The wall
/// goes round the lot from tower to tower, nearer here and further there. The same seed grows the same town.
/// </summary>
public static class TownPlan
{
    /// <summary>The furthest the market square reaches from its middle. It is not round: see <see cref="Square"/>.</summary>
    public const double SquareRadius = 62;
    public const int InnPlots = 60;
    /// <summary>How the gates were numbered when the town was round, twelve to the turn. Kept for <see cref="Gate"/>; the gates there really are, are in <see cref="Gates"/>.</summary>
    public const int Avenues = 12;
    /// <summary>How far a house's middle stands back from the middle of its street, more or less.</summary>
    public const double HouseSetback = 9.5;
    /// <summary>The furthest the wall reaches from the market, which it does at the east gate. See <see cref="WallAt"/> for the rest of it.</summary>
    public const double WallRadius = 420;
    /// <summary>The seed the town is grown from.</summary>
    const ulong Seed = 20261224;
    const double Step = 20, LaneWidth = 6, RoadWidth = 9;

    /// <summary>The corners of the market square, in order round it.</summary>
    public static readonly Point[] Square;
    /// <summary>The corners of the town wall, in order round it. A tower stands on each.</summary>
    public static readonly Point[] Wall;
    /// <summary>The gates, from the east gate round by the north: where each road from the market goes through the wall.</summary>
    public static readonly Point[] Gates;
    public static readonly Street[] Streets;
    public static readonly Stall[] Stalls;
    public static readonly Plot[] Plots;
    /// <summary>
    /// What the town has besides homes and inns. A market hall stands on the square, open underneath, and a chapel
    /// faces the square from its edge. A watchtower stands a little way inside every gate and at the town end of
    /// each bridge, a waystation beside each road out to a bridge, and windmills and barns among the fields. Each
    /// is somewhere nobody is sent to stand, off the streets and off the ground where battles are drawn up.
    /// </summary>
    public static readonly Landmark[] Landmarks;

    /// <summary>The east gate, on the road to the east bridge; the north gate, on the road to the north bridge; and the gate to the farms.</summary>
    public static Point EastGate => Gates[0];
    public static Point NorthGate => Gates[2];
    public static Point FarmGate => Gates[4];

    /// <summary>The bearing of each gate from the market, in degrees: east, then round by the north. Nothing is evenly spaced.</summary>
    static readonly double[] GateBearings = { 0, 47, 90, 152, 210, 251, 318 };

    // ---- the street graph, for finding the way ----
    static readonly List<Point> Nodes = new();
    static readonly List<List<(int To, float Far)>> Links = new();
    static readonly Dictionary<(int, int), List<int>> NodeCells = new();
    static readonly Dictionary<(int, int), List<(int A, int B, int Street)>> SegmentCells = new();
    static readonly int[] GateNodes;
    static readonly Dictionary<int, short[]> Ways = new();
    static readonly double[] WallReach = new double[720];
    static double LastPlotRadius;

    static TownPlan()
    {
        var rng = new Rng(Seed);
        const double degrees = Math.PI / 180;

        // The wall: further out in some quarters than others, straight from tower to tower.
        double Reach(double a)
        {
            double r = (668 + 52 * Math.Sin(2 * a + 1.1) + 34 * Math.Sin(3 * a - 0.7) + 20 * Math.Sin(5 * a + 2.3)) * WallRadius / 780;
            double east = Math.Abs(Turn(0, a)), pinned = Math.Exp(-east * east / 0.18);
            return r + (WallRadius - r) * pinned;        // the east gate stands where the road to the bridge has always left the town
        }
        var corners = new List<(double A, Point P)>();
        for (int k = 0; k < 34; k++)
        {
            double a = (k + 0.15 + 0.7 * rng.Unit()) / 34 * 2 * Math.PI;
            if (GateBearings.Any(g => Math.Abs(Turn(g * degrees, a)) < 0.045)) continue;       // a gate has its own two towers
            corners.Add((a, Polar(Reach(a) + 14 * (rng.Unit() - 0.5), a)));
        }
        Gates = new Point[GateBearings.Length];
        for (int g = 0; g < Gates.Length; g++)
        {
            double a = GateBearings[g] * degrees, r = Reach(a), open = 11 / r;
            Gates[g] = Polar(r, a);
            corners.Add((a - open, Polar(r, a - open)));
            corners.Add((a + open, Polar(r, a + open)));
        }
        corners.Sort((x, y) => x.A.CompareTo(y.A));
        Wall = corners.Select(c => c.P).ToArray();
        for (int i = 0; i < WallReach.Length; i++)
        {
            double a = i * 2 * Math.PI / WallReach.Length;
            WallReach[i] = Cast(Wall, a);
        }

        // The square: a lopsided space that was never laid out, only left open.
        (double Bearing, double Far)[] sq = { (8, 57), (61, 49), (104, 62), (158, 52), (203, 60), (247, 46), (289, 58), (331, 51) };
        Square = sq.Select(c => Polar(c.Far, c.Bearing * degrees)).ToArray();

        // Things the streets must go round.
        var marks = new List<Landmark>
        {
            new("market_hall", Polar(27, 128 * degrees), 318 * degrees, 7, true),
            // South of the square, its doors to the market.
            new("chapel", Polar(84, 286 * degrees), 106 * degrees, 9, true),
        };

        // A road from the square to each gate. None of them is straight.
        var streets = new List<(List<int> Line, double Width, bool Main)>();
        int centre = Node(Map.Market);
        var mouths = new List<int>();
        for (int g = 0; g < Gates.Length; g++)
        {
            double a = GateBearings[g] * degrees, far = Radius(Gates[g]);
            double sway = (0.05 + 0.07 * rng.Unit()) * (rng.Chance(0.5) ? 1 : -1), waves = 1.2 + 1.6 * rng.Unit(), phase = rng.Unit() * Math.PI;
            if (g == 0) sway *= 0.35;       // the east road is the old high road, and the straightest
            double from = Cast(Square, a);
            int steps = (int)Math.Ceiling((far - from) / Step);
            var line = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                double t = (double)i / steps, r = from + (far - from) * t;
                double bend = sway * Math.Sin(Math.PI * t) * Math.Sin(waves * Math.PI * t + phase) * (0.4 + 0.6 * t);
                line.Add(Node(i == steps ? Gates[g] : Polar(r, a + bend)));
            }
            mouths.Add(line[0]);
            streets.Add((line, RoadWidth, true));
            Index(streets.Count - 1, line);
        }
        GateNodes = streets.Take(Gates.Length).Select(s => s.Line[^1]).ToArray();

        // A watchtower inside each gate, beside the road and with its door toward it.
        for (int g = 0; g < Gates.Length; g++)
        {
            var line = streets[g].Line;
            Point gate = Nodes[line[^1]], before = Nodes[line[^3]];
            double a = Math.Atan2(gate.Y - before.Y, gate.X - before.X), side = g % 2 == 0 ? 1 : -1;
            var foot = new Point(before.X - side * 12.5 * Math.Sin(a), before.Y + side * 12.5 * Math.Cos(a));
            marks.Add(new("watchtower", foot, a - side * Math.PI / 2, 3, true));
        }

        // Lanes grow off the roads, and off one another, wherever there is room for them.
        var tips = new Queue<(int From, double Heading, int Age, int Parent)>();
        for (int s = 0; s < Gates.Length; s++) Bud(streets[s].Line, 0, s);
        while (tips.Count > 0 && streets.Count < 900)
        {
            var (start, heading, age, parent) = tips.Dequeue();
            var line = new List<int> { start };
            var at = Nodes[start];
            double want = 110 + 330 * rng.Unit() * rng.Unit() + (age < 2 ? 120 : 0), gone = 0, drift = (rng.Unit() - 0.5) * 0.13;
            int self = streets.Count;
            bool joined = false;
            while (gone < want)
            {
                heading += drift + (rng.Unit() - 0.5) * 0.24;
                if (rng.Chance(0.1)) drift = (rng.Unit() - 0.5) * 0.16;
                var next = new Point(at.X + Step * Math.Cos(heading), at.Y + Step * Math.Sin(heading));
                if (Radius(next) > WallAt(Math.Atan2(next.Y, next.X)) - 34 || OnSquare(next, 16) || marks.Any(m => Map.Distance(m.At, next) < m.Reach + 9)) break;
                var (near, node) = NearStreet(next, self, start, line.Count < 3 ? parent : -1);
                if (near < 15 && node >= 0 && node != start && line.Count > 1) { line.Add(node); joined = true; break; }     // it runs into another street, and ends there
                if (near < 31)
                {
                    // Too close alongside another street to have houses between: it veers off, or gives up.
                    if (line.Count < 3 || node < 0) break;
                    var other = Nodes[node];
                    double away = Math.Atan2(next.Y - other.Y, next.X - other.X);
                    heading += Math.Sign(Turn(heading, away)) * 0.35;
                    next = new Point(at.X + Step * Math.Cos(heading), at.Y + Step * Math.Sin(heading));
                    (near, node) = NearStreet(next, self, start, -1);
                    if (near < 15 && node >= 0 && node != start) { line.Add(node); joined = true; break; }
                    if (near < 24 || Radius(next) > WallAt(Math.Atan2(next.Y, next.X)) - 34 || OnSquare(next, 16)) break;
                }
                int made = Node(next);
                line.Add(made);
                Index(self, line, line.Count - 2);
                at = next; gone += Step;
            }
            if (line.Count < 3 && !joined || line.Count < 2) { Unindex(self); continue; }
            streets.Add((line, LaneWidth, false));
            if (joined) Index(self, line, line.Count - 2);
            if (age < 7) Bud(line, age + 1, self);
        }

        // Side lanes start at uneven distances along a street, to one side or the other.
        void Bud(List<int> line, int age, int street)
        {
            foreach (int side in new[] { -1, 1 })
            {
                double next = 34 + 60 * rng.Unit();
                double along = 0;
                for (int i = 1; i < line.Count - 1; i++)
                {
                    along += Map.Distance(Nodes[line[i - 1]], Nodes[line[i]]);
                    if (along < next) continue;
                    next = along + 46 + 62 * rng.Unit() + 30 * age * rng.Unit();
                    if (rng.Chance(0.12 + 0.05 * age)) continue;
                    var a = Nodes[line[i - 1]]; var b = Nodes[line[i + 1]];
                    double ahead = Math.Atan2(b.Y - a.Y, b.X - a.X);
                    tips.Enqueue((line[i], ahead + side * (Math.PI / 2 + (rng.Unit() - 0.5) * 0.7), age, street));
                }
            }
        }

        Streets = streets.Select(s => new Street(s.Line.Select(n => Nodes[n]).ToArray(), s.Width, s.Main)).ToArray();

        // Finding the way: along the streets, and straight over the open square where the market hall is not in the way.
        foreach (var s in streets)
            for (int i = 1; i < s.Line.Count; i++) Link(s.Line[i - 1], s.Line[i]);
        var hall = marks[0];
        for (int i = 0; i < mouths.Count; i++)
        {
            Link(mouths[i], centre);
            for (int j = i + 1; j < mouths.Count; j++)
                if (FromLine(hall.At, Nodes[mouths[i]], Nodes[mouths[j]]) > hall.Reach + 3) Link(mouths[i], mouths[j]);
        }
        foreach (var cell in Enumerable.Range(0, Nodes.Count).Where(n => Links[n].Count > 0).GroupBy(n => Cell(Nodes[n], 40))) NodeCells[cell.Key] = cell.ToList();

        // Stalls stand along the edges of the square with their backs to the houses, in rows with gaps in them.
        var stalls = new List<Stall>();
        for (int e = 0; e < Square.Length; e++)
        {
            Point a = Square[e], b = Square[(e + 1) % Square.Length];
            double length = Map.Distance(a, b), ux = (b.X - a.X) / length, uy = (b.Y - a.Y) / length;
            double inx = -uy, iny = ux;                       // the corners go round anticlockwise, so this points into the square
            for (double d = 5 + 4 * rng.Unit(); d < length - 5; d += 6.2 + 3.5 * rng.Unit())
            {
                if (rng.Chance(0.22)) { d += 3 * rng.Unit(); continue; }
                double back = 4.5 + 2.2 * rng.Unit();
                var at = new Point(a.X + ux * d + inx * back, a.Y + uy * d + iny * back);
                if (mouths.Any(m => Map.Distance(Nodes[m], at) < 11) || Map.Distance(at, hall.At) < hall.Reach + 6) continue;
                stalls.Add(new Stall(at, Math.Atan2(iny, inx) + (rng.Unit() - 0.5) * 0.3));
            }
        }
        Stalls = stalls.ToArray();

        // Two more watchtowers at the bridges.
        marks.Add(new("watchtower", new(11, Map.RiverNorth - 50), 180 * degrees, 3, true));
        marks.Add(new("watchtower", new(Map.RiverEast - 50, -11), 90 * degrees, 3, true));
        marks.Add(new("waystation", new(-22, 965), 0, 8, true));
        marks.Add(new("waystation", new(1035, -22), 90 * degrees, 8, true));
        marks.Add(new("windmill", new(-721.6, -506.6), 200 * degrees, 4));
        marks.Add(new("windmill", new(-892.0, -642.7), 185 * degrees, 4));
        marks.Add(new("windmill", new(-969.0, -845.8), 215 * degrees, 4));
        // Barns, each where no one works the field: their doors look every way.
        (double X, double Y)[] barns =
        {
            (-1024.1, -819.8), (-1133.5, -759.8), (-1272.7, -858.5), (-1258.5, -1052.4), (-1082.6, -1203.8), (-821.5, -1152.4), (-688.8, -904.4),
            (-785.8, -609.4), (-1093.8, -480.7), (-1410.7, -623.4), (-1514.5, -979.1), (-1301.4, -1311.5), (-905.5, -1398.8), (-572.0, -1140.5),
        };
        for (int i = 0; i < barns.Length; i++) marks.Add(new("barn", new(barns[i].X, barns[i].Y), rng.Unit() * 2 * Math.PI, 6));
        Landmarks = marks.ToArray();

        // Houses along both sides of every street, and round the square, wherever one fits.
        var plots = new List<(Plot Plot, double Order)>();
        var taken = new Dictionary<(int, int), List<Point>>();
        bool Fits(Point p, int own)
        {
            if (OnSquare(p, 5.5) || Radius(p) > WallAt(Math.Atan2(p.Y, p.X)) - 13 || LandmarkAt(p, 6.5) != null) return false;
            var (cx, cy) = Cell(p, 12);
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int y = cy - 1; y <= cy + 1; y++)
                    if (taken.TryGetValue((x, y), out var there))
                        foreach (var q in there) if (Map.Distance(p, q) < 9) return false;
            return StreetWithin(p, 7.8, own) == false;
        }
        void Take(Point p, double facing, bool main)
        {
            var cell = Cell(p, 12);
            if (!taken.TryGetValue(cell, out var there)) taken[cell] = there = new();
            there.Add(p);
            // The town fills from the market outward, and sooner along its roads than up its lanes.
            double order = Radius(p) * (0.82 + 0.36 * rng.Unit()) - (main ? 70 : 0);
            plots.Add((new Plot(p, facing, Radius(p)), order));
        }
        // Round the square first, facing it.
        for (int e = 0; e < Square.Length; e++)
        {
            Point a = Square[e], b = Square[(e + 1) % Square.Length];
            double length = Map.Distance(a, b), ux = (b.X - a.X) / length, uy = (b.Y - a.Y) / length;
            for (double d = 3 + 4 * rng.Unit(); d < length; d += 9.2 + 2.6 * rng.Unit())
            {
                double back = 7 + 2 * rng.Unit();
                var p = new Point(a.X + ux * d + uy * back, a.Y + uy * d - ux * back);
                if (Fits(p, -1)) Take(p, Math.Atan2(ux, -uy) + (rng.Unit() - 0.5) * 0.12, true);
            }
        }
        for (int s = 0; s < streets.Count; s++)
        {
            var line = streets[s].Line;
            double setback = HouseSetback + (streets[s].Main ? 1.5 : 0);
            foreach (int side in new[] { -1, 1 })
            {
                double next = 6 + 5 * rng.Unit(), along = 0;
                for (int i = 1; i < line.Count; i++)
                {
                    Point a = Nodes[line[i - 1]], b = Nodes[line[i]];
                    double length = Map.Distance(a, b);
                    if (length < 0.01) continue;
                    double ux = (b.X - a.X) / length, uy = (b.Y - a.Y) / length;
                    for (; next < along + length; next += 9.1 + 2.8 * rng.Unit() * rng.Unit())
                    {
                        double d = next - along, back = setback + 1.8 * rng.Unit();
                        var p = new Point(a.X + ux * d - side * uy * back, a.Y + uy * d + side * ux * back);
                        if (Fits(p, s)) Take(p, Math.Atan2(-side * ux, side * uy) + (rng.Unit() - 0.5) * 0.14, streets[s].Main);
                        else if (rng.Chance(0.5)) next += 2 * rng.Unit();
                    }
                    along += length;
                }
            }
        }
        // The inns and alehouses are the houses nearest the market.
        var nearest = plots.OrderBy(p => p.Plot.StreetRadius).Take(InnPlots).ToList();
        var inns = new HashSet<Point>(nearest.Select(p => p.Plot.At));
        Plots = nearest.Select(p => p.Plot).Concat(plots.Where(p => !inns.Contains(p.Plot.At)).OrderBy(p => p.Order).Select(p => p.Plot)).ToArray();
        LastPlotRadius = Plots.Max(plot => plot.StreetRadius);

        // ---- helpers for the growing ----
        int Node(Point p) { Nodes.Add(p); Links.Add(new()); return Nodes.Count - 1; }
        void Link(int a, int b)
        {
            if (a == b || Links[a].Any(l => l.To == b)) return;
            float far = (float)Map.Distance(Nodes[a], Nodes[b]);
            Links[a].Add((b, far)); Links[b].Add((a, far));
        }
        void Index(int street, List<int> line, int from = 0)
        {
            for (int i = Math.Max(1, from + 1); i < line.Count; i++)
            {
                Point a = Nodes[line[i - 1]], b = Nodes[line[i]];
                foreach (var cell in new[] { Cell(a, 40), Cell(b, 40), Cell(Map.Between(a, b, 0.5), 40) }.Distinct())
                {
                    if (!SegmentCells.TryGetValue(cell, out var list)) SegmentCells[cell] = list = new();
                    list.Add((line[i - 1], line[i], street));
                }
            }
        }
        void Unindex(int street) { foreach (var list in SegmentCells.Values) list.RemoveAll(s => s.Street == street); }
        // How near the nearest other street is, and the corner of it that is nearest. The first steps of a lane do not count its own parent's corner.
        (double Far, int Node) NearStreet(Point p, int self, int start, int parent)
        {
            double best = double.MaxValue; int node = -1;
            var (cx, cy) = Cell(p, 40);
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int y = cy - 1; y <= cy + 1; y++)
                    if (SegmentCells.TryGetValue((x, y), out var list))
                        foreach (var (a, b, street) in list)
                        {
                            if (street == self || street == parent || a == start || b == start) continue;
                            double d = FromLine(p, Nodes[a], Nodes[b]);
                            if (d < best) { best = d; node = Map.Distance(p, Nodes[a]) < Map.Distance(p, Nodes[b]) ? a : b; }
                        }
            return (best, node);
        }
    }

    static (int, int) Cell(Point p, double size) => ((int)Math.Floor(p.X / size), (int)Math.Floor(p.Y / size));

    /// <summary>True if a street other than <paramref name="own"/> runs within so many metres of a spot, or its own does nearer than a house can stand.</summary>
    static bool StreetWithin(Point p, double within, int own)
    {
        var (cx, cy) = Cell(p, 40);
        for (int x = cx - 1; x <= cx + 1; x++)
            for (int y = cy - 1; y <= cy + 1; y++)
                if (SegmentCells.TryGetValue((x, y), out var list))
                    foreach (var (a, b, street) in list)
                        if (FromLine(p, Nodes[a], Nodes[b]) < (street == own ? within - 0.6 : within)) return true;
        return false;
    }

    /// <summary>How far a spot is from the nearest street's middle, up to about forty metres; further than that it answers forty.</summary>
    public static double StreetDistance(Point p)
    {
        double best = 40;
        var (cx, cy) = Cell(p, 40);
        for (int x = cx - 1; x <= cx + 1; x++)
            for (int y = cy - 1; y <= cy + 1; y++)
                if (SegmentCells.TryGetValue((x, y), out var list))
                    foreach (var (a, b, _) in list) best = Math.Min(best, FromLine(p, Nodes[a], Nodes[b]));
        return best;
    }

    /// <summary>How far a point is from the stretch between two others.</summary>
    public static double FromLine(Point p, Point a, Point b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, length = dx * dx + dy * dy;
        double t = length < 1e-9 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / length, 0, 1);
        return Map.Distance(p, new(a.X + dx * t, a.Y + dy * t));
    }

    /// <summary>How far from the market the edge of a shape with the market inside it lies, on a bearing.</summary>
    static double Cast(Point[] shape, double bearing)
    {
        double cos = Math.Cos(bearing), sin = Math.Sin(bearing), best = double.MaxValue;
        for (int i = 0; i < shape.Length; i++)
        {
            Point a = shape[i], b = shape[(i + 1) % shape.Length];
            double ex = b.X - a.X, ey = b.Y - a.Y, cross = cos * ey - sin * ex;
            if (Math.Abs(cross) < 1e-12) continue;
            double t = (a.X * ey - a.Y * ex) / cross, u = (a.X * sin - a.Y * cos) / cross;
            if (t > 0 && u >= -1e-9 && u <= 1 + 1e-9 && t < best) best = t;
        }
        return best == double.MaxValue ? 0 : best;
    }

    /// <summary>How far out the wall stands on a bearing from the market, in radians.</summary>
    public static double WallAt(double bearing)
    {
        double turns = bearing / (2 * Math.PI);
        double at = (turns - Math.Floor(turns)) * WallReach.Length;
        int i = (int)at % WallReach.Length, j = (i + 1) % WallReach.Length;
        return WallReach[i] + (WallReach[j] - WallReach[i]) * (at - Math.Floor(at));
    }

    /// <summary>A spot so many metres inside the wall, on a bearing from the market.</summary>
    public static Point InsideWall(double bearing, double inset) => Polar(WallAt(bearing) - inset, bearing);

    /// <summary>True inside the walls.</summary>
    public static bool InTown(Point p) => Radius(p) < WallAt(Math.Atan2(p.Y, p.X)) + 1;

    /// <summary>True on the market square, or within so many metres of its edge.</summary>
    public static bool OnSquare(Point p, double more = 0)
    {
        double r = Radius(p);
        if (r > SquareRadius + more) return false;
        return r < Cast(Square, Math.Atan2(p.Y, p.X)) + more;
    }

    /// <summary>The landmark a spot is on or beside, if it is within that landmark's reach and so much more.</summary>
    public static Landmark? LandmarkAt(Point p, double more = 0)
    {
        if (Landmarks == null) return null;
        foreach (var mark in Landmarks)
        {
            double dx = mark.At.X - p.X, dy = mark.At.Y - p.Y, within = mark.Reach + more;
            if (dx * dx + dy * dy < within * within) return mark;
        }
        return null;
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

    public static Point Polar(double r, double a) => new(r * Math.Cos(a), r * Math.Sin(a));
    public static double Radius(Point p) => Math.Sqrt(p.X * p.X + p.Y * p.Y);
    static double Turn(double from, double to) { double d = (to - from) % (2 * Math.PI); return d > Math.PI ? d - 2 * Math.PI : d < -Math.PI ? d + 2 * Math.PI : d; }

    /// <summary>
    /// The gate nearest a bearing counted in twelfths of a turn from the east, as the gates were numbered when the
    /// town was round: 0 is the east gate, 3 the north gate and 7 the gate to the farms.
    /// </summary>
    public static Point Gate(int avenue) => Gates[GateToward(Polar(1000, avenue * Math.PI / 6))];

    /// <summary>The gate to leave by for somewhere outside: the one that lies most nearly that way.</summary>
    static int GateToward(Point p)
    {
        double a = Math.Atan2(p.Y, p.X);
        int best = 0;
        for (int g = 1; g < Gates.Length; g++)
            if (Math.Abs(Turn(a, GateBearings[g] * Math.PI / 180)) < Math.Abs(Turn(a, GateBearings[best] * Math.PI / 180))) best = g;
        return best;
    }

    /// <summary>The corner of a street nearest a spot.</summary>
    static int NearestNode(Point p)
    {
        int best = -1; double far = double.MaxValue;
        var (cx, cy) = Cell(p, 40);
        for (int reach = 1; best < 0 && reach < 30; reach++)
            for (int x = cx - reach; x <= cx + reach; x++)
                for (int y = cy - reach; y <= cy + reach; y++)
                    if (NodeCells.TryGetValue((x, y), out var list))
                        foreach (int n in list)
                        {
                            double d = Map.Distance(p, Nodes[n]);
                            if (d < far) { far = d; best = n; }
                        }
        return best;
    }

    /// <summary>For every corner, the next corner on the shortest way to one of them. Worked out once for each place people go.</summary>
    static short[] WaysTo(int goal)
    {
        lock (Ways)
        {
            if (Ways.TryGetValue(goal, out var known)) return known;
            var next = new short[Nodes.Count];
            var far = new float[Nodes.Count];
            Array.Fill(next, (short)-1); Array.Fill(far, float.MaxValue);
            var open = new PriorityQueue<int, float>();
            far[goal] = 0; next[goal] = (short)goal; open.Enqueue(goal, 0);
            while (open.TryDequeue(out int n, out float d))
            {
                if (d > far[n]) continue;
                foreach (var (to, step) in Links[n])
                    if (d + step < far[to]) { far[to] = d + step; next[to] = (short)n; open.Enqueue(to, d + step); }
            }
            return Ways[goal] = next;
        }
    }

    /// <summary>A walk from one place to another that keeps to streets, gates and bridges.</summary>
    public static List<Point> Route(Point from, Point to)
    {
        var path = new List<Point> { from };
        Point? bridge = Map.BridgeBetween(from, to);
        bool a = InTown(from), b = InTown(to);
        if (a && b) Through(path, NearestNode(from), NearestNode(to), from, to);
        else if (a) { int gate = GateNodes[GateToward(bridge ?? to)]; Through(path, NearestNode(from), gate, from, Nodes[gate]); if (bridge is { } x) path.Add(x); }
        else if (b) { if (bridge is { } x) path.Add(x); int gate = GateNodes[GateToward(path[^1])]; Through(path, gate, NearestNode(to), Nodes[gate], to); }
        else if (bridge is { } y) path.Add(y);
        path.Add(to);
        return path;
    }

    static void Through(List<Point> path, int from, int to, Point start, Point end)
    {
        if (from < 0 || to < 0) return;
        // Next door, or over the open square: straight there.
        if (from == to && Map.Distance(start, end) < 2 * Map.Distance(start, Nodes[from])) return;
        if (OnSquare(start) && OnSquare(end)) return;
        var ways = WaysTo(to);
        if (ways[from] < 0) return;
        int first = path.Count;
        for (int n = from, guard = 0; guard < Nodes.Count; n = ways[n], guard++)
        {
            path.Add(Nodes[n]);
            if (n == to) break;
        }
        // No doubling back: if the second corner is nearer the start than the first is to it, the walk begins there, and likewise at the end.
        if (path.Count - first >= 2 && Map.Distance(start, path[first + 1]) < Map.Distance(path[first], path[first + 1])) path.RemoveAt(first);
        if (path.Count - first >= 2 && Map.Distance(end, path[^2]) < Map.Distance(path[^1], path[^2])) path.RemoveAt(path.Count - 1);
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
