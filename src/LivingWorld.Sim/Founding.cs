using System.Collections.Concurrent;
namespace LivingWorld.Sim;

/// <summary>
/// The ground one house has: as many cells of 2 m across the front as <paramref name="Wide"/>, from <paramref name="Left"/>,
/// and <paramref name="Deep"/> back from the front wall, which stands 4 m before <see cref="Plot.At"/>. Measured as the house
/// is drawn: the front toward +z, and +x to a quarter turn on from the way it faces.
/// </summary>
public readonly record struct Pitch(Plot Place, int Left, int Wide, int Deep)
{
    public const double Front = 4;
    internal double X0 => Wide < 0 ? -4.5 : Left * 2; internal double X1 => Wide < 0 ? 4.5 : (Left + Wide) * 2;
    internal double Z0 => Wide < 0 ? -4.5 : Front - 2 * Deep; internal double Z1 => Wide < 0 ? 4.5 : Front;
    /// <summary>An inn stands in the middle of its plot and fills it.</summary>
    internal static Pitch OfInn(Plot plot) => new(plot, 0, -1, 0);

    /// <summary>A spot measured from the house's own middle, on the map.</summary>
    public Point On(double x, double z)
    {
        double cos = Math.Cos(Place.Facing), sin = Math.Sin(Place.Facing);
        return new(Place.At.X + z * cos - x * sin, Place.At.Y + z * sin + x * cos);
    }
    public (double X, double Z) Of(Point p)
    {
        double cos = Math.Cos(Place.Facing), sin = Math.Sin(Place.Facing), dx = p.X - Place.At.X, dy = p.Y - Place.At.Y;
        return (dy * cos - dx * sin, dx * cos + dy * sin);
    }
    public Point Middle => On((X0 + X1) / 2, (Z0 + Z1) / 2);
    /// <summary>The step before the door.</summary>
    public Point Door => On((X0 + X1) / 2, Z1 + 1.5);
    internal double Reach => Math.Sqrt((X1 - X0) * (X1 - X0) + (Z1 - Z0) * (Z1 - Z0)) / 2;
    public bool Covers(Point p, double more = 0) { var (x, z) = Of(p); return x > X0 - more && x < X1 + more && z > Z0 - more && z < Z1 + more; }

    /// <summary>True if this ground, reaching so far forward of its front, comes nearer to another's than <paramref name="gap"/>.</summary>
    internal bool Meets(in Pitch other, double gap, double forward = 0)
    {
        if (Map.Distance(Middle, other.Middle) > Reach + other.Reach + gap + forward) return false;
        return !Parted(this, forward, other, 0, gap) && !Parted(other, 0, this, forward, gap);

        // Two squared-off shapes are apart if they are apart along one of their own sides.
        static bool Parted(in Pitch a, double af, in Pitch b, double bf, double gap)
        {
            double x0 = double.MaxValue, x1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
            for (int i = 0; i < 4; i++)
            {
                var (x, z) = a.Of(b.On(i % 2 == 0 ? b.X0 : b.X1, i < 2 ? b.Z0 : b.Z1 + bf));
                x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); z0 = Math.Min(z0, z); z1 = Math.Max(z1, z);
            }
            return x0 > a.X1 + gap || x1 < a.X0 - gap || z0 > a.Z1 + af + gap || z1 < a.Z0 - gap;
        }
    }
}

/// <summary>
/// Where people build. Nobody lays out streets or marks plots. The first families settle round the market, and later ones
/// as near to it as they can: against a neighbour's side wall if they may, which saves a wall and keeps both warm. The lanes
/// are what is left between, because nobody may shut in a door or close a way that others need.
/// </summary>
public sealed partial class Ground
{
    /// <summary>How near two houses may stand; the ground before a front that nobody may build on; and the narrowest and widest lane left when building across from somebody.</summary>
    const double Gap = 0.2, Forecourt = 2.6, Lane = 3.2, WidestLane = 5.5;
    /// <summary>The furthest anybody will be made to go round a new house to where they could walk before, in metres.</summary>
    const int GoesRound = 70;

    readonly List<Pitch> _homes = new();
    readonly Dictionary<Point, Pitch> _plotAt = new();
    readonly Dictionary<(int, int), List<Pitch>> _pinned = new();

