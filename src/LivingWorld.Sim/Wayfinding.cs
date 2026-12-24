using System.Collections.Concurrent;
namespace LivingWorld.Sim;

/// <summary>The numbers behind finding a way and wearing the ground.</summary>
public static class Tread
{
    /// <summary>The wear grid: square cells of this many metres, from this corner, so many across and down.</summary>
    public const int Cell = 4, West = -1800, North = -1700, Wide = 948, Deep = 924;
    /// <summary>In the town and close round it the ground is known more finely, in cells of this many metres: its lanes are narrow.</summary>
    public const int Fine = 2;
    /// <summary>How much of a step bare earth saves, against rough grass.</summary>
    public const double Easier = 0.45;
    /// <summary>One walk in so many is followed over the ground. Each stands for the rest.</summary>
    public const int OneIn = 400;
    /// <summary>What a followed walk wears off the grass left in a cell, and what is left of the wear a day later.</summary>
    public const float Wears = 0.18f, Keeps = 0.975f;
    /// <summary>The ground is looked over again every so many days.</summary>
    public const int Every = 2;
    /// <summary>How much harder going the worst of the open ground is than the best: tussocks, hollows and wet patches.</summary>
    public const double Uneven = 0.4, UnevenOutside = 1.0;
    /// <summary>The same as <see cref="Easier"/> outside the walls, where the going is rougher and a beaten track worth more.</summary>
    public const double EasierOutside = 0.62;
}

/// <summary>
/// The ground people walk on. There are no roads. Everyone finds their own way round what stands in it, and would
/// sooner walk where others have trodden the grass down, so paths come where many want to go and grow over when
/// nobody does. Nothing here is drawn from a plan but the things that are in the way.
/// </summary>
public sealed partial class Ground
{
    const int Coarse = 3;
    /// <summary>The finer ground is a square with the market in its middle, a little wider than the wall. Its corner falls on a corner of the wide grid.</summary>
    public const int TownAt = -((int)(TownPlan.WallRadius + 60) / 20 * 20), TownSide = -2 * TownAt / Tread.Fine;
    /// <summary>The number of the fine cell a spot is in, or -1 outside the fine ground.</summary>
    static int FineAt(Point p) => p.X < TownAt || p.Y < TownAt || p.X >= -TownAt || p.Y >= -TownAt ? -1 : (int)((p.Y - TownAt) / Tread.Fine) * TownSide + (int)((p.X - TownAt) / Tread.Fine);
    static Point FineMiddle(int c) => new(TownAt + (c % TownSide + 0.5) * Tread.Fine, TownAt + (c / TownSide + 0.5) * Tread.Fine);

    /// <summary>A stretch of ground cut into cells, with what a step over each costs. Nought is something in the way.</summary>
    sealed class Field
    {
        public readonly int W, H, Size; public readonly double X0, Y0; public readonly byte[] Cost;
        /// <summary>What a search writes down as it goes. Each thread has its own, so many can look for their way at once.</summary>
        sealed class Notes
        {
            public int[] Far = Array.Empty<int>(), From = Array.Empty<int>(), Seen = Array.Empty<int>(), Cells = new int[4096], After = new int[4096];
            public readonly int[] First = new int[Ring]; public int Run;
            public const int Ring = 1024;
        }
        [ThreadStatic] static Notes? _notes;
        public Field(int w, int h, int size, double x0, double y0) { W = w; H = h; Size = size; X0 = x0; Y0 = y0; Cost = new byte[w * h]; }
        public bool Has(Point p) => p.X >= X0 && p.Y >= Y0 && p.X < X0 + W * Size && p.Y < Y0 + H * Size;
        public int At(Point p) => Has(p) ? (int)((p.Y - Y0) / Size) * W + (int)((p.X - X0) / Size) : -1;
        public Point Middle(int c) => new(X0 + (c % W + 0.5) * Size, Y0 + (c / W + 0.5) * Size);
        public bool Open(Point p) { int c = At(p); return c >= 0 && Cost[c] > 0; }

