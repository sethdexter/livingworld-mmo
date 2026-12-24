namespace LivingWorld.Sim;

/// <summary>
/// A piece of ploughland, by the family that works it. Nobody drew it: it began as a patch somebody dug, and has been taken
/// further out wherever the ground let them, so its outline is what stopped them.
/// </summary>
public sealed class Croft
{
    /// <summary>What one field is reckoned at, in square metres, where the work and the yield of a <see cref="Size"/> of 1 are given.</summary>
    public const double Acre = 1008;
    /// <summary>How many ways out from the middle its edge is known, and the furthest it can be.</summary>
    public const int Ways = 24; public const double Furthest = 55;
    public Point At; public double Facing; public int Family; public double Soil;
    public double Sown, Tended, Reaped;
    /// <summary>How far it reaches each way, the first along the furrows and then round.</summary>
    internal readonly double[] Out = new double[Ways];
    /// <summary>How much longer than broad they would have it, if nothing were in the way, and how large it is meant to get.</summary>
    internal double Long = 2, Meant = 1; internal bool Hemmed;
    /// <summary>What a year asks of a farmer for a field of <see cref="Size"/> 1: days to plough and sow it, and days to bring it in.</summary>
    public const double SowDays = 5, ReapDays = 6, Yields = 240;
    public double Care => Sown * (0.75 + 0.25 * Math.Min(1, Tended / 3));
    public double Size { get; private set; }

    Point[]? _edge;
    /// <summary>The outline, in order round the field. Every point of it can be seen from the middle.</summary>
    public Point[] Edge => _edge ??= Enumerable.Range(0, Ways).Select(i => Toward(i, Out[i])).ToArray();
    /// <summary>How long it is along the furrows and how broad across them, at the most.</summary>
    public (double Along, double Across) Spread { get { double a0 = 0, a1 = 0, c0 = 0, c1 = 0; for (int i = 0; i < Ways; i++) { double t = 2 * Math.PI * i / Ways, a = Out[i] * Math.Cos(t), c = Out[i] * Math.Sin(t); a0 = Math.Min(a0, a); a1 = Math.Max(a1, a); c0 = Math.Min(c0, c); c1 = Math.Max(c1, c); } return (a1 - a0, c1 - c0); } }
    internal Point Toward(double way, double metres) { double t = Facing + 2 * Math.PI * way / Ways; return new(At.X + metres * Math.Cos(t), At.Y + metres * Math.Sin(t)); }
    /// <summary>How far out the edge is in the direction of a spot.</summary>
    double Rim(Point p)
    {
        double t = (Math.Atan2(p.Y - At.Y, p.X - At.X) - Facing) / (2 * Math.PI) * Ways; t -= Math.Floor(t / Ways) * Ways; int i = (int)t % Ways, k = (i + 1) % Ways; t -= Math.Floor(t);
        // Where the way out crosses the straight line between two points of the edge.
        double step = 2 * Math.PI / Ways, a = Out[i], b = Out[k]; return a * b * Math.Sin(step) / Math.Max(1e-9, a * Math.Sin(t * step) + b * Math.Sin((1 - t) * step));
    }
    /// <summary>Whether a spot is on the field, or within so many metres of its edge.</summary>
    public bool Covers(Point p, double more = 0) { double d = Map.Distance(p, At); return d < Furthest + more && d < Rim(p) + more; }
    internal void Measure() { double sum = 0; for (int i = 0; i < Ways; i++) sum += Out[i] * Out[(i + 1) % Ways]; Size = sum * Math.Sin(2 * Math.PI / Ways) / 2 / Acre; _edge = null; }

