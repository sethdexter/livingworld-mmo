namespace LivingWorld.Sim;

/// <summary>What the ground is. Rivers have to be bridged or waded; brooks can be stepped over.</summary>
public enum Terrain : byte { Sea, River, Brook, Meadow, Forest, Heath, Marsh, Rock }

/// <summary>The parts of the island, by how cold and how wet they are: broad-leaved lowland, dark pine country, dry open downs, fen, and bare high fells.</summary>
public enum Biome : byte { Greenwood, Pinewood, Downs, Fen, Fells }

/// <summary>
/// The land before anybody came, grown from a seed: hills, the rivers that run off them to the sea, soil, woods, rock and
/// ore. It is sixteen kilometres square with no edges inside it. Only the trees change afterwards.
/// </summary>
public sealed partial class Land
{
    /// <summary>Cells of this many metres, so many each way, from a corner this far west and north of the middle.</summary>
    public const int Cell = 20, Side = 800, Corner = -Side * Cell / 2;
    public readonly Terrain[] Kind = new Terrain[Side * Side];
    /// <summary>How well crops grow, 0 to 255, and how much rock lies open.</summary>
    public readonly byte[] Soil = new byte[Side * Side], Rock = new byte[Side * Side];
    /// <summary>Metres above the sea.</summary>
    public readonly float[] Height = new float[Side * Side];
    /// <summary>Standing timber, 0 to 255. A full cell is <see cref="LogsInACell"/> logs.</summary>
    public readonly byte[] Trees = new byte[Side * Side];
    public const double LogsInACell = 40;
    /// <summary>Goes up when trees are felled or grow.</summary>
    public int TreesVersion { get; internal set; }
    public int Seed { get; internal set; }

    /// <summary>A place where something is dug, and how much of it is left.</summary>
    public sealed class Seam { public Point At; public bool Ore; public double Left; public double Initial { get; set; } }
    public readonly List<Seam> Seams = new();
    public bool Rich;
    public readonly List<Point> Pits = new();

    public static int At(Point p) => p.X < Corner || p.Y < Corner || p.X >= -Corner || p.Y >= -Corner ? -1 : (int)((p.Y - Corner) / Cell) * Side + (int)((p.X - Corner) / Cell);
    public static Point Middle(int c) => new(Corner + (c % Side + 0.5) * Cell, Corner + (c / Side + 0.5) * Cell);
    public Terrain KindAt(Point p) => At(p) is >= 0 and var c ? Kind[c] : Terrain.Sea;
    public bool Wet(Point p) => KindAt(p) is Terrain.Sea or Terrain.River or Terrain.Brook;