        /// <summary>The open cell nearest a spot, or -1 if there is none about.</summary>
        public int Near(Point p)
        {
            int c = At(p);
            if (c < 0 || Cost[c] > 0) return c;
            int best = -1; double far = double.MaxValue; int cx = c % W, cy = c / W;
            for (int r = 1; r <= 9 && best < 0; r++)
                for (int y = Math.Max(0, cy - r); y <= Math.Min(H - 1, cy + r); y++)
                    for (int x = Math.Max(0, cx - r); x <= Math.Min(W - 1, cx + r); x++)
                        if (Cost[y * W + x] > 0 && Map.Distance(p, Middle(y * W + x)) is var d && d < far) { far = d; best = y * W + x; }
            return best;
        }

        /// <summary>What it costs to get to one cell from every other.</summary>
        public int[] Flow(int goal)
        {
            var far = new int[W * H]; Array.Fill(far, int.MaxValue);
            // No step costs more than a few hundred, so a ring of buckets keeps the order.
            const int Ring = 512; var ring = new List<int>[Ring];
            for (int i = 0; i < Ring; i++) ring[i] = new();
            far[goal] = 0; ring[0].Add(goal); int left = 1;
            for (int d = 0; left > 0; d++)
            {
                var now = ring[d % Ring];
                for (int i = 0; i < now.Count; i++)
                {
                    int c = now[i]; left--;
                    if (far[c] != d) continue;
                    for (int k = 0; k < Ways; k++)
                    {
                        int n = Step(c, k); if (n < 0) continue;
                        int to = d + Price(c, n, k);
                        if (to < far[n]) { far[n] = to; ring[to % Ring].Add(n); left++; }
                    }
                }
                now.Clear();
            }
            return far;
        }

        /// <summary>Straight, slantwise, and the eight between, which are two cells long. With fewer ways to turn, paths would run along the compass lines.</summary>
        public const int Ways = 16;
        static readonly int[] DX = { 1, 0, -1, 0, 1, -1, -1, 1, 2, 1, -1, -2, -2, -1, 1, 2 }, DY = { 0, 1, 0, -1, 1, 1, -1, -1, 1, 2, 2, 1, -1, -2, -2, -1 };
        /// <summary>The next cell one way, or -1 if it is off the edge, in the way, or past a corner that is.</summary>
        public int Step(int c, int k)
        {
            int x = c % W + DX[k], y = c / W + DY[k];
            if (x < 0 || y < 0 || x >= W || y >= H) return -1;
            int n = y * W + x;
            if (Cost[n] == 0) return -1;
            if (k >= 8)
            {
                // The two cells it passes between.
                int hx = DX[k] / 2, hy = DY[k] / 2;
                if (Cost[c + hy * W + hx] == 0 || Cost[n - hy * W - hx] == 0) return -1;
            }
            else if (k >= 4 && (Cost[y * W + c % W] == 0 || Cost[c / W * W + x] == 0)) return -1;
            return n;
        }
        public int Price(int a, int b, int k) => k < 4 ? (Cost[a] + Cost[b]) >> 1 : (Cost[a] + Cost[b]) * (k < 8 ? 181 : 286) >> 8;

        /// <summary>A way from cell to cell, looking mostly toward where it is going, as a person would. Null if there is none.</summary>
        public List<int>? Way(int start, int goal)
        {
            var notes = _notes ??= new Notes();
            if (notes.Far.Length < W * H) { notes.Far = new int[W * H]; notes.From = new int[W * H]; notes.Seen = new int[W * H]; }
            int run = ++notes.Run, gx = goal % W, gy = goal / W;
            int[] far = notes.Far, from = notes.From, seen = notes.Seen, first = notes.First;
            int Ahead(int c) { int dx = Math.Abs(c % W - gx), dy = Math.Abs(c / W - gy); return 88 * Math.Max(dx, dy) + 36 * Math.Min(dx, dy); }
            // Steps cost at most a few hundred, so what is still open always fits in a ring of buckets, cheapest first.
            Array.Fill(first, -1); int used = 0, open = 0;
            void Add(int c, int price)
            {
                if (used == notes.Cells.Length) { Array.Resize(ref notes.Cells, used * 2); Array.Resize(ref notes.After, used * 2); }
                notes.Cells[used] = c; notes.After[used] = first[price % Notes.Ring]; first[price % Notes.Ring] = used++; open++;
            }
            far[start] = 0; from[start] = -1; seen[start] = run;
            int now = Ahead(start); Add(start, now);
            for (; open > 0; now++)
            {
                while (first[now % Notes.Ring] is >= 0 and var e)
                {
                    first[now % Notes.Ring] = notes.After[e]; open--;
                    int c = notes.Cells[e];
                    if (seen[c] < 0 && -seen[c] == run) continue;
                    if (c == goal)
                    {
                        var way = new List<int>();
                        for (int x = goal; x >= 0; x = from[x]) way.Add(x);
                        way.Reverse(); return way;
                    }
                    seen[c] = -run;         // settled
                    for (int k = 0; k < Ways; k++)
                    {
                        int n = Step(c, k);
                        if (n < 0 || seen[n] == -run) continue;
                        int to = far[c] + Price(c, n, k);
                        if (seen[n] == run && to >= far[n]) continue;
                        seen[n] = run; far[n] = to; from[n] = c; Add(n, Math.Max(now, to + Ahead(n)));
                    }
                }
            }
            return null;
        }