    /// <summary>Draws the edge in until a spot is so many metres outside it. False if there is no field left to speak of.</summary>
    internal bool Yield(Point p, double clear)
    {
        double far = Map.Distance(p, At); if (far < clear + 4) return false; if (far > Furthest + clear) return true; bool cut = false;
        for (int i = 0; i < Ways; i++)
            while (Out[i] > 2 && Near(i) < clear) { Out[i] = Math.Max(2, Out[i] - 1); cut = true; }
        if (cut) { Measure(); Hemmed = false; }
        return Size > 0.12;
        // The nearest the spot comes to the line from the middle out to the edge.
        double Near(int i) { var q = Toward(i, 1); double ux = q.X - At.X, uy = q.Y - At.Y, t = Math.Clamp((p.X - At.X) * ux + (p.Y - At.Y) * uy, 0, Out[i]); return Map.Distance(p, new(At.X + ux * t, At.Y + uy * t)); }
    }
}

/// <summary>Clearing land, a little each spring.</summary>
public sealed partial class Realm
{
    readonly Dictionary<(int, int), List<Croft>> _fieldsBy = new();
    static (int, int) Acre(Point p) => ((int)Math.Floor(p.X / 64), (int)Math.Floor(p.Y / 64));
    IEnumerable<Croft> FieldsNear(Point p) { var (x, y) = Acre(p); for (int i = x - 1; i <= x + 1; i++) for (int k = y - 1; k <= y + 1; k++) if (_fieldsBy.TryGetValue((i, k), out var here)) foreach (var q in here) yield return q; }

    /// <summary>What a balk between two fields is wide, in metres, and how trodden a way must be before nobody would plough it up.</summary>
    const double Balk = 1.4, Path = 0.3;
    /// <summary>Whether a spot could go under the plough: dry, not stony or poor, and nobody's house, way or field.</summary>
    bool Ploughable(Point p, Croft? own, List<Croft> about, List<House> homes)
    {
        int c = Land.At(p); if (c < 0 || Land.Kind[c] is Terrain.Sea or Terrain.River or Terrain.Brook or Terrain.Rock || Land.Soil[c] < 50 || Tread.At(p) > Path) return false;
        foreach (var q in about) if (q != own && q.Covers(p, Balk)) return false;
        foreach (var h in homes) if (h.Pitch.Covers(p, 7)) return false;
        foreach (var s in Places) if (s.Wall is { } wall && Map.Distance(s.Centre, p) < s.Streets.Reach + 80) foreach (var run in wall.Runs) if (Off(p, run.A, run.B) < 3) return false;
        return true;
    }
    static double Off(Point p, Point a, Point b) { double x = b.X - a.X, y = b.Y - a.Y, t = Math.Clamp(((p.X - a.X) * x + (p.Y - a.Y) * y) / Math.Max(1e-9, x * x + y * y), 0, 1); return Map.Distance(p, new(a.X + x * t, a.Y + y * t)); }
    (List<Croft>, List<House>) Round(Point p) => (FieldsNear(p).ToList(), Houses.Where(h => Map.Distance(h.Pitch.Middle, p) < Croft.Furthest + 20).ToList());
    static double Lumpy(Point p, double size, int which)
    {
        double x = p.X / size, y = p.Y / size; int i = (int)Math.Floor(x), k = (int)Math.Floor(y); x -= i; y -= k; x = x * x * (3 - 2 * x); y = y * y * (3 - 2 * y);
        return (Own(i, k, which) * (1 - x) + Own(i + 1, k, which) * x) * (1 - y) + (Own(i, k + 1, which) * (1 - x) + Own(i + 1, k + 1, which) * x) * y;
    }