    /// <summary>The ground of every home somebody has built, in the order they came.</summary>
    public IReadOnlyList<Pitch> Homes => _homes;

    static (int, int) Square(Point p) => ((int)Math.Floor(p.X / 16), (int)Math.Floor(p.Y / 16));
    void Pin(Pitch pitch) { if (!_pinned.TryGetValue(Square(pitch.Middle), out var here)) _pinned[Square(pitch.Middle)] = here = new(); here.Add(pitch); }
    IEnumerable<Pitch> Around(Point p, int squares = 1)
    {
        var (cx, cy) = Square(p);
        for (int x = cx - squares; x <= cx + squares; x++) for (int y = cy - squares; y <= cy + squares; y++)
            if (_pinned.TryGetValue((x, y), out var here)) foreach (var pitch in here) yield return pitch;
    }

    static Point DoorOf(Pitch pitch) => pitch.Door;

    /// <summary>True if a spot is on somebody's ground or an inn's, or within so many metres of it.</summary>
    public bool OnPlot(Point p, double within = 0) => Around(p, 1 + (int)(within / 16)).Any(q => q.Covers(p, within));

    /// <summary>Somebody starts to build: from now on people walk round it.</summary>
    internal void Settle(Pitch home) { _homes.Add(home); Block(home); }

    // ---- choosing a place ----

    /// <summary>The best of the places somebody would look at, or null if none of them will do.</summary>
    /// <param name="known">Homes of people they know, near which they look first.</param>
    /// <param name="gate">The gate they leave by for work, or -1 if they work in town.</param>
    /// <param name="wide">The front they want and the depth behind it, in cells.</param>
    internal Pitch? Look(ref Rng rng, in Nature who, IReadOnlyList<Point> known, int gate, int wide, int deep)
    {
        Pitch? best = null; double least = double.MaxValue;
        for (int i = 0, seen = 0; i < 260 && seen < 12; i++)
        {
            Pitch by;
            if (known.Count > 0 && i % 2 == 0) { if (!_plotAt.TryGetValue(known[rng.Next(known.Count)], out by)) continue; }
            else by = _homes.Count > 0 && rng.Chance(0.95) ? _homes[rng.Next(_homes.Count)] : Pitch.OfInn(TownPlan.Plots[rng.Next(TownPlan.InnPlots)]);
            var pitch = Beside(by, wide, deep, ref rng, out bool shares);
            int c = _town.At(pitch.Door);
            if (c < 0 || _to[0][c] == int.MaxValue) continue;
            // All of it counted in metres they would walk.
            double felt = _to[0][c] * Tread.Fine / 100.0 * (0.9 + 0.5 * (1 - who.Restless))
                + (gate >= 0 && _to[gate + 1][c] < int.MaxValue ? _to[gate + 1][c] * Tread.Fine / 100.0 * 0.3 : 0)
                - (shares ? 45 + 30 * who.Sociable : 0)
                - 40 * WearAt(pitch.On(0, Pitch.Front + 3));
            if (known.Count > 0) felt += 0.35 * known.Min(k => Map.Distance(k, pitch.Place.At));
            if (felt >= least || !Suits(pitch)) continue;
            seen++; least = felt; best = pitch;
        }
        return best;
    }

