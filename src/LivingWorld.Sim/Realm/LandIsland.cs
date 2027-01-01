namespace LivingWorld.Sim;

public sealed partial class Land
{
    /// <summary>Whether this is one island. Lands kept from before there were islands say no.</summary>
    public readonly bool Island;
    /// <summary>How cold and how wet each cell's own climate is, 0 to 255. The middle everywhere in a land that is no island.</summary>
    public byte[] Cold = Even(), Moist = Even();
    /// <summary>A land kept from before there were climates comes back without them: it has the middle everywhere.</summary>
    internal void Whole() { if (Cold is not { Length: Side * Side }) Cold = Even(); if (Moist is not { Length: Side * Side }) Moist = Even(); RestoreStandingStones(); }
    static byte[] Even() { var all = new byte[Side * Side]; Array.Fill(all, (byte)127); return all; }

    public Biome BiomeOf(int c) => Cold[c] > 178 && Height[c] > 170 ? Biome.Fells : Cold[c] > 158 ? Biome.Pinewood : Moist[c] > 163 && Height[c] < 32 ? Biome.Fen : Moist[c] < 96 ? Biome.Downs : Biome.Greenwood;

    /// <summary>Knolls and hollows a stone's throw across, over the lie of the land: gentle where people farm, crags in the fells, and none by the water.</summary>
    void Knolls(int seed, float[] damp)
    {
        var knoll = new Waves(seed, 14, 5.5); var where = new Waves(seed, 15, 16);
        Parallel.For(0, Height.Length, c =>
        {
            if (Kind[c] <= Terrain.Brook) return; int x = c % Side, y = c / Side; double dry = Math.Clamp((damp[c] - 1) / 4, 0, 1) * Math.Clamp((Height[c] - 2) / 8, 0, 1);
            double high = BiomeOf(c) switch { Biome.Fells => 7, Biome.Fen => 2.5, Biome.Downs => 10, Biome.Pinewood => 11, _ => 8 };
            Height[c] += (float)(dry * high * (0.35 + 0.9 * where.At(x, y)) * (knoll.At(x, y) - 0.35));
        });
    }

    /// <summary>
    /// Makes mountains the way they are made: the ground is pushed up, and the water that runs off it cuts valleys, the deeper the more
    /// of it there is, while no side stays steeper than its rock can bear. That leaves branching valleys with sharp ridges between them.
    /// Ground that is not lifted stays as it is.
    /// </summary>
    static void Carve(int seed, double[] high, float[] lift)
    {
        const double push = 0.42, cut = 1.0; var bears = new Waves(seed, 16, 13); var inside = new List<int>(); var rim = new HashSet<int>();
        for (int c = 0; c < high.Length; c++) if (lift[c] > 0) { inside.Add(c); foreach (int n in Beside(c)) if (lift[n] <= 0) rim.Add(n); }
        var order = new List<int>(inside.Count); var to = new int[high.Length]; var runs = new int[high.Length]; var seen = new bool[high.Length]; var heap = new PriorityQueue<int, double>();
        for (int turn = 0; turn < 14; turn++)
        {
            order.Clear(); Array.Clear(seen); foreach (int c in rim) { seen[c] = true; heap.Enqueue(c, high[c]); }
            while (heap.TryDequeue(out int c, out double level))
            {
                if (lift[c] > 0) order.Add(c); int x = c % Side, y = c / Side;
                for (int k = 0; k < 9; k++)
                {
                    int nx = x + k % 3 - 1, ny = y + k / 3 - 1; if (nx < 0 || ny < 0 || nx >= Side || ny >= Side) continue; int n = ny * Side + nx; if (seen[n] || lift[n] <= 0) continue;
                    seen[n] = true; to[n] = c; high[n] = Math.Max(high[n], level + 1e-6 * (1 + World.Own(n, seed, 73))); heap.Enqueue(n, high[n]);
                }
            }
            // Hollows have been filled to the brim, so there is always a way down, and water takes the steepest.
            foreach (int c in order)
            {
                int x = c % Side, y = c / Side; double most = 0;
                for (int k = 0; k < 9; k++) { int nx = x + k % 3 - 1, ny = y + k / 3 - 1; if (k == 4 || nx < 0 || ny < 0 || nx >= Side || ny >= Side) continue; int n = ny * Side + nx; double fall = (high[c] - high[n]) / (k % 2 == 0 ? 1.414 : 1); if (fall > most) { most = fall; to[c] = n; } }
                runs[c] = 1;
            }
            for (int i = order.Count - 1; i >= 0; i--) { int c = order[i]; if (lift[to[c]] > 0) runs[to[c]] += runs[c]; }
            foreach (int c in order)
            {
                int x = c % Side, y = c / Side, t = to[c]; double far = t % Side != x && t / Side != y ? 1.414 : 1, soft = cut * Math.Min(1, lift[c] * 3) * Math.Pow(runs[c], 0.45) / far;
                double steepest = (0.075 + 0.09 * bears.At(x, y)) * far; high[c] = Math.Min((high[c] + push * lift[c] + soft * high[t]) / (1 + soft), Math.Max(high[t], 0) + steepest);
            }
        }
    }