    /// <summary>
    /// Takes a field further out by so much. The edge moves where the going is easiest: along the furrows sooner than across them,
    /// into good soil sooner than poor, round thick wood sooner than through it, and not at all where something is in the way.
    /// </summary>
    bool Widen(Croft x, double by)
    {
        double goal = Math.Min(Math.Max(x.Meant, 0.3), x.Size + by), before = x.Size; if (x.Hemmed || goal <= before + 0.02) return false; var (about, homes) = Round(x.At);
        for (int go = 0, still = 0; go < 70 && x.Size < goal && still < 6; go++)
        {
            double scale = 4 + go; bool moved = false;
            for (int i = 0; i < Croft.Ways; i++)
            {
                double t = 2 * Math.PI * i / Croft.Ways, shape = 1 / Math.Sqrt(Math.Pow(Math.Cos(t) / Math.Sqrt(x.Long), 2) + Math.Pow(Math.Sin(t) * Math.Sqrt(x.Long), 2)), r = x.Out[i] + 1; if (r > Croft.Furthest) continue;
                double a = x.Out[(i + 1) % Croft.Ways], b = x.Out[(i + Croft.Ways - 1) % Croft.Ways]; if (r > Math.Min(a, b) * 1.45 + 3) continue;
                var p = x.Toward(i, r); int c = Land.At(p); if (c < 0) continue;
                double easy = 0.55 + 0.5 * Land.Soil[c] / 255.0 + 0.55 * (Lumpy(p, 17, 25) - 0.5) - 0.45 * Land.Trees[c] / 255.0; if (r > scale * shape * easy) continue;
                // Its own way out, and the new ground on either side of it.
                if (!Ploughable(p, x, about, homes) || !Ploughable(Map.Between(p, x.Toward(i + 1, a), 0.5), x, about, homes) || !Ploughable(Map.Between(p, x.Toward(i - 1, b), 0.5), x, about, homes)) continue;
                x.Out[i] = r; moved = true;
            }
            if (moved) { x.Measure(); still = 0; } else if (go > 20) still++;
        }
        x.Measure(); if (x.Size < before + 0.03) x.Hemmed = true; if (x.Size <= before) return false;
        double soil = Land.Soil[Land.At(x.At)] / 255.0; int n = 1; Family? f = x.Family >= 0 ? Families[x.Family] : null; var cells = new HashSet<int> { Land.At(x.At) };
        for (int i = 0; i < Croft.Ways; i++) { int c = Land.At(x.Toward(i, x.Out[i] * 0.7)); soil += Land.Soil[c] / 255.0; n++; if (x.Out[i] > 8) cells.Add(c); }
        foreach (int c in cells) if (Land.Trees[c] > 0) { double logs = Math.Min(4, Land.Fell(c, 40)); if (f != null) f.Stock[(int)Ware.Log] += (float)logs; }
        x.Soil = 0.3 + soil / n; x.Sown *= before / x.Size; return true;
    }

