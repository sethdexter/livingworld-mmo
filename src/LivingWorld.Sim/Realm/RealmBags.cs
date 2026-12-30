namespace LivingWorld.Sim;

/// <summary>What somebody carries things in on their body: a pouch at the belt and a satchel from the start, and a pack for the back once they have sewn one.</summary>
public enum Bag { Pouch, Satchel, Pack }
/// <summary>So many of a ware lying in a bag, from square <paramref name="X"/>, <paramref name="Y"/> over so many squares.</summary>
public readonly record struct Packed(Bag Bag, int X, int Y, int W, int H, Ware What, int Count);

/// <summary>How goods lie in bags. Everything takes squares by its bulk; what is too long or too heavy for any bag goes over the shoulder. The same reckoning says what fits and draws the page.</summary>
public static partial class Bags
{
    /// <summary>What one person carries on foot, in kilograms, and how many weapons: one in the hand and one on the back.</summary>
    public const int OnFoot = 40, ArmsAtMost = 2;
    /// <summary>What a back pack is sewn from.</summary>
    public const int LeatherForAPack = 2;
    public static readonly (int W, int H)[] Size = { (4, 2), (5, 4), (6, 6) };
    /// <summary>The squares one bundle of a ware takes, and how many are in a bundle. None for what goes over the shoulder or walks by itself.</summary>
    public static (int W, int H, int Of) Shape(Ware w) => w switch
    {
        Ware.Grain => (2, 2, 3), Ware.Flour => (2, 2, 8), Ware.Bread => (1, 1, 2), Ware.Greens or Ware.Fish or Ware.Meat => (2, 1, 3), Ware.Cheese => (1, 1, 2), Ware.Ale => (1, 2, 3), Ware.Ore => (1, 1, 1), Ware.Charcoal => (2, 2, 1),
        Ware.Tool => (1, 2, 1), Ware.Pot => (2, 2, 1), Ware.Wool => (2, 2, 2), Ware.Cloth => (2, 1, 2), Ware.Clothes => (2, 2, 1), Ware.Hide => (2, 2, 1), Ware.Leather => (2, 1, 1), Ware.Shoes => (2, 1, 1), Ware.Tallow => (1, 1, 4), Ware.Candle => (1, 1, 8), Ware.Herb => (1, 1, 5),
        _ => default
    };
    static readonly Ware[] BigFirst = Enum.GetValues<Ware>().Where(w => Shape(w).Of > 0).OrderByDescending(w => Shape(w).W * Shape(w).H).ToArray();

    /// <summary>Lays goods out in the bags, the bulky first and into the largest bag, small things into the pouch. What found no room is counted in <paramref name="over"/>.</summary>
    /// <param name="wished">Where its owner has put things, the last put first. It is kept to as long as everything still goes in.</param>
    public static List<Packed> Lay(Func<Ware, int> has, bool pack, out int over, IReadOnlyList<Packed>? wished = null)
    {
        var all = new List<Packed>(); over = 0; var full = new[] { new bool[4, 2], new bool[5, 4], new bool[pack ? 6 : 0, pack ? 6 : 0] };
        var bundles = BigFirst.ToDictionary(w => w, w => (has(w) + Shape(w).Of - 1) / Shape(w).Of);
        foreach (var p in wished ?? [])
        {
            if (!bundles.TryGetValue(p.What, out int more) || more <= 0 || (int)p.Bag is < 0 or > 2) continue; var (wide, high, _) = Shape(p.What); if (!Free(full[(int)p.Bag], p.X, p.Y, wide, high)) continue;
            Fill(full[(int)p.Bag], p.X, p.Y, wide, high); bundles[p.What]--; all.Add(p with { W = wide, H = high });
        }
        foreach (var g in all.GroupBy(p => p.What).ToList())      // the bundle that was not full stays the one that is not
        {
            int left = has(g.Key), of = Shape(g.Key).Of; foreach (var p in g.OrderByDescending(p => p.Count).ToList()) { int n = Math.Min(left, of); all[all.IndexOf(p)] = p with { Count = n }; left -= n; }
        }
        foreach (var w in BigFirst)
        {
            var (wide, high, of) = Shape(w);
            for (int left = has(w) - all.Where(p => p.What == w).Sum(p => p.Count); left > 0; left -= of) if (Spot(wide, high) is { } p) all.Add(new((Bag)p.Bag, p.X, p.Y, wide, high, w, Math.Min(left, of))); else over += Math.Min(left, of);
        }
        return over > 0 && wished != null ? Lay(has, pack, out over) : all;
        static bool Free(bool[,] f, int x, int y, int wide, int high) { if (x < 0 || y < 0 || x + wide > f.GetLength(0) || y + high > f.GetLength(1)) return false; for (int j = 0; j < high; j++) for (int i = 0; i < wide; i++) if (f[x + i, y + j]) return false; return true; }
        static void Fill(bool[,] f, int x, int y, int wide, int high) { for (int j = 0; j < high; j++) for (int i = 0; i < wide; i++) f[x + i, y + j] = true; }
        (int Bag, int X, int Y)? Spot(int wide, int high)
        {
            foreach (int b in wide * high == 1 ? new[] { 0, 1, 2 } : new[] { 2, 1, 0 })
            {
                var f = full[b];
                for (int y = 0; y + high <= f.GetLength(1); y++) for (int x = 0; x + wide <= f.GetLength(0); x++)
                    if (Free(f, x, y, wide, high)) { Fill(f, x, y, wide, high); return (b, x, y); }
            }
            return null;
        }
    }
}

