using System.Collections.Concurrent;
namespace LivingWorld.Sim;

/// <summary>
/// Where people build. Nobody lays out streets or marks plots. The first families settle round the market, later ones
/// look for a place that suits them, and the paths they wear to their doors draw the next ones on.
/// </summary>
public sealed partial class Ground
{
    /// <summary>How much of a plot a house may take, in metres each way from its middle, and how near two houses may stand.</summary>
    const double Half = 4.5, Beside = 9.3, Askew = 12.4;
    /// <summary>The ground this many metres before a door is kept clear, for the family and for whoever passes.</summary>
    const double Doorstep = 6.5;

    readonly List<Plot> _homes = new();
    readonly Dictionary<Point, Plot> _plotAt = new();
    readonly Dictionary<(int, int), List<Plot>> _pinned = new();

    /// <summary>Every place somebody has built a home, in the order they came.</summary>
    public IReadOnlyList<Plot> Homes => _homes;

    static (int, int) Square(Point p) => ((int)Math.Floor(p.X / 16), (int)Math.Floor(p.Y / 16));
    void Pin(Plot plot) { if (!_pinned.TryGetValue(Square(plot.At), out var here)) _pinned[Square(plot.At)] = here = new(); here.Add(plot); }
    IEnumerable<Plot> Around(Point p, int squares = 1)
    {
        var (cx, cy) = Square(p);
        for (int x = cx - squares; x <= cx + squares; x++) for (int y = cy - squares; y <= cy + squares; y++)
            if (_pinned.TryGetValue((x, y), out var here)) foreach (var plot in here) yield return plot;
    }

    static Point DoorOf(Plot plot) => new(plot.At.X + Doorstep * Math.Cos(plot.Facing), plot.At.Y + Doorstep * Math.Sin(plot.Facing));

    /// <summary>True if a spot is within so many metres of the middle of somebody's home or an inn.</summary>
    public bool OnPlot(Point p, double within) => Around(p, 1 + (int)(within / 16)).Any(q => Map.Distance(p, q.At) < within);

    /// <summary>Somebody starts to build: from now on people walk round it.</summary>
    internal void Settle(Plot home) 
    {
        _homes.Add(home); Block(home);
        int cx = (int)((home.At.X - TownAt) / Tread.Cell), cy = (int)((home.At.Y - TownAt) / Tread.Cell);
        for (int y = Math.Max(1, cy - 2); y <= Math.Min(TownSide - 2, cy + 2); y++) for (int x = Math.Max(1, cx - 2); x <= Math.Min(TownSide - 2, cx + 2); x++)
            if (_solid[(y + TownY) * Tread.Wide + x + TownX]) _town.Cost[y * TownSide + x] = 0;
    }

    // ---- choosing a place ----

    /// <summary>The best of the places somebody would look at, or null if none of them will do.</summary>
    /// <param name="known">Homes of people they know, near which they look first.</param>
    /// <param name="gate">The gate they leave by for work, or -1 if they work in town.</param>
    internal Plot? Look(ref Rng rng, in Nature who, IReadOnlyList<Point> known, int gate)
    {
        Plot? best = null; double least = double.MaxValue;
        for (int i = 0, seen = 0; i < 160 && seen < 9; i++)
        {
            var by = known.Count > 0 && i % 2 == 0 ? known[rng.Next(known.Count)] : _homes.Count > 0 && rng.Chance(0.93) ? _homes[rng.Next(_homes.Count)].At : TownPlan.Plots[rng.Next(TownPlan.InnPlots)].At;
            double a = 2 * Math.PI * rng.Unit(), r = 9.4 + 26 * rng.Unit() * rng.Unit();
            var at = new Point(by.X + r * Math.Cos(a), by.Y + r * Math.Sin(a));
            if (Suits(at, ref rng) is not { } plot) continue;
            seen++;
            int c = _town.Near(DoorOf(plot)), beside = 0;
            if (c < 0 || _to[0][c] == int.MaxValue) continue;
            foreach (var q in Around(plot.At)) if (Map.Distance(q.At, plot.At) < 17) beside++;
            // All of it counted in metres they would walk.
            double felt = _to[0][c] * Tread.Cell / 100.0 * (0.7 + 0.6 * (1 - who.Restless))
                + (gate >= 0 && _to[gate + 1][c] < int.MaxValue ? _to[gate + 1][c] * Tread.Cell / 100.0 * 0.7 : 0)
                + beside * 60 * (0.6 - who.Sociable)
                - 90 * WearAt(new(plot.At.X + 8 * Math.Cos(plot.Facing), plot.At.Y + 8 * Math.Sin(plot.Facing)));
            if (known.Count > 0) felt += 0.35 * known.Min(k => Map.Distance(k, plot.At));
            if (felt < least) { least = felt; best = plot; }
        }
        return best;
    }