    /// <summary>A place near somebody's house: against its side, back to back with it, across the lane, round the corner, or a little way off.</summary>
    internal static Pitch Beside(Pitch by, int wide, int deep, ref Rng rng, out bool shares)
    {
        double how = rng.Unit(), askew = (rng.Unit() + rng.Unit() - 1) * 0.16, facing = by.Place.Facing;
        int left = wide >= Architect.Widest ? -wide / 2 : -2 + rng.Next(Architect.Widest - wide + 1);
        double x0 = left * 2, x1 = x0 + wide * 2, z0 = Pitch.Front - 2 * deep, slack = 0.25 + Math.Abs(askew) * 8 * rng.Unit();
        shares = false;
        double x, z;            // where its own middle comes, as the neighbour measures
        if (how < 0.62)
        {
            // In a row: the fronts are more or less in line.
            bool right = rng.Chance(0.5); shares = true;
            x = right ? by.X1 + slack - x0 : by.X0 - slack - x1; z = by.Z1 - Pitch.Front + (rng.Unit() - 0.5) * 0.9; facing += askew;
        }
        else if (how < 0.76) { x = by.X0 + (by.X1 - by.X0) * rng.Unit(); z = by.Z0 - slack + z0; facing += Math.PI + askew; shares = true; }
        else if (how < 0.88) { x = by.X0 + (by.X1 - by.X0) * rng.Unit(); z = by.Z1 + Lane + (WidestLane - Lane) * rng.Unit() + Pitch.Front; facing += Math.PI + 2 * askew; }
        else if (how < 0.95)
        {
            // The end of a row turns the corner.
            bool right = rng.Chance(0.5); double turn = right ? Math.PI / 2 : -Math.PI / 2; shares = true;
            x = right ? by.X1 + slack - z0 : by.X0 - slack + z0; z = by.Z1 - (right ? x1 : -x0) - 0.6 * rng.Unit(); facing += turn + askew;
        }
        else { double a = 2 * Math.PI * rng.Unit(), r = 14 + 22 * rng.Unit(); x = r * Math.Cos(a); z = r * Math.Sin(a); facing += (rng.Unit() - 0.5) * 2; }
        var at = by.On(x, z);
        return new Pitch(new Plot(at, facing, TownPlan.Radius(at)), left, wide, deep);
    }

    /// <summary>Whether somebody may build there: not on the square, on a well-trodden way or before a neighbour's door, and nobody is shut in or sent a long way round.</summary>
    bool Suits(in Pitch pitch)
    {
        var middle = pitch.Middle;
        if (TownPlan.OnSquare(middle, 1 + pitch.Reach) || TownPlan.Radius(middle) + pitch.Reach > TownPlan.WallAt(Map.Bearing(middle)) - 9 || TownPlan.LandmarkAt(middle, pitch.Reach + 1.5) != null) return false;
        if (!Open(pitch.Door)) return false;
        foreach (var q in Around(middle, 2)) if (pitch.Meets(q, Gap) || pitch.Meets(q, 0, Forecourt) || q.Meets(pitch, 0, Forecourt)) return false;
        int trodden = 0, all = 0;
        foreach (int c in CellsOf(pitch, 0)) { all++; if (_worn[c] > 0.4) trodden++; if (_worn[c] > 0.75 || _solid[c]) return false; }
        return trodden * 5 <= all && LeavesWaysOpen(pitch);
    }

    [ThreadStatic] static int[]? _steps;
    [ThreadStatic] static Queue<int>? _queue;
    bool LeavesWaysOpen(in Pitch pitch)
    {
        const int Half = 24, Side = 2 * Half + 1;
        var steps = _steps ??= new int[Side * Side]; var queue = _queue ??= new(); queue.Clear();
        int mid = FineAt(pitch.Middle), mx = mid % TownSide, my = mid / TownSide;
        if (mx < Half || my < Half || mx >= TownSide - Half || my >= TownSide - Half) return false;
        for (int y = 0; y < Side; y++) for (int x = 0; x < Side; x++) steps[y * Side + x] = _solid[(my + y - Half) * TownSide + mx + x - Half] ? -2 : -1;
        int Here(int c) => (c / TownSide - my + Half) * Side + c % TownSide - mx + Half;
        foreach (int c in CellsOf(pitch)) steps[Here(c)] = -3;
        int door = Here(FineAt(pitch.Door));
        if (steps[door] != -1) return false;
        steps[door] = 0; queue.Enqueue(door);
        while (queue.TryDequeue(out int c))
        {
            int x = c % Side, y = c / Side;
            if (x > 0 && steps[c - 1] == -1) { steps[c - 1] = steps[c] + 1; queue.Enqueue(c - 1); }
            if (x < Side - 1 && steps[c + 1] == -1) { steps[c + 1] = steps[c] + 1; queue.Enqueue(c + 1); }
            if (y > 0 && steps[c - Side] == -1) { steps[c - Side] = steps[c] + 1; queue.Enqueue(c - Side); }
            if (y < Side - 1 && steps[c + Side] == -1) { steps[c + Side] = steps[c] + 1; queue.Enqueue(c + Side); }
        }
        // Everyone about still gets out of their door, and to the new one.
        foreach (var q in Around(pitch.Middle, 2))
        {
            var step = q.Door; if (Math.Abs(step.X - pitch.Middle.X) > 30 || Math.Abs(step.Y - pitch.Middle.Y) > 30) continue;
            int c = FineAt(step);
            if (!AnyNear(c, s => s >= 0)) return false;
        }
        // Round the new house it is no great way from the back to the front.
        for (int k = 0; k < 8; k++)
        {
            double x = k % 4 < 2 ? pitch.X0 - 1.6 : pitch.X1 + 1.6, z = k % 2 == 0 ? pitch.Z0 - 1.6 : pitch.Z1 + 1.6;
            if (k >= 4) { x = (pitch.X0 + pitch.X1) / 2; z = pitch.Z0 - 1.6; }
            int c = FineAt(pitch.On(x, z));
            if (steps[Here(c)] > GoesRound / Tread.Fine) return false;
        }
        return true;

        bool AnyNear(int c, Func<int, bool> fits)
        {
            for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { int h = Here(c + y * TownSide + x); if (h >= 0 && h < steps.Length && fits(steps[h])) return true; }
            return false;
        }
    }