        /// <summary>What it costs to walk straight between two spots, or -1 if something is in the way.</summary>
        public double Straight(Point a, Point b)
        {
            double d = Map.Distance(a, b), sum = 0; int n = Math.Max(1, (int)(d / Size * 1.7));
            for (int i = 0; i <= n; i++) { int c = At(Map.Between(a, b, i / (double)n)); if (c < 0 || Cost[c] == 0) return -1; sum += Cost[c]; }
            return sum / (n + 1) * d / Size;
        }

        /// <summary>Cuts the corners off a way made of cells wherever going straight is no harder.</summary>
        public void Ease(List<int> way, List<Point> into)
        {
            for (int i = 0; i < way.Count;)
            {
                var a = Middle(way[i]); into.Add(a);
                if (i == way.Count - 1) break;
                int best = i + 1; double cost = 0; var last = a;
                for (int j = i + 1; j < way.Count && j <= i + 14; j++)
                {
                    var b = Middle(way[j]);
                    cost += Map.Distance(last, b) / Size * (Cost[way[j]] + Cost[way[j - 1]]) / 2; last = b;
                    double straight = Straight(a, b);
                    if (straight < 0) { if (j > i + 3) break; continue; }
                    if (straight <= cost * 1.01) best = j;
                }
                i = best;
            }
        }
    }

    // ---- what is in the way ----

    static readonly Point[] Gates = TownPlan.Gates;
    /// <summary>What stands for good: walls, landmarks, stalls and the river. Shared by every world.</summary>
    static readonly bool[] Standing = Raise();

    static readonly bool[] Within = Enumerable.Range(0, Tread.Wide / Coarse * (Tread.Deep / Coarse)).Select(c => TownPlan.InTown(new(Tread.West + (c % (Tread.Wide / Coarse) + 0.5) * Tread.Cell * Coarse, Tread.North + (c / (Tread.Wide / Coarse) + 0.5) * Tread.Cell * Coarse))).ToArray();

    /// <summary>The lie of the land: how rough each cell is, from 0 to 255. Rises and dips of several sizes, with no pattern to them.</summary>
    static readonly byte[] Lie = Enumerable.Range(0, Tread.Wide * Tread.Deep).Select(c =>
    {
        double x = c % Tread.Wide, y = c / Tread.Wide, sum = 0;
        foreach (var (size, share) in new[] { (37, 0.5), (15, 0.3), (6, 0.2) })
        {
            int ix = (int)(x / size), iy = (int)(y / size); double fx = x / size - ix, fy = y / size - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            double top = World.Own(ix, iy, size) * (1 - fx) + World.Own(ix + 1, iy, size) * fx, bottom = World.Own(ix, iy + 1, size) * (1 - fx) + World.Own(ix + 1, iy + 1, size) * fx;
            sum += share * (top * (1 - fy) + bottom * fy);
        }
        return (byte)(255 * Math.Clamp((sum - 0.25) * 2, 0, 1));
    }).ToArray();

    static Point MiddleOf(int c) => new(Tread.West + (c % Tread.Wide + 0.5) * Tread.Cell, Tread.North + (c / Tread.Wide + 0.5) * Tread.Cell);