    /// <summary>Somebody takes new ground under the plough: the best soil they can find without too long a walk, by preference beside a field already there.</summary>
    Croft? Clear(Family f, Settlement s)
    {
        Point best = default; double most = double.MinValue, turn = 0;
        for (int i = 0; i < 70; i++)
        {
            Point at; double facing; bool joins = false;
            var by = f.Fields.Count > 0 && i % 2 == 0 ? f.Fields[_rng.Next(f.Fields.Count)] : Fields.Count > 0 && i % 4 == 1 ? Fields[Fields.Count - 1 - _rng.Next(Math.Min(Fields.Count, 60))] : null;
            // Beside another field the furrows run with its own. Alone, they run along the slope, as water would have it.
            if (by != null && Map.Distance(by.At, s.Centre) < 3000) { int way = _rng.Next(Croft.Ways); at = by.Toward(way, by.Out[way] + Balk + 6 + 5 * _rng.Unit()); facing = by.Facing + (_rng.Unit() - 0.5) * 0.24; joins = true; }
            else { double r = s.Streets.Reach + 12 + 900 * _rng.Unit() * _rng.Unit() * (1 + i / 20), a = 2 * Math.PI * _rng.Unit(); at = new(s.Centre.X + r * Math.Cos(a), s.Centre.Y + r * Math.Sin(a)); facing = AlongTheSlope(at, 2 * Math.PI * _rng.Unit()); }
            double far = Map.Distance(at, s.Centre); if (far < s.Streets.Reach + 8 || Places.Any(o => o != s && o.Living && Map.Distance(o.Centre, at) < o.Streets.Reach + 30)) continue;
            double soil = 0, trees = 0; int n = 0;
            for (int k = 0; k < 9; k++) { double a = k * Math.PI / 4, r = k == 8 ? 0 : 18; int c = Land.At(new(at.X + r * Math.Cos(a), at.Y + r * Math.Sin(a))); if (c < 0 || Land.Kind[c] is Terrain.Sea or Terrain.River or Terrain.Brook or Terrain.Rock) continue; soil += Land.Soil[c] / 255.0; trees += Land.Trees[c] / 255.0; n++; }
            if (n < 5 || soil / 9 < 0.22) continue;
            double worth = soil / 9 * 1100 - far - trees / 9 * 420 + (joins ? 60 : 0); if (worth <= most) continue;
            var (about, homes) = Round(at); bool good = Ploughable(at, null, about, homes);
            for (int k = 0; k < 8 && good; k++) good = Ploughable(new(at.X + 5.5 * Math.Cos(k * Math.PI / 4), at.Y + 5.5 * Math.Sin(k * Math.PI / 4)), null, about, homes);
            if (good) { most = worth; best = at; turn = facing; }
        }
        s.Lie.FarField = most == double.MinValue ? 3000 : 0.8 * s.Lie.FarField + 0.2 * Map.Distance(best, s.Centre);
        if (most == double.MinValue) return null;
        // Some like long narrow strips and some a broad close, and some are content with little.
        int key = (int)(best.X * 7 + best.Y * 13); var x = new Croft { At = best, Facing = turn, Family = f.Id, Long = 1.2 + 4.3 * Own(key, f.Id, 26), Meant = 0.4 + 2.4 * Math.Pow(Own(key, f.Id, 27), 1.6) };
        var (near, houses) = Round(best); for (int i = 0; i < Croft.Ways; i++) { x.Out[i] = 4.5; while (x.Out[i] > 1 && !Ploughable(x.Toward(i, x.Out[i]), null, near, houses)) x.Out[i] -= 0.5; } x.Measure(); if (!Widen(x, 0.5)) x.Soil = 0.3 + Land.Soil[Land.At(best)] / 255.0;
        Fields.Add(x); f.Fields.Add(x);
        if (!_fieldsBy.TryGetValue(Acre(best), out var list)) _fieldsBy[Acre(best)] = list = new(); list.Add(x);
        return x;
    }
    double AlongTheSlope(Point p, double orElse)
    {
        float H(double dx, double dy) => Land.At(new(p.X + dx, p.Y + dy)) is >= 0 and var c ? Land.Height[c] : 0;
        double x = H(40, 0) - H(-40, 0), y = H(0, 40) - H(0, -40); return x * x + y * y < 1e-6 ? orElse : Math.Atan2(y, x) + Math.PI / 2;
    }
    void GiveUp(Croft x) { Fields.Remove(x); if (x.Family >= 0) Families[x.Family].Fields.Remove(x); if (_fieldsBy.TryGetValue(Acre(x.At), out var list)) list.Remove(x); }
    /// <summary>Somebody else has need of a spot. A field gives up the corner that is in the way, or all of it, and whoever works it is paid for what they lose.</summary>
    void MakeWay(Settlement s, Point p, double clear)
    {
        foreach (var x in FieldsNear(p).Where(x => x.Covers(p, clear)).ToList())
        {
            double had = x.Size; bool left = x.Yield(p, clear); double lost = left ? had - x.Size : had; if (lost < 0.001 && left) continue;
            long pay = Math.Min(s.Treasury, (long)(600 * lost)); s.Treasury -= pay; if (x.Family >= 0) Families[x.Family].Coins += pay; if (!left) GiveUp(x);
        }
    }
}