    /// <summary>
    /// How a house would stand at a spot: looking on to the best path near by, square with a neighbour if it is nearly so already.
    /// Null if it would stand on a path, too near something, or before somebody's door.
    /// </summary>
    Plot? Suits(Point at, ref Rng rng)
    {
        if (TownPlan.OnSquare(at, 6) || TownPlan.Radius(at) > TownPlan.WallAt(Map.Bearing(at)) - 16 || TownPlan.LandmarkAt(at, 7) != null || WearAt(at) > 0.3) return null;
        double facing = 0, most = -1, turn = rng.Unit() * 2 * Math.PI;
        for (int k = 0; k < 12; k++)
        {
            double a = turn + k * Math.PI / 6, cos = Math.Cos(a), sin = Math.Sin(a);
            double path = Math.Max(WearAt(new(at.X + 8 * cos, at.Y + 8 * sin)), Math.Max(WearAt(new(at.X + 11 * cos, at.Y + 11 * sin)) * 0.95, WearAt(new(at.X + 14 * cos, at.Y + 14 * sin)) * 0.8)) + 0.05 * rng.Unit();
            if (path > most) { most = path; facing = a; }
        }
        // Nobody measures, but nobody builds askew to the house next door either if they can help it.
        double nearest = 20;
        foreach (var q in Around(at))
        {
            double d = Map.Distance(q.At, at); if (d >= nearest) continue;
            double off = Math.IEEERemainder(facing - q.Facing, Math.PI / 2);
            if (Math.Abs(off) < 0.5) { nearest = d; facing -= off * 0.85; }
        }
        var plot = new Plot(at, facing, TownPlan.Radius(at)); var door = DoorOf(plot);
        double fx = Math.Cos(facing), fy = Math.Sin(facing);
        foreach (var q in Around(at))
        {
            double d = Map.Distance(q.At, at), off = Math.Abs(Math.IEEERemainder(facing - q.Facing, Math.PI / 2));
            if (d < Beside + (Askew - Beside) * Math.Min(1, off / 0.5)) return null;
            if (Map.Distance(DoorOf(q), at) < Half + 3.4 || Map.Distance(q.At, door) < Half + 3) return null;
        }
        if (!Open(door)) return null;
        // Not across a path: every part of the floor has to be ground few people walk on.
        for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++)
        {
            var p = new Point(at.X + 3.6 * (i * fx - j * fy), at.Y + 3.6 * (i * fy + j * fx));
            if (!Open(p) || WearAt(p) > 0.42) return null;
        }
        return plot;
    }

    // ---- how a town grows up ----

    static readonly ConcurrentDictionary<int, Lazy<Ground>> Grown_ = new();
    /// <summary>The ground of a town with so many homes, already trodden by those who lived there before the story starts.</summary>
    public static Ground Of(int homes)
    {
        // Towns of nearly the same size share their beginnings.
        int size = Math.Max(100, (homes + 249) / 250 * 250);
        var old = Grown_.GetOrAdd(size, n => new(() => Found(n))).Value;
        var ground = new Ground((float[])old._wear.Clone(), old._homes.Take(homes));
        for (int i = 0; i < ground._to.Length; i++) ground._to[i] = old._to[i];
        for (int i = 0; i < ground._out.Length; i++) ground._out[i] = old._out[i];
        return ground;
    }

    static Ground Found(int homes)
    {
        var g = new Ground(new float[Tread.Wide * Tread.Deep], Array.Empty<Plot>());
        var rng = new Rng(20261224); var nobody = Array.Empty<Point>();
        Think(true); Years(120); Think(true);
        while (g._homes.Count < homes)
        {
            int more = Math.Min(homes - g._homes.Count, Math.Max(25, g._homes.Count / 9)), failed = 0;
            for (int i = 0; i < more && failed < 400; i++)
            {
                double work = rng.Unit();       // most who leave town for work go to the fields
                if (g.Look(ref rng, Nature.Of((int)(rng.NextU64() >> 33)), nobody, work < 0.4 ? 4 : work < 0.5 ? 2 : work < 0.53 ? 0 : -1) is not { } home) { i--; failed++; continue; }
                g._homes.Add(home); g.Block(home);
            }
            Years(160 + more);
            Think(false);
            if (failed >= 400) break;
        }
        for (int i = 0; i < 3; i++) { Years(600); Think(true); }
        while (g._homes.Count < homes) g._homes.Add(TownPlan.Plots[TownPlan.InnPlots + g._homes.Count]);      // no room left within the walls: never in practice
        return g;

        void Think(bool all) { g.Weigh(); Parallel.For(0, g._to.Length + (all ? g._out.Length : 0), i => { if (i < g._to.Length) g.Think(i); else g.ThinkOut(i - g._to.Length); }); }
        void Years(int walks)
        {
            for (int i = 0; i < g._wear.Length; i++) g._wear[i] *= 0.8f;
            Point Home() => g._homes.Count > 0 && rng.Chance(0.95) ? g._homes[rng.Next(g._homes.Count)].At : TownPlan.Plots[rng.Next(TownPlan.InnPlots)].At;
            for (int i = 0; i < walks; i++)
            {
                double what = rng.Unit();
                Point to = what < 0.35 ? TownPlan.Stalls[rng.Next(TownPlan.Stalls.Length)].Front : what < 0.65 ? Home()
                    : what < 0.87 ? Map.Scatter(rng.Next(520), Map.Farms, 25) : what < 0.95 ? Map.Scatter(rng.Next(160), Map.Forest, 27) : Map.Scatter(rng.Next(9), Map.Mine, 17);
                g.Walked(g.Way(Home(), to, i), 0.2f);
            }
        }
    }
}