    static bool[] Raise()
    {
        var solid = new bool[Tread.Wide * Tread.Deep];
        for (int c = 0; c < solid.Length; c++)
        {
            var p = MiddleOf(c);
            if (Math.Abs(p.Y - Map.RiverNorth) < 12 && p.X < Map.RiverEast + 12) solid[c] = Math.Abs(p.X) > 6;
            if (Math.Abs(p.X - Map.RiverEast) < 12 && p.Y < Map.RiverNorth + 12) solid[c] = Math.Abs(p.Y) > 6;
        }
        void Round(Point at, double reach)
        {
            int n = (int)(reach / Tread.Cell) + 1, cx = (int)((at.X - Tread.West) / Tread.Cell), cy = (int)((at.Y - Tread.North) / Tread.Cell);
            for (int y = cy - n; y <= cy + n; y++) for (int x = cx - n; x <= cx + n; x++)
                if (x >= 0 && y >= 0 && x < Tread.Wide && y < Tread.Deep && Map.Distance(MiddleOf(y * Tread.Wide + x), at) < reach) solid[y * Tread.Wide + x] = true;
        }
        foreach (var m in TownPlan.Landmarks) Round(m.At, m.Reach);
        return solid;
    }

    /// <summary>The same for the town: its wall, landmarks and stalls.</summary>
    static readonly bool[] StandingInTown = Enumerable.Range(0, TownSide * TownSide).Select(c =>
    {
        var p = FineMiddle(c); double r = TownPlan.Radius(p);
        if (r <= TownPlan.WallRadius + 10 && Math.Abs(r - TownPlan.WallAt(Map.Bearing(p))) < 2.5) return Gates.All(g => Map.Distance(g, p) > 9);
        foreach (var m in TownPlan.Landmarks) if (m.Plan != "market_hall" && Map.Distance(m.At, p) < m.Reach) return true;        // the hall is open underneath
        return r < TownPlan.SquareRadius + 5 && TownPlan.Stalls.Any(s => Map.Distance(s.At, p) < 1.9);
    }).ToArray();

    // ---- one world's ground ----

    readonly float[] _wear, _worn;          // over the land, and finely in town. In town the first is only the second seen from far off
    readonly bool[] _solid;                 // in town
    readonly Field _town = new(TownSide, TownSide, Tread.Fine, TownAt, TownAt), _land = new(Tread.Wide / Coarse, Tread.Deep / Coarse, Tread.Cell * Coarse, Tread.West, Tread.North);
    /// <summary>What it costs to get to the market and to each gate from everywhere in town. Thought over again one at a time.</summary>
    readonly int[][] _to = new int[Gates.Length + 1][];
    /// <summary>The same over the open land, to the far side of each gate and of each bridge.</summary>
    readonly int[][] _out = new int[Gates.Length + 2][];
    readonly ConcurrentDictionary<(int, int), List<int>?> _known = new();
    int _next;

    Ground(float[] wear, float[] worn, IEnumerable<Pitch> homes)
    {
        _wear = wear; _worn = worn; _solid = (bool[])StandingInTown.Clone();
        for (int i = 0; i < TownPlan.InnPlots; i++) Block(Pitch.OfInn(TownPlan.Plots[i]));
        foreach (var home in homes) { _homes.Add(home); Block(home); }
        Weigh();
    }

    /// <summary>The cells whose middles are on a pitch, or so near that somebody walking there would brush the wall.</summary>
    static IEnumerable<int> CellsOf(Pitch pitch, double more = 0.45)
    {
        double reach = pitch.Reach + more; var m = pitch.Middle;
        int x0 = Math.Max(0, (int)((m.X - reach - TownAt) / Tread.Fine)), x1 = Math.Min(TownSide - 1, (int)((m.X + reach - TownAt) / Tread.Fine));
        int y0 = Math.Max(0, (int)((m.Y - reach - TownAt) / Tread.Fine)), y1 = Math.Min(TownSide - 1, (int)((m.Y + reach - TownAt) / Tread.Fine));
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (pitch.Covers(FineMiddle(y * TownSide + x), more)) yield return y * TownSide + x;
    }