    /// <param name="island">One large island with sea all round and a climate of its own in each part. Without it, a coast on one side, as lands were made before.</param>
    public Land(int seed, bool island = false, bool rich = false)
    {
        Island = island; Seed = seed; Rich = rich;
        // Hills of several sizes, higher toward one side, so that there is a coast and the rivers have somewhere to go.
        double lean = 2 * Math.PI * World.Own(seed, 1, 71), lx = Math.Cos(lean), ly = Math.Sin(lean);
        var high = new double[Side * Side];
        var big = new Waves(seed, 2, 190); var mid = new Waves(seed, 3, 74); var small = new Waves(seed, 4, 27); var fine = new Waves(seed, 5, 9); var tiny = new Waves(seed, 6, 3);
        Parallel.For(0, Side, y =>
        {
            for (int x = 0; x < Side; x++)
            {
                double up = ((x - Side / 2.0) * lx + (y - Side / 2.0) * ly) / Side;       // -0.7 to 0.7
                double hills = 0.5 * big.At(x, y) + 0.27 * mid.At(x, y) + 0.13 * small.At(x, y) + 0.06 * fine.At(x, y) + 0.04 * tiny.At(x, y);
                high[y * Side + x] = 0.95 * up + 1.15 * (hills - 0.5) + 0.42;
            }
        });
        if (island) Raise(seed, high, big, mid, small, fine, tiny);
        // Water fills every hollow until it finds a way out, and runs on from there.
        var order = new List<int>(Side * Side); var to = new int[Side * Side]; var filled = new double[Side * Side]; Array.Fill(filled, double.MaxValue);
        var heap = new PriorityQueue<int, double>();
        for (int c = 0; c < high.Length; c++)
            if (c % Side is 0 or Side - 1 || c / Side is 0 or Side - 1 || high[c] < 0) { filled[c] = high[c]; to[c] = -1; heap.Enqueue(c, high[c]); }
        while (heap.TryDequeue(out int c, out double level))
        {
            if (level > filled[c]) continue;
            order.Add(c);
            for (int k = 0; k < 8; k++)
            {
                int x = c % Side + (k is 0 or 1 or 7 ? 1 : k is 3 or 4 or 5 ? -1 : 0), y = c / Side + (k is 1 or 2 or 3 ? 1 : k is 5 or 6 or 7 ? -1 : 0);
                if (x < 0 || y < 0 || x >= Side || y >= Side) continue;
                int n = y * Side + x;
                if (filled[n] != double.MaxValue) continue;
                filled[n] = Math.Max(high[n], level + 1e-6 * (1 + World.Own(n, seed, 72))); to[n] = c; heap.Enqueue(n, filled[n]);
            }
        }
        var runs = new int[Side * Side];
        for (int i = order.Count - 1; i >= 0; i--) { int c = order[i]; runs[c]++; if (to[c] >= 0) runs[to[c]] += runs[c]; }

        // How far each cell is from fresh water, for damp and for soil.
        var damp = new float[Side * Side]; var queue = new Queue<int>(); Array.Fill(damp, 99);
        for (int c = 0; c < high.Length; c++)
        {
            if (high[c] < 0) Kind[c] = Terrain.Sea;
            else if (runs[c] > 4200) Kind[c] = Terrain.River;
            else if (runs[c] > 700) Kind[c] = Terrain.Brook;
            else continue;
            if (high[c] >= 0) { damp[c] = 0; queue.Enqueue(c); }
        }
        while (queue.TryDequeue(out int c))
            foreach (int n in Beside(c)) if (damp[n] > damp[c] + 1) { damp[n] = damp[c] + 1; queue.Enqueue(n); }

        var wet = new Waves(seed, 7, 60); var woods = new Waves(seed, 8, 38); var copse = new Waves(seed, 9, 11); var stony = new Waves(seed, 10, 24); var fertility = new Waves(seed, 11, 45);
        for (int c = 0; c < high.Length; c++)
        {
            int x = c % Side, y = c / Side; Height[c] = (float)((island ? filled[c] : high[c]) * 160);
            if (high[c] < 0 || Kind[c] == Terrain.River) continue;
            double slope = x > 0 && y > 0 && x < Side - 1 && y < Side - 1 ? (Math.Abs(high[c + 1] - high[c - 1]) + Math.Abs(high[c + Side] - high[c - Side])) * 14 : 0;
            double rain = 0.55 * wet.At(x, y) + 0.45 * Math.Max(0, 1 - damp[c] / 45);
            double cold = Cold[c] / 255.0, moist = Moist[c] / 255.0; if (island) rain = Math.Clamp(rain + 0.5 * (moist - 0.5), 0, 1);
            double soil = Math.Clamp(1.15 * rain + 0.5 * fertility.At(x, y) - 0.55 * slope - 0.75 * Math.Max(0, high[c] - 0.45), 0, 1);
            if (rich) soil = Math.Clamp(soil * (BiomeOf(c) switch { Biome.Fen => 1.15, Biome.Downs => 0.9, Biome.Pinewood => 0.75, Biome.Fells => 0.55, _ => 1 }), 0, 1);
            double rock = Math.Clamp((high[c] - 0.5) * 1.3 + slope * 0.55 + (stony.At(x, y) - 0.62) * 1.6, 0, 1);
            // On an island woods climb the lower slopes, and rock begins where a side is steep or the ground is very high.
            if (island) rock = Math.Clamp(Math.Min(0, high[c] - 0.5) * 1.3 + Math.Max(0, high[c] - 1.1) * 0.5 + 0.2 * Math.Min(1, slope) + 0.5 * Math.Max(0, slope - 1.8) + (stony.At(x, y) - 0.62) * 1.6, 0, 1);
            double trees = Math.Clamp((0.62 * woods.At(x, y) + 0.38 * copse.At(x, y) - 0.455 + 0.22 * (rain - 0.45) + (island ? 0.16 * Math.Max(0, cold - 0.5) - 0.3 * Math.Max(0, 0.42 - moist) - 0.2 * Math.Max(0, moist - 0.62) : 0)) * 11, 0, 1) * (1 - rock) * (island ? Math.Clamp((1.75 - high[c]) / 0.6, 0, 1) : 1);
            Soil[c] = (byte)(255 * soil); Rock[c] = (byte)(255 * rock); Trees[c] = (byte)(255 * trees);
            if (Kind[c] == Terrain.Brook) { Trees[c] = 0; continue; }
            Kind[c] = rock > 0.55 ? Terrain.Rock : trees > 0.35 ? Terrain.Forest : (BiomeOf(c) == Biome.Fen ? damp[c] < 9 : damp[c] < 5) && high[c] < 0.12 && rain > 0.6 ? Terrain.Marsh : soil < 0.4 || high[c] > (island ? 1.2 : 0.62) ? Terrain.Heath : Terrain.Meadow;
        }

        if (island) Knolls(seed, damp);

        // Rock can be quarried wherever it lies open. Ore shows in fewer places, some rich and most poor.
        var rng = new Rng((ulong)(uint)seed * 7919 + 5);
        int uplandOre = 0, lowlandOre = 0;
        for (int i = 0; i < 60_000 && Seams.Count < (rich ? 220 : 60); i++) Try(false, rich ? 300 : 700, rich ? 0.45 : 0.55);
        int rocks = Seams.Count;
        for (int i = 0; i < 60_000 && Seams.Count - rocks < (rich ? 80 : 22); i++) Try(true, rich ? 500 : 1100, rich ? 0.3 : 0.38);
        for (int i = 0; rich && i < 60_000 && Pits.Count < 120; i++)
        {
            int c = rng.Next(Side * Side);
            // A damp distance of one means a river or brook is directly beside the cell.
            if (damp[c] != 1 || Kind[c] <= Terrain.Brook || Kind[c] == Terrain.Rock) continue;
            var at = Middle(c);
            if (!Pits.Any(p => Map.Distance(p, at) < 250)) Pits.Add(at);
        }
        void Try(bool ore, double apart, double least)
        {
            int c = rng.Next(Side * Side);
            if (Rock[c] < 255 * least || Kind[c] <= Terrain.Brook) return;
            bool lowland = rich && ore && BiomeOf(c) is not (Biome.Fells or Biome.Pinewood);
            // Allow one lowland seam for every three in the Fells or Pinewood.
            if (lowland && lowlandOre >= uplandOre / 3) return;
            var at = Middle(c); foreach (var s in Seams) if (s.Ore == ore && Map.Distance(s.At, at) < apart || Map.Distance(s.At, at) < 120) return;
            if (lowland) lowlandOre++; else if (ore) uplandOre++;
            Seams.Add(new Seam { At = at, Ore = ore, Left = ore ? 6000 + 60_000 * Math.Pow(rng.Unit(), 2) : 8000 + 120_000 * Math.Pow(rng.Unit(), 2) });
            Seams[^1].Initial = Seams[^1].Left;
        }
        PlaceStandingStones();
    }

