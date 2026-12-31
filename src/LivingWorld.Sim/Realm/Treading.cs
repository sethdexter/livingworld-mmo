namespace LivingWorld.Sim;

/// <summary>A square of trodden ground as a view sees it: <see cref="Treading.Tile"/> cells of 2 m each way, 0 for grass to 255 for bare earth.</summary>
public sealed record WearTile(int X, int Y, int Version, byte[] Cells);

/// <summary>
/// How worn the whole land is, in squares that only exist where somebody has walked. Feet wear it and grass takes it back.
/// </summary>
public sealed class Treading
{
    /// <summary>Metres to a cell, and cells to a tile.</summary>
    public const int Fine = 2, Tile = 64, Metres = Fine * Tile, Across = Land.Side * Land.Cell / Metres;
    /// <summary>What a day leaves of the wear.</summary>
    public const double Keeps = 0.985;

    sealed class Patch { public readonly float[] Worn = new float[Tile * Tile]; public int Version = 1; public WearTile? Shown; }
    readonly Dictionary<int, Patch> _patches = new();
    /// <summary>The same by cells of the land, for those who plan a long way.</summary>
    readonly float[] _broad = new float[Land.Side * Land.Side];

    static bool Find(Point p, out int tile, out int cell)
    {
        double x = p.X - Land.Corner, y = p.Y - Land.Corner; tile = cell = -1;
        if (x < 0 || y < 0 || x >= Across * Metres || y >= Across * Metres) return false;
        int cx = (int)(x / Fine), cy = (int)(y / Fine);
        tile = cy / Tile * Across + cx / Tile; cell = cy % Tile * Tile + cx % Tile; return true;
    }
    public float At(Point p) => Find(p, out int t, out int c) && _patches.TryGetValue(t, out var patch) ? patch.Worn[c] : 0;
    public float Broad(int landCell) => _broad[landCell];

    /// <summary>How much faster anybody goes on bare earth than on grass. Ground less worn gives that much less.</summary>
    public const double MostQuicker = 0.15;
    public static double Quickens(double worn) => 1 + MostQuicker * worn;
    public double Quickens(Point p) => Quickens(At(p));
    /// <summary>The same over a whole way, looked at every 8 m.</summary>
    public double Quickens(List<Point> path)
    {
        double sum = 0; int n = 0;
        for (int i = 1; i < path.Count; i++)
            for (double d = Map.Distance(path[i - 1], path[i]), at = 0; at < d; at += 8, n++) sum += At(Map.Between(path[i - 1], path[i], at / d));
        return n == 0 ? 1 : Quickens(sum / n);
    }

    public void Clear(Point p) { if (Find(p, out int t, out int c) && _patches.TryGetValue(t, out var patch)) { patch.Worn[c] = 0; patch.Version++; } }

    /// <summary>Where a walk that is told of bit by bit has got to, so that no spot counts again with every bit.</summary>
    public sealed class Stride { internal int Cell = -1, Tile = -1, Broad = -1; }
    /// <summary>So much wear along a way.</summary>
    public void Walk(List<Point> path, float wears, Stride? on = null)
    {
        int last = on?.Cell ?? -1, lastTile = on?.Tile ?? -1, lastBroad = on?.Broad ?? -1; Patch? patch = null;
        for (int i = 1; i < path.Count; i++)
        {
            double d = Map.Distance(path[i - 1], path[i]);
            for (double at = 0; at < d; at += Fine / 2.0)
            {
                var p = Map.Between(path[i - 1], path[i], at / d);
                if (!Find(p, out int t, out int c)) continue;
                if (t != lastTile || patch == null) { if (t != lastTile) last = -1; lastTile = t; if (!_patches.TryGetValue(t, out patch)) _patches[t] = patch = new(); patch.Version++; }
                if (c == last) continue;
                last = c; ref float worn = ref patch!.Worn[c]; worn += (1 - worn) * wears;
                int b = Land.At(p); if (b != lastBroad) { lastBroad = b; _broad[b] += (1 - _broad[b]) * wears; }
            }
        }
        if (on != null) (on.Cell, on.Tile, on.Broad) = (last, lastTile, lastBroad);
    }