    void Block(Pitch pitch)
    {
        _plotAt[pitch.Place.At] = pitch; Pin(pitch);
        foreach (int c in CellsOf(pitch)) { _solid[c] = true; _worn[c] = 0; _town.Cost[c] = 0; }
    }

    /// <summary>Works out afresh what each cell costs to cross.</summary>
    void Weigh()
    {
        const int Side = TownSide * Tread.Fine / Tread.Cell, X = (TownAt - Tread.West) / Tread.Cell, Y = (TownAt - Tread.North) / Tread.Cell;
        for (int y = 0; y < TownSide; y++)
            for (int x = 0; x < TownSide; x++)
            {
                int c = y * TownSide + x;
                bool beside = x == 0 || y == 0 || x == TownSide - 1 || y == TownSide - 1 || _solid[c - 1] || _solid[c + 1] || _solid[c - TownSide] || _solid[c + TownSide];      // nobody walks along a house wall by choice
                _town.Cost[c] = _solid[c] ? (byte)0 : (byte)(100 * (1 + Tread.Uneven * (Lie[(y / 2 + Y) * Tread.Wide + x / 2 + X] / 255.0 - 0.5)) * (1 - Tread.Easier * _worn[c]) + (beside ? 18 : 0));
            }
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                int c = y * 2 * TownSide + x * 2;
                _wear[(y + Y) * Tread.Wide + x + X] = Math.Max(Math.Max(_worn[c], _worn[c + 1]), Math.Max(_worn[c + TownSide], _worn[c + TownSide + 1]));
            }
        for (int y = 0; y < _land.H; y++)
            for (int x = 0; x < _land.W; x++)
            {
                int solid = 0; float wear = 0; int lie = Lie[(y * Coarse + 1) * Tread.Wide + x * Coarse + 1];
                for (int j = 0; j < Coarse; j++) for (int i = 0; i < Coarse; i++) { int c = (y * Coarse + j) * Tread.Wide + x * Coarse + i; if (Standing[c]) solid++; wear = Math.Max(wear, _wear[c]); }
                _land.Cost[y * _land.W + x] = solid > 1 || Within[y * _land.W + x] ? (byte)0 : (byte)(100 * (1 + Tread.UnevenOutside * (lie / 255.0 - 0.5)) * (1 - Tread.EasierOutside * wear));
            }
        _known.Clear();
    }
    void Think(int hub) => _to[hub] = _town.Flow(_town.Near(hub == 0 ? Map.Market : InsideOf(hub - 1)));

    void ThinkOut(int hub) => _out[hub] = _land.Flow(_land.Near(hub < Gates.Length ? OutsideOf(hub) : hub == Gates.Length ? FarNorth : FarEast));
    static readonly Point FarNorth = new(0, Map.RiverNorth + 26), FarEast = new(Map.RiverEast + 26, 0);

    static Point InsideOf(int gate) => TownPlan.InsideWall(Map.Bearing(Gates[gate]), 10);
    static Point OutsideOf(int gate) => TownPlan.InsideWall(Map.Bearing(Gates[gate]), -18);

    // ---- living ground ----

    static int WideAt(Point p) => p.X < Tread.West || p.Y < Tread.North || p.X >= Tread.West + Tread.Wide * Tread.Cell || p.Y >= Tread.North + Tread.Deep * Tread.Cell ? -1
        : (int)((p.Y - Tread.North) / Tread.Cell) * Tread.Wide + (int)((p.X - Tread.West) / Tread.Cell);

    /// <summary>How worn a spot is: nought for grass, one for bare earth.</summary>
    public float WearAt(Point p) => FineAt(p) is >= 0 and var f ? _worn[f] : WideAt(p) is >= 0 and var c ? _wear[c] : 0;
    /// <summary>The whole wear grid, row by row from the north-west corner, 0 for grass to 255 for bare earth. A fresh copy.</summary>
    public byte[] Worn() { var all = new byte[_wear.Length]; for (int i = 0; i < all.Length; i++) all[i] = (byte)(_wear[i] * 255); return all; }
    /// <summary>The same for the town, finely: <see cref="TownSide"/> cells of <see cref="Tread.Fine"/> metres each way, from (<see cref="TownAt"/>, <see cref="TownAt"/>).</summary>
    public byte[] WornInTown() { var all = new byte[_worn.Length]; for (int i = 0; i < all.Length; i++) all[i] = (byte)(_worn[i] * 255); return all; }
    /// <summary>Goes up by one whenever the grass has grown and the picture of the ground is worth drawing again.</summary>
    public int Version { get; private set; }

    /// <summary>True where somebody could stand.</summary>
    public bool Open(Point p) => FineAt(p) is >= 0 and var f ? !_solid[f] : WideAt(p) is not (>= 0 and var c) || !Standing[c];

    /// <summary>Wears the ground under somebody's feet.</summary>
    public void Walked(List<Point> path, float wears = Tread.Wears)
    {
        int last = -1;
        for (int i = 1; i < path.Count; i++)
        {
            double d = Map.Distance(path[i - 1], path[i]);
            if (d > 3000) continue;         // the far road is off this ground
            for (double at = 0; at < d; at += Tread.Fine / 2.0)
            {
                var p = Map.Between(path[i - 1], path[i], at / d);
                if (FineAt(p) is >= 0 and var f) { if (f != last && !_solid[f]) _worn[f] += (1 - _worn[f]) * wears; last = f; }
                else if (WideAt(p) is >= 0 and var c) { if (-2 - c != last && !Standing[c]) _wear[c] += (1 - _wear[c]) * wears; last = -2 - c; }
            }
        }
    }

    /// <summary>A day or two go by: grass grows, and people think again about one of the ways they know.</summary>
    public void Grow()
    {
        float keeps = MathF.Pow(Tread.Keeps, Tread.Every);
        for (int i = 0; i < _wear.Length; i++) _wear[i] *= keeps;
        for (int i = 0; i < _worn.Length; i++) _worn[i] *= keeps;
        Weigh();
        if (_next < _to.Length) Think(_next); else ThinkOut(_next - _to.Length);
        _next = (_next + 1) % (_to.Length + _out.Length);
        Version++;
    }

    // ---- finding a way ----

    /// <summary>
    /// The way one person takes. Two people between the same doors need not agree: where several ways are about as good,
    /// each has their own liking.
    /// </summary>
    /// <param name="who">The walker's own number, for their likings.</param>
    /// <param name="shun">Gates they will not go near, one bit for each.</param>
    public List<Point> Way(Point from, Point to, int who, int shun = 0)
    {
        var path = new List<Point> { from };
        var start = Door(from); var end = Door(to);
        if (start != from) path.Add(start);
        bool a = TownPlan.InTown(from), b = TownPlan.InTown(to);
        if (a && b) InTown(path, start, end, who);
        else if (a) { int g = GateFor(start, end, who, shun); Follow(path, g + 1, start, who, false); path.Add(Gates[g]); OverLand(path, OutsideOf(g), end, who, g, -1); }
        else if (b)
        {
            int g = GateFor(end, start, who, shun);
            OverLand(path, start, OutsideOf(g), who, -1, g); path.Add(Gates[g]);
            var back = new List<Point>(); Follow(back, g + 1, end, who, false); back.Reverse(); path.AddRange(back);
        }
        else OverLand(path, start, end, who, -1, -1);
        if (end != to) path.Add(end);
        path.Add(to);
        return path;
    }

    /// <summary>The step before a house's door, or the spot itself if it is not a house.</summary>
    Point Door(Point p) => _plotAt.TryGetValue(p, out var plot) ? DoorOf(plot) : p;

    int GateFor(Point inside, Point outside, int who, int shun)
    {
        int c = _town.Near(inside), best = 0; double least = double.MaxValue;
        for (int g = 0; g < Gates.Length; g++)
        {
            if (c < 0 || _to[g + 1][c] == int.MaxValue) continue;
            var gate = OutsideOf(g); var bridge = Map.BridgeBetween(gate, outside);
            // Beyond the wall they reckon as the crow flies, and further where the town itself is between.
            double beyond = bridge is { } x ? Map.Distance(gate, x) + Map.Distance(x, outside) : Map.Distance(gate, outside);
            double cost = _to[g + 1][c] * Tread.Fine / 100.0 + beyond * 0.85 + ((shun >> g & 1) != 0 ? 5000 : 0);
            cost *= 0.96 + 0.08 * World.Own(who, g, 61);
            if (cost < least) { least = cost; best = g; }
        }
        return best;
    }

    void InTown(List<Point> path, Point start, Point end, int who)
    {
        double near = _town.Straight(start, end);
        if (near >= 0 && Map.Distance(start, end) < 60) return;        // it is just over there
        if (TownPlan.OnSquare(end)) { Follow(path, 0, start, who, true); return; }
        if (TownPlan.OnSquare(start)) { var back = new List<Point>(); Follow(back, 0, end, who, true); back.Reverse(); path.AddRange(back); return; }
        int a = _town.Near(start), b = _town.Near(end);
        if (a >= 0 && b >= 0 && _town.Way(a, b) is { } way) _town.Ease(way, path);
    }

    /// <summary>Walks downhill toward the market or a gate.</summary>
    void Follow(List<Point> path, int hub, Point from, int who, bool toSquare)
    {
        int c = _town.Near(from);
        if (c < 0) return;
        var way = Downhill(_town, _to[hub], c, who, toSquare) ?? _town.Way(c, _town.Near(hub == 0 ? Map.Market : InsideOf(hub - 1)));
        if (way != null) _town.Ease(way, path);
    }

    /// <summary>Where two steps are nearly as good, liking decides, and goes on deciding the same way for a while. Null from somewhere cut off.</summary>
    static List<int>? Downhill(Field field, int[] far, int c, int who, bool toSquare)
    {
        if (far[c] == int.MaxValue) return null;
        var way = new List<int> { c };
        for (int guard = 0; guard < 4000 && far[c] > 0; guard++)
        {
            if (toSquare && TownPlan.OnSquare(field.Middle(c), -3)) break;
            int best = -1; double least = double.MaxValue;
            for (int k = 0; k < Field.Ways; k++)
            {
                int n = field.Step(c, k);
                if (n < 0 || far[n] >= far[c]) continue;
                double cost = far[n] + field.Price(c, n, k) + 26 * World.Own(who, n / field.W / 9 * 1000 + n % field.W / 9, k);
                if (cost < least) { least = cost; best = n; }
            }
            if (best < 0) break;
            way.Add(c = best);
        }
        return way;
    }

    /// <summary>Over the open land, by the bridge if the river is between. The gates it starts from or ends at are given if there are any.</summary>
    void OverLand(List<Point> path, Point start, Point end, int who, int fromGate, int toGate)
    {
        path.Add(start);
        if (Map.BridgeBetween(start, end) is { } bridge)
        {
            bool north = bridge == Map.NorthBridge, startsOver = north ? start.Y > Map.RiverNorth : start.X > Map.RiverEast;
            Point far = north ? FarNorth : FarEast, near = north ? new(0, bridge.Y - 26) : new(bridge.X - 26, 0);
            int over = Gates.Length + (north ? 0 : 1);
            if (startsOver) { Across(path, start, far, who, -1, over); path.Add(far); path.Add(near); Across(path, near, end, who, -1, toGate); }
            else { Across(path, start, near, who, fromGate, -1); path.Add(near); path.Add(far); Across(path, far, end, who, over, -1); }
        }
        else Across(path, start, end, who, fromGate, toGate);
        path.Add(end);
    }

    void Across(List<Point> path, Point start, Point end, int who, int fromHub, int toHub)
    {
        if (!_land.Has(start) || !_land.Has(end)) return;
        int a = _land.Near(start), b = _land.Near(end);
        if (a < 0 || b < 0 || a == b) return;
        List<int>? way = null;
        if (toHub >= 0) way = Downhill(_land, _out[toHub], a, who, false);
        else if (fromHub >= 0) { way = Downhill(_land, _out[fromHub], b, who, false); way?.Reverse(); }
        if (way == null)
        {
            if (!_known.TryGetValue((a, b), out way)) { if (_known.Count > 20000) _known.Clear(); _known[(a, b)] = way = _land.Way(a, b); }
            if (way == null) return;
        }
        var eased = new List<Point>(); _land.Ease(way, eased);
        // The first and last cells are where they already stand.
        for (int i = 1; i < eased.Count - 1; i++) path.Add(eased[i]);
    }
}