    public static IEnumerable<int> Beside(int c)
    {
        int x = c % Side, y = c / Side;
        if (x > 0) yield return c - 1; if (x < Side - 1) yield return c + 1;
        if (y > 0) yield return c - Side; if (y < Side - 1) yield return c + Side;
    }

    /// <summary>The cells within so many metres of a spot.</summary>
    public static IEnumerable<int> Round(Point p, double metres)
    {
        int n = (int)(metres / Cell), cx = (int)((p.X - Corner) / Cell), cy = (int)((p.Y - Corner) / Cell);
        for (int y = Math.Max(0, cy - n); y <= Math.Min(Side - 1, cy + n); y++)
            for (int x = Math.Max(0, cx - n); x <= Math.Min(Side - 1, cx + n); x++)
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= n * n) yield return y * Side + x;
    }

    /// <summary>The whole logs in so much standing timber, and the timber so many logs take. What is drawn, and what comes of an axe, are both reckoned by these, so that every tree seen has its wood.</summary>
    public static int LogsIn(int wood) => (int)(wood * LogsInACell / 255);
    public static int WoodFor(int logs) => (int)Math.Ceiling(logs * 255 / LogsInACell);

    /// <summary>Fells so many logs in a cell. Returns how many there were to fell.</summary>
    internal double Fell(int c, double logs)
    {
        double got = Math.Min(logs, Trees[c] * LogsInACell / 255); if (got <= 0) return 0;
        Trees[c] = (byte)Math.Max(0, Trees[c] - Math.Ceiling(got * 255 / LogsInACell)); TreesVersion++;
        if (Trees[c] < 40 && Kind[c] == Terrain.Forest) Kind[c] = Soil[c] < 100 ? Terrain.Heath : Terrain.Meadow;
        return got;
    }

    /// <summary>Rises and falls of one size, from 0 to 1.</summary>
    sealed class Waves
    {
        readonly double _size; readonly int _w; readonly float[] _at;
        public Waves(int seed, int which, double size)
        {
            _size = size; _w = (int)(Side / size) + 3; _at = new float[_w * _w];
            for (int i = 0; i < _at.Length; i++) _at[i] = (float)World.Own(seed, i, 80 + which);
        }
        public double At(double x, double y)
        {
            double fx = x / _size, fy = y / _size; int ix = (int)fx, iy = (int)fy; fx -= ix; fy -= iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int c = iy * _w + ix;
            return (_at[c] * (1 - fx) + _at[c + 1] * fx) * (1 - fy) + (_at[c + _w] * (1 - fx) + _at[c + _w + 1] * fx) * fy;
        }
    }
}