    /// <summary>So many days of growing grass.</summary>
    public void Grow(int days)
    {
        float keeps = (float)Math.Pow(Keeps, days);
        foreach (var (t, patch) in _patches.ToArray())
        {
            float most = 0; var worn = patch.Worn;
            for (int i = 0; i < worn.Length; i++) { worn[i] *= keeps; if (worn[i] > most) most = worn[i]; }
            if (most < 0.02) _patches.Remove(t); else patch.Version++;
        }
        for (int i = 0; i < _broad.Length; i++) _broad[i] *= keeps;
    }

    /// <summary>Every trodden tile. One that has not changed is the same object as the last time.</summary>
    public WearTile[] Show()
    {
        var all = new WearTile[_patches.Count]; int n = 0;
        foreach (var (t, patch) in _patches)
        {
            if (patch.Shown == null || patch.Shown.Version != patch.Version)
            {
                var cells = new byte[Tile * Tile]; for (int i = 0; i < cells.Length; i++) cells[i] = (byte)(patch.Worn[i] * 255);
                patch.Shown = new(t % Across, t / Across, patch.Version, cells);
            }
            all[n++] = patch.Shown;
        }
        return all;
    }
}

/// <summary>Finding a way over the open land, round the sea, by the bridges, and by roads where feet have made them.</summary>
public sealed class Overland
{
    readonly Land _land; readonly Treading _tread; readonly Grid _field = new(Land.Side, Land.Side, Land.Cell, Land.Corner, Land.Corner);
    readonly HashSet<int> _bridged = new();
    readonly Dictionary<(int, int), (List<Point>? Path, double Metres)> _known = new();
    /// <summary>What wading a river costs, where a step over open ground costs a hundred: people go a long way round for a bridge.</summary>
    const int Wading = 800;

    public Overland(Land land, Treading tread) { _land = land; _tread = tread; Weigh(); }
    public bool Bridged(int cell) => _bridged.Contains(cell);
    /// <summary>The rivers bear: crossing one costs what open ground does.</summary>
    public bool Iced;
    public void Bridge(IEnumerable<int> cells) { foreach (int c in cells) _bridged.Add(c); Weigh(); }

    /// <summary>Looks over the land afresh. Everybody thinks again about the ways they know.</summary>
    public void Weigh()
    {
        for (int c = 0; c < _field.Cost.Length; c++)
        {
            if (_bridged.Contains(c)) { _field.Cost[c] = 60; continue; }
            int cost = _land.Kind[c] switch { Terrain.Sea => 0, Terrain.River => Iced ? 100 : Wading, Terrain.Brook => 260, Terrain.Meadow => 100, Terrain.Heath => 112, Terrain.Forest => 165, Terrain.Marsh => 230, _ => 215 };
            _field.Cost[c] = (ushort)(_land.Kind[c] <= Terrain.Brook ? cost : cost * (1 - 0.62 * _tread.Broad(c)));
        }
        _known.Clear();
    }

    /// <summary>The way between two spots, and how long it is. Null if there is none.</summary>
    public (List<Point>? Path, double Metres) Way(Point from, Point to)
    {
        int a = _field.Near(from), b = _field.Near(to);
        if (a < 0 || b < 0) return (null, double.MaxValue);
        if (a == b) return (new() { from, to }, Map.Distance(from, to));
        bool turned = a > b; var key = turned ? (b, a) : (a, b);
        if (!_known.TryGetValue(key, out var way))
        {
            if (_known.Count > 4000) _known.Clear();
            if (_field.Way(key.Item1, key.Item2) is { } cells) { var path = new List<Point>(); _field.Ease(cells, path); way = (path, TownPlan.Length(path)); } else way = (null, double.MaxValue);
            _known[key] = way;
        }
        if (way.Path == null) return way;
        var own = new List<Point>(way.Path); if (turned) own.Reverse();
        own[0] = from; own[^1] = to; return (own, way.Metres);
    }
}