    // ---- how a town grows up ----

    static readonly ConcurrentDictionary<int, Lazy<Ground>> Grown_ = new();
    /// <summary>The ground of a town with so many homes, already trodden by those who lived there before the story starts.</summary>
    public static Ground Of(int homes)
    {
        // Towns of nearly the same size share their beginnings.
        int size = Math.Max(100, (homes + 249) / 250 * 250);
        var old = Grown_.GetOrAdd(size, n => new(() => Found(n))).Value;
        var ground = new Ground((float[])old._wear.Clone(), (float[])old._worn.Clone(), old._homes.Take(homes));
        for (int i = 0; i < ground._to.Length; i++) ground._to[i] = old._to[i];
        for (int i = 0; i < ground._out.Length; i++) ground._out[i] = old._out[i];
        return ground;
    }

    static Ground Found(int homes)
    {
        var g = new Ground(new float[Tread.Wide * Tread.Deep], new float[TownSide * TownSide], Array.Empty<Pitch>());
        var rng = new Rng(20261224); var nobody = Array.Empty<Point>();
        Think(true); Years(160); Think(true);
        while (g._homes.Count < homes)
        {
            int more = Math.Min(homes - g._homes.Count, Math.Max(25, g._homes.Count / 9)), failed = 0;
            for (int i = 0; i < more && failed < 400; i++)
            {
                double work = rng.Unit();       // most who leave town for work go to the fields
                int wide = Architect.FrontFor(1 + rng.Next(6), 0.3 + 1.9 * rng.Unit() * rng.Unit() + 0.4 * rng.Unit()), deep = 2 + rng.Next(3);
                if (g.Look(ref rng, Nature.Of((int)(rng.NextU64() >> 33)), nobody, work < 0.4 ? 4 : work < 0.5 ? 2 : work < 0.53 ? 0 : -1, wide, deep) is not { } home) { i--; failed++; continue; }
                g._homes.Add(home); g.Block(home);
            }
            Years(160 + more);
            Think(false);
            if (failed >= 400) throw new InvalidOperationException($"There is no room for {homes} homes inside a wall {TownPlan.WallRadius} m out: {g._homes.Count} fit.");
        }
        for (int i = 0; i < 3; i++) { Years(600); Think(true); }
        return g;

        void Think(bool all) { g.Weigh(); Parallel.For(0, g._to.Length + (all ? g._out.Length : 0), i => { if (i < g._to.Length) g.Think(i); else g.ThinkOut(i - g._to.Length); }); }
        void Years(int walks)
        {
            for (int i = 0; i < g._wear.Length; i++) g._wear[i] *= 0.8f;
            for (int i = 0; i < g._worn.Length; i++) g._worn[i] *= 0.8f;
            Point Home() => g._homes.Count > 0 && rng.Chance(0.95) ? g._homes[rng.Next(g._homes.Count)].Place.At : TownPlan.Plots[rng.Next(TownPlan.InnPlots)].At;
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