public sealed partial class Settler
{
    /// <summary>Whether they carry no more than a body can: <see cref="Bags"/>. So it is for everybody in a shared land; the town of the first game never knew it.</summary>
    public bool Measured;
    /// <summary>Whether they have a pack for their back.</summary>
    public bool HasPack { get; internal set; }
    /// <summary>What they carry on foot, in kilograms.</summary>
    public int OnFoot => Measured ? Bags.OnFoot : Labour.CarryLimit;
    /// <summary>What is on a cart or in saddlebags needs no room in a bag.</summary>
    internal bool Squares => Measured && !Hitched && !HasHorse;
    /// <summary>Whether all they have goes into their bags, or need not.</summary>
    internal bool Fits { get { if (!Squares) return true; Bags.Lay(Has, HasPack, out int over); return over == 0; } }
    int InSquares(Ware w, int most)
    {
        var (_, _, of) = Bags.Shape(w); if (!Squares || of == 0 || most <= 0) return most; int had = Has(w), n = most;
        while (n > 0) { Bags.Lay(k => Has(k) + (k == w ? n : 0), HasPack, out int over); if (over == 0) return n; n -= 1 + (had + n - 1) % of; }
        return 0;
    }
    /// <summary>Whether what they would have after a trade goes into their bags.</summary>
    internal bool Bagged(int[] gives, int[] gets) { if (!Squares) return true; Bags.Lay(k => (int)k < gives.Length ? Has(k) - gives[(int)k] + gets[(int)k] : Has(k), HasPack, out int over); return over == 0; }
    /// <summary>The weapons they have on them.</summary>
    public IEnumerable<Arm> Bears => _arms.Where(a => a != Arm.None);
    public bool RoomForArm => !Measured || _arms.Count < Bags.ArmsAtMost;
}

public sealed partial class Realm
{
    /// <summary>Goods come to somebody. What they cannot carry lies at their feet.</summary>
    /// <returns>How many they carry of it.</returns>
    int Give(Settler who, Point at, Ware w, int n) { int took = who.Take(w, n); if (took < n) Lies(who, at, 0, (w, n - took)); return took; }
    int Give(Settler who, Ware w, int n) { if (who.Stood is { } at) Give(who, at, w, n); else n = who.Take(w, n); return n; }
    /// <summary>A weapon comes to somebody. With one in the hand and one on the back already, it lies at their feet.</summary>
    void GiveArm(Settler who, Point at, Arm arm, Mark mark)
    {
        if (who.RoomForArm) { who.Gain(arm); who.SetMark(arm, mark); return; }
        var s = new Spill { Of = who, At = at, Day = Day, Free = false }; s.Arms.Add((arm, 100, 0)); s.Marks.Add(mark); _spills.Add(s);
    }

    /// <summary>Lays goods down at their feet, for themselves or anybody to take up. A beast is not laid down.</summary>
    public int LayDown(Settler who, Point at, Ware w, int count)
    {
        int n = Math.Min(count, who.Has(w)); if (!_settlers.Contains(who) || w == Ware.Beast || n <= 0 || !who.Spend(w, n)) return 0;
        if (_spills.Find(s => s.Of == who && !s.Free && Map.Distance(s.At, at) < 1) is { } heap) { heap.Goods[(int)w] += n; who.Touch(); } else Lies(who, at, 0, (w, n)); return n;
    }
    public bool LayDown(Settler who, Point at, Arm arm)
    {
        if (!_settlers.Contains(who) || arm == Arm.None || !who.Owns(arm)) return false; var s = new Spill { Of = who, At = at, Day = Day, Free = false };
        if (who.Unmark(arm) is { } mark) s.Marks.Add(mark); s.Arms.Add(who.Lose(arm)); _spills.Add(s); who.Touch(); return true;
    }
    /// <summary>Sews a pack for the back out of leather.</summary>
    public bool SewPack(Settler who) { if (!_settlers.Contains(who) || who.HasPack || !who.Spend(Ware.Leather, Bags.LeatherForAPack)) return false; who.HasPack = true; who.Touch(); return true; }
}
