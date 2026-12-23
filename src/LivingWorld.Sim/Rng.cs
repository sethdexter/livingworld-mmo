namespace LivingWorld.Sim;

/// <summary>Small seeded generator (SplitMix64), so a seed gives the same world every time.</summary>
public struct Rng
{
    ulong _s;
    public Rng(ulong seed) => _s = seed;
    public readonly ulong State => _s;
    public ulong NextU64()
    {
        ulong z = _s += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
    public int Next(int max) => (int)(NextU64() % (ulong)max);
    public double Unit() => (NextU64() >> 11) * (1.0 / (1UL << 53));
    public bool Chance(double p) => Unit() < p;
}