    /// <summary>
    /// Raises one island out of the sea: a wandering coast, mountains toward the north, hills everywhere else, and a climate that
    /// grows colder northward and uphill and wetter toward one side.
    /// </summary>
    void Raise(int seed, double[] high, Waves big, Waves mid, Waves small, Waves fine, Waves tiny)
    {
        double side = World.Own(seed, 2, 71) < 0.5 ? -1 : 1, ridge = 0.12 + 0.2 * World.Own(seed, 3, 71), lies = 0.5 * (World.Own(seed, 4, 71) - 0.5);
        var shore = new Waves(seed, 12, 120); var climate = new Waves(seed, 13, 110); var lift = new float[high.Length];
        Parallel.For(0, Side, y =>
        {
            for (int x = 0; x < Side; x++)
            {
                int c = y * Side + x; double nx = x / (Side / 2.0) - 1, ny = y / (Side / 2.0) - 1, r = Math.Sqrt(nx * nx + ny * ny);
                double inland = 0.80 - r + 0.55 * (shore.At(x, y) - 0.5) + 0.22 * (mid.At(x, y) - 0.5) + 0.1 * (small.At(x, y) - 0.5) + 0.03 * (fine.At(x, y) - 0.5) - 2 * Math.Max(0, Math.Max(Math.Abs(nx), Math.Abs(ny)) - 0.93);
                if (inland < 0) { high[c] = Math.Max(-0.3, inland); continue; }
                // A mountain range runs roughly east and west across the north, broken by passes.
                double off = (ny - ridge - lies * nx + 0.5 * (shore.At(y, x) - 0.5) + 0.25 * (mid.At(y, x) - 0.5)) / 0.17, range = Math.Exp(-off * off) * Math.Clamp(1.9 * big.At(x, y) + 0.1, 0, 1.25);
                // The crests are looked up a little to one side, by another wave, so that they wander and no squares show.
                double cx = Math.Clamp(x + 70 * (mid.At(y, x) - 0.5) + 22 * (small.At(y, x) - 0.5), 0, Side - 1), cy = Math.Clamp(y + 70 * (mid.At(Side - 1 - x, y) - 0.5) + 22 * (small.At(Side - 1 - x, y) - 0.5), 0, Side - 1);
                double up = Math.Min(1, inland / 0.16), hills = 0.55 * mid.At(x, y) + 0.3 * small.At(x, y) + 0.15 * fine.At(x, y);
                high[c] = 0.002 + up * (0.16 * Math.Min(inland, 0.6) + 0.42 * Math.Pow(hills, 1.7) + range * (0.25 * mid.At(cx, cy) + 0.12 * small.At(cx, cy))) + 0.02 * up * tiny.At(x, y); lift[c] = (float)(up * Math.Min(1.15, 1.2 * Math.Pow(Math.Max(0, range * (0.35 + 0.95 * mid.At(cx, cy)) - 0.08), 1.5)));
            }
        });
        Carve(seed, high, lift);
        Parallel.For(0, Side, y =>
        {
            for (int x = 0; x < Side; x++)
            {
                int c = y * Side + x; if (high[c] < 0) continue; double nx = x / (Side / 2.0) - 1, ny = y / (Side / 2.0) - 1, cx = Math.Clamp(x + 70 * (mid.At(y, x) - 0.5) + 22 * (small.At(y, x) - 0.5), 0, Side - 1), cy = Math.Clamp(y + 70 * (mid.At(Side - 1 - x, y) - 0.5) + 22 * (small.At(Side - 1 - x, y) - 0.5), 0, Side - 1);
                double ragged = 0.16 * (mid.At(cy, cx) - 0.5) + 0.1 * (small.At(cx, y) - 0.5) + 0.05 * (fine.At(x, y) - 0.5); double cold = ragged + 0.5 + 0.34 * ny + 0.3 * (climate.At(x, y) - 0.5) + 0.35 * (Math.Min(high[c], 1.4) - 0.25), moist = 0.5 + ragged + 0.42 * side * nx + 0.55 * (climate.At(y, x) - 0.5) - 0.12 * ny;
                Cold[c] = (byte)(255 * Math.Clamp(cold, 0, 1)); Moist[c] = (byte)(255 * Math.Clamp(moist, 0, 1));
            }
        });
        // Only the largest piece of land stays above the water, so everybody can walk to everybody.
        var piece = new int[high.Length]; var sizes = new List<int> { 0 }; var todo = new Stack<int>();
        for (int from = 0; from < high.Length; from++)
        {
            if (high[from] < 0 || piece[from] != 0) continue;
            int id = sizes.Count, n = 0; piece[from] = id; todo.Push(from);
            while (todo.TryPop(out int c)) { n++; foreach (int k in Beside(c)) if (high[k] >= 0 && piece[k] == 0) { piece[k] = id; todo.Push(k); } }
            sizes.Add(n);
        }
        int most = sizes.IndexOf(sizes.Max()); for (int c = 0; c < high.Length; c++) if (high[c] >= 0 && piece[c] != most) high[c] = -0.02;
    }
}
