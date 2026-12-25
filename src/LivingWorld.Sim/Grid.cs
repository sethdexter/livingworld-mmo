namespace LivingWorld.Sim;

/// <summary>A stretch of ground cut into cells, with what a step over each costs. Nought is something in the way.</summary>
internal sealed class Grid
{
    public readonly int W, H, Size; public readonly double X0, Y0; public readonly ushort[] Cost;
    /// <summary>What a search writes down as it goes. Each thread has its own, so many can look for their way at once.</summary>
    sealed class Notes
    {
        public int[] Far = Array.Empty<int>(), From = Array.Empty<int>(), Seen = Array.Empty<int>(), Cells = new int[4096], After = new int[4096];
        public readonly int[] First = new int[Ring]; public int Run;
        public const int Ring = 2048;
    }
    [ThreadStatic] static Notes? _notes;
    public Grid(int w, int h, int size, double x0, double y0) { W = w; H = h; Size = size; X0 = x0; Y0 = y0; Cost = new ushort[w * h]; }
    public bool Has(Point p) => p.X >= X0 && p.Y >= Y0 && p.X < X0 + W * Size && p.Y < Y0 + H * Size;
    public int At(Point p) => Has(p) ? Math.Min(H - 1, (int)((p.Y - Y0) / Size)) * W + Math.Min(W - 1, (int)((p.X - X0) / Size)) : -1;
    public Point Middle(int c) => new(X0 + (c % W + 0.5) * Size, Y0 + (c / W + 0.5) * Size);
    public bool Open(Point p) { int c = At(p); return c >= 0 && Cost[c] > 0; }
    /// <summary>Walls that stand between two cells and on neither: East[c] between c and the cell to its right, South[c] between c and the one below it. Null while there are none.</summary>
    public bool[]? East, South;
    /// <summary>True if a wall stands between two cells that lie side by side.</summary>
    public bool Shut(int a, int b) { if (East == null) return false; int d = b - a; return d == 1 ? East[a] : d == -1 ? East[b] : d == W ? South![a] : d == -W && South![b]; }
    /// <summary>Puts a wall between two cells that lie side by side, or takes it away. False if they do not.</summary>
    public bool SetShut(int a, int b, bool shut)
    {
        if (a < 0 || b < 0 || a >= W * H || b >= W * H) return false; int d = Math.Abs(b - a), low = Math.Min(a, b); if (d != W && !(d == 1 && low % W < W - 1)) return false;
        if (East == null) { if (!shut) return true; East = new bool[W * H]; South = new bool[W * H]; }
        if (d == 1) East[low] = shut; else South![low] = shut; return true;
    }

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
            int hx = DX[k] / 2, hy = DY[k] / 2, m1 = c + hy * W + hx, m2 = n - hy * W - hx;
            if (Cost[m1] == 0 || Cost[m2] == 0) return -1;
            if (East != null && (Shut(c, m1) || Shut(m1, m2) || Shut(m2, n))) return -1;
        }
        else if (k >= 4)
        {
            int a = y * W + c % W, b = c / W * W + x; if (Cost[a] == 0 || Cost[b] == 0) return -1;
            // Past a corner no wall may touch it on any side.
            if (East != null && (Shut(c, a) || Shut(c, b) || Shut(a, n) || Shut(b, n))) return -1;
        }
        else if (East != null && Shut(c, n)) return -1;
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
        // Steps cost less than the ring is long, so what is still open always fits in a ring of buckets, cheapest first.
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
        // From one cell's edge to the next, so that no corner is passed over.
        double ax = (a.X - X0) / Size, ay = (a.Y - Y0) / Size, dx = (b.X - a.X) / Size, dy = (b.Y - a.Y) / Size, sum = 0, at = 0;
        int x = (int)Math.Floor(ax), y = (int)Math.Floor(ay), sx = Math.Sign(dx), sy = Math.Sign(dy);
        double stepX = sx == 0 ? double.MaxValue : 1 / Math.Abs(dx), stepY = sy == 0 ? double.MaxValue : 1 / Math.Abs(dy);
        double nextX = sx == 0 ? double.MaxValue : (sx > 0 ? x + 1 - ax : ax - x) * stepX, nextY = sy == 0 ? double.MaxValue : (sy > 0 ? y + 1 - ay : ay - y) * stepY;
        while (true)
        {
            if (x < 0 || y < 0 || x >= W || y >= H || Cost[y * W + x] == 0) return -1;
            double to = Math.Min(1, Math.Min(nextX, nextY)); sum += Cost[y * W + x] * (to - at); at = to;
            if (to >= 1) return sum * Map.Distance(a, b) / Size;
            if (nextX < nextY) { if (East != null && x + sx >= 0 && x + sx < W && Shut(y * W + x, y * W + x + sx)) return -1; x += sx; nextX += stepX; }
            else { if (East != null && y + sy >= 0 && y + sy < H && Shut(y * W + x, (y + sy) * W + x)) return -1; y += sy; nextY += stepY; }
        }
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

/// <summary>Where two steps are nearly as good, liking decides, and goes on deciding the same way for a while. Null from somewhere cut off.</summary>
public List<int>? Downhill(int[] far, int c, int who, Func<Point, bool>? there = null)
{
    if (far[c] == int.MaxValue) return null;
    var way = new List<int> { c };
    for (int guard = 0; guard < 4000 && far[c] > 0; guard++)
    {
        if (there != null && there(Middle(c))) break;
        int best = -1; double least = double.MaxValue;
        for (int k = 0; k < Ways; k++)
        {
            int n = Step(c, k);
            if (n < 0 || far[n] >= far[c]) continue;
            double cost = far[n] + Price(c, n, k) + 26 * World.Own(who, n / W / 9 * 1000 + n % W / 9, k);
            if (cost < least) { least = cost; best = n; }
        }
        if (best < 0) break;
        way.Add(c = best);
    }
    return way;
}
}
