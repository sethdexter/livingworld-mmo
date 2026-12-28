namespace LivingWorld.Sim;

public sealed partial class Land
{
    /// <summary>Whether this is one island. Lands kept from before there were islands say no.</summary>
    public readonly bool Island;
    /// <summary>How cold and how wet each cell's own climate is, 0 to 255. The middle everywhere in a land that is no island.</summary>
    public readonly byte[] Cold = Even(), Moist = Even();
    static byte[] Even() { var all = new byte[Side * Side]; Array.Fill(all, (byte)127); return all; }

    public Biome BiomeOf(int c) => Cold[c] > 178 && Height[c] > 88 ? Biome.Fells : Cold[c] > 158 ? Biome.Pinewood : Moist[c] > 163 && Height[c] < 32 ? Biome.Fen : Moist[c] < 96 ? Biome.Downs : Biome.Greenwood;

    /// <summary>
    /// Raises one island out of the sea: a wandering coast, mountains toward the north, hills everywhere else, and a climate that
    /// grows colder northward and uphill and wetter toward one side.
    /// </summary>
    void Raise(int seed, double[] high, Waves big, Waves mid, Waves small, Waves fine, Waves tiny)
    {
        double side = World.Own(seed, 2, 71) < 0.5 ? -1 : 1, ridge = 0.12 + 0.2 * World.Own(seed, 3, 71), lies = 0.5 * (World.Own(seed, 4, 71) - 0.5);
        var shore = new Waves(seed, 12, 120); var climate = new Waves(seed, 13, 110);
        Parallel.For(0, Side, y =>
        {
            for (int x = 0; x < Side; x++)
            {
                int c = y * Side + x; double nx = x / (Side / 2.0) - 1, ny = y / (Side / 2.0) - 1, r = Math.Sqrt(nx * nx + ny * ny);
                double inland = 0.80 - r + 0.55 * (shore.At(x, y) - 0.5) + 0.22 * (mid.At(x, y) - 0.5) + 0.1 * (small.At(x, y) - 0.5) + 0.03 * (fine.At(x, y) - 0.5) - 2 * Math.Max(0, Math.Max(Math.Abs(nx), Math.Abs(ny)) - 0.93);
                if (inland < 0) { high[c] = Math.Max(-0.3, inland); continue; }
                // A mountain range runs roughly east and west across the north, broken by passes.
                double off = (ny - ridge - lies * nx) / 0.2, range = Math.Exp(-off * off) * Math.Clamp(1.9 * big.At(x, y) + 0.1, 0, 1.25);
                // The crests are looked up a little to one side, by another wave, so that they wander and no squares show.
                double cx = Math.Clamp(x + 70 * (mid.At(y, x) - 0.5) + 22 * (small.At(y, x) - 0.5), 0, Side - 1), cy = Math.Clamp(y + 70 * (mid.At(Side - 1 - x, y) - 0.5) + 22 * (small.At(Side - 1 - x, y) - 0.5), 0, Side - 1); double crest = 1 - Math.Abs(2 * small.At(cx, cy) - 1);
                double up = Math.Min(1, inland / 0.16), hills = 0.55 * mid.At(x, y) + 0.3 * small.At(x, y) + 0.15 * fine.At(x, y);
                high[c] = 0.002 + up * (0.16 * Math.Min(inland, 0.6) + 0.42 * Math.Pow(hills, 1.7) + range * (0.2 + 0.45 * mid.At(cx, cy) + 0.45 * crest)) + 0.02 * up * tiny.At(x, y);
                double ragged = 0.16 * (mid.At(cy, cx) - 0.5) + 0.1 * (small.At(cx, y) - 0.5) + 0.05 * (fine.At(x, y) - 0.5); double cold = ragged + 0.5 + 0.34 * ny + 0.3 * (climate.At(x, y) - 0.5) + 0.35 * (high[c] - 0.25), moist = 0.5 + ragged + 0.42 * side * nx + 0.55 * (climate.At(y, x) - 0.5) - 0.12 * ny;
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
