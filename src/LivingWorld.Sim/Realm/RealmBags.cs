namespace LivingWorld.Sim;

/// <summary>What somebody carries things in: a pouch at the belt and a satchel from the start, a pack for the back once they have sewn one, and the two saddlebags on their horse.</summary>
public enum Bag { Pouch, Satchel, Pack, Saddle, OffSaddle }
/// <summary>The bags somebody has on, each taken off and put on by itself. The saddlebags are one thing with two sides.</summary>
[Flags] public enum Slings : byte { None = 0, Pouch = 1, Satchel = 2, Pack = 4, Saddlebags = 8, Usual = Pouch | Satchel }
/// <summary>So many of a ware lying in a bag, from square <paramref name="X"/>, <paramref name="Y"/> over so many squares.</summary>
public readonly record struct Packed(Bag Bag, int X, int Y, int W, int H, Ware What, int Count);

/// <summary>How goods lie in bags. Everything takes squares by its bulk; what is too long or too heavy for any bag goes over the shoulder. The same reckoning says what fits and draws the page.</summary>
public static partial class Bags
{
    /// <summary>What one person carries on foot, in kilograms, and how many weapons: one in the hand and one on the back.</summary>
    public const int OnFoot = 40, ArmsAtMost = 2;
    public static readonly (int W, int H)[] Size = { (4, 2), (5, 4), (6, 6), (5, 5), (5, 5) };
    public static readonly Slings[] Each = { Slings.Pouch, Slings.Satchel, Slings.Pack, Slings.Saddlebags };
    public static Slings Of(Bag b) => b >= Bag.Saddle ? Slings.Saddlebags : (Slings)(1 << (int)b);
    /// <summary>What one is sewn from.</summary>
    public static int Leather(Slings one) => one is Slings.Pack or Slings.Saddlebags ? 2 : 1;
    public static string Named(Slings one) => one switch { Slings.Pouch => "pouch", Slings.Satchel => "satchel", Slings.Pack => "back pack", _ => "saddlebags" };
    /// <summary>One of them laid down is a thing that holds goods like a chest, and the other way about.</summary>
    public static Vessel Laid(Slings one) => one switch { Slings.Pouch => Vessel.Pouch, Slings.Satchel => Vessel.Satchel, Slings.Pack => Vessel.Pack, _ => Vessel.Saddlebags };
    public static Slings Of(Vessel kind) => kind < Vessel.Pouch ? Slings.None : (Slings)(1 << (kind - Vessel.Pouch));
    /// <summary>The squares one bundle of a ware takes, and how many are in a bundle. None for what goes over the shoulder or walks by itself.</summary>
    public static (int W, int H, int Of) Shape(Ware w) => w switch
    {
        Ware.Grain => (2, 2, 3), Ware.Flour => (2, 2, 8), Ware.Bread => (1, 1, 2), Ware.Greens or Ware.Fish or Ware.Meat => (2, 1, 3), Ware.Cheese => (1, 1, 2), Ware.Ale => (1, 2, 3), Ware.Ore or Ware.Clay => (1, 1, 1), Ware.Charcoal => (2, 2, 1),
        Ware.Iron => (1, 2, 1), Ware.Pot => (2, 2, 1), Ware.Wool => (2, 2, 2), Ware.Cloth => (2, 1, 2), Ware.Clothes => (2, 2, 1), Ware.Hide => (2, 2, 1), Ware.Leather => (2, 1, 1), Ware.Shoes => (2, 1, 1), Ware.Tallow => (1, 1, 4), Ware.Candle => (1, 1, 8), Ware.Lantern => (1, 2, 1), Ware.Lock or Ware.Awl or Ware.Quill or Ware.Shuttle => (1, 1, 1), Ware.Knife or Ware.Cleaver or Ware.Hammer or Ware.Shears or Ware.Sickle or Ware.Tongs or Ware.Ladle or Ware.Censer or Ware.Plane or Ware.Pestle or Ware.Scoop or Ware.Whip or Ware.Ledger
            or Ware.Saw or Ware.Crowbar or Ware.Hoe or Ware.Spade or Ware.Shovel or Ware.Peel or Ware.Paddle or Ware.Crook or Ware.Rod => (1, 2, 1),      // the long ones stick out at the top, so that a pouch is enough to work with
        Ware.Pan or Ware.Scythe => (2, 2, 1), Ware.Axe => (1, 3, 1), Ware.Pick => (2, 3, 1), Ware.Herb => (1, 1, 5),
        _ when ArmOf(w) != Arm.None => ArmOf(w) switch { Arm.Dagger or Arm.Hammer => (1, 2, 1), Arm.Axe => (1, 3, 1), Arm.Pick => (2, 3, 1), Arm.Maul => (2, 4, 1), Arm.SwordAndShield => (3, 4, 1), Arm.Bow => (1, 4, 1), _ => default },      // a spear and a longbow are too long for any bag
        _ => ArmourOf(w) switch { Armour.Padded => (3, 2, 1), Armour.Mail => (3, 3, 1), Armour.Plate => (4, 4, 1), _ => default }
    };
    static readonly Ware[] BigFirst = Enum.GetValues<Ware>().Concat(AllGear).Where(w => Shape(w).Of > 0).OrderByDescending(w => Shape(w).W * Shape(w).H).ToArray();

    /// <summary>Lays goods out in the bags, the bulky first and into the largest bag, small things into the pouch. What found no room is counted in <paramref name="over"/>.</summary>
    /// <summary>With no bag on them at all they still have their hands: one bundle does not count as over.</summary>
    /// <param name="wished">Where its owner has put things, the last put first. It is kept to as long as everything still goes in.</param>
    public static List<Packed> Lay(Func<Ware, int> has, Slings on, out int over, IReadOnlyList<Packed>? wished = null)
    {
        var all = new List<Packed>(); over = 0; bool hands = on == Slings.None; var full = Size.Select((s, b) => on.HasFlag(Of((Bag)b)) ? new bool[s.W, s.H] : new bool[0, 0]).ToArray();
        var bundles = BigFirst.ToDictionary(w => w, w => (has(w) + Shape(w).Of - 1) / Shape(w).Of);
        foreach (var p in wished ?? [])
        {
            if (!bundles.TryGetValue(p.What, out int more) || more <= 0 || (int)p.Bag < 0 || (int)p.Bag >= Size.Length) continue; var (wide, high, _) = Shape(p.What); if (!Free(full[(int)p.Bag], p.X, p.Y, wide, high)) continue;
            Fill(full[(int)p.Bag], p.X, p.Y, wide, high); bundles[p.What]--; all.Add(p with { W = wide, H = high });
        }
        foreach (var g in all.GroupBy(p => p.What).ToList())      // the bundle that was not full stays the one that is not
        {
            int left = has(g.Key), of = Shape(g.Key).Of; foreach (var p in g.OrderByDescending(p => p.Count).ToList()) { int n = Math.Min(left, of); all[all.IndexOf(p)] = p with { Count = n }; left -= n; }
        }
        foreach (var w in BigFirst)
        {
            var (wide, high, of) = Shape(w);
            for (int left = has(w) - all.Where(p => p.What == w).Sum(p => p.Count); left > 0; left -= of) if (Spot(wide, high) is { } p) all.Add(new((Bag)p.Bag, p.X, p.Y, wide, high, w, Math.Min(left, of))); else if (hands) hands = false; else over += Math.Min(left, of);
        }
        return over > 0 && wished != null ? Lay(has, on, out over) : all;
        static bool Free(bool[,] f, int x, int y, int wide, int high) { if (x < 0 || y < 0 || x + wide > f.GetLength(0) || y + high > f.GetLength(1)) return false; for (int j = 0; j < high; j++) for (int i = 0; i < wide; i++) if (f[x + i, y + j]) return false; return true; }
        static void Fill(bool[,] f, int x, int y, int wide, int high) { for (int j = 0; j < high; j++) for (int i = 0; i < wide; i++) f[x + i, y + j] = true; }
        (int Bag, int X, int Y)? Spot(int wide, int high)
        {
            foreach (int b in wide * high == 1 ? new[] { 0, 1, 2, 3, 4 } : new[] { 2, 1, 3, 4, 0 })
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
    /// <summary>Which of the bags that everybody and every horse comes with are not on them any more.</summary>
    internal Slings Off;
    /// <summary>The bags they have on, and on their horse.</summary>
    public Slings On => (Slings.Usual | (HasPack ? Slings.Pack : 0) | (HasHorse ? Slings.Saddlebags : 0)) & ~Off;
    internal void Wear(Slings one, bool on) { if (one == Slings.Pack) HasPack = on; else Off = on ? Off & ~one : Off | one; Version++; }
    /// <summary>What the saddlebags add to what they can take along, in kilograms.</summary>
    internal int BySaddle => On.HasFlag(Slings.Saddlebags) ? InTheBags : 0;
    /// <summary>What they carry on foot, in kilograms.</summary>
    public int OnFoot => Measured ? Bags.OnFoot : Labour.CarryLimit;
    /// <summary>What is on a cart needs no room in a bag.</summary>
    internal bool Squares => Measured && !Hitched;
    /// <summary>Whether all they have goes into their bags, or need not.</summary>
    internal bool Fits { get { if (!Squares) return true; Bags.Lay(InBag, On, out int over); return over == 0; } }
    int InSquares(Ware w, int most)
    {
        var (_, _, of) = Bags.Shape(w); if (!Squares || of == 0 || most <= 0) return most; int had = Has(w), n = most;
        while (n > 0) { Bags.Lay(k => InBag(k) + (k == w ? n : 0), On, out int over); if (over == 0) return n; n -= 1 + (had + n - 1) % of; }
        return 0;
    }
    /// <summary>Whether what they would have after a trade goes into their bags.</summary>
    internal bool Bagged(int[] gives, int[] gets, bool losesHorse = false) { if (!Squares) return true; Bags.Lay(k => (int)k < gives.Length ? Has(k) - gives[(int)k] + gets[(int)k] : InBag(k), losesHorse ? On & ~Slings.Saddlebags : On, out int over); return over == 0; }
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
        if (Gets(who, (arm, 100, 0), mark)) return;
        var s = new Spill { Of = who, At = at, Day = Day, Free = false }; AddArm(s.Arms, s.Marks, ref s.ArmMarks, (arm, 100, 0), mark); _spills.Add(s);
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
        var mark = who.Unmark(arm); AddArm(s.Arms, s.Marks, ref s.ArmMarks, who.Lose(arm), mark); _spills.Add(s); who.Touch(); return true;
    }
    /// <summary>Sews a bag they have not got out of leather.</summary>
    public bool Sew(Settler who, Slings one) { if (!_settlers.Contains(who) || !Bags.Each.Contains(one) || who.On.HasFlag(one) || one == Slings.Saddlebags && !who.HasHorse || !who.Spend(Ware.Leather, Bags.Leather(one))) return false; who.Wear(one, true); who.Touch(); return true; }

    /// <summary>Takes a bag off with what is in it and lays it down, where it lies as a thing of its own until somebody takes it up.</summary>
    /// <param name="holds">What its owner has in it, by ware, as they laid it out themselves. If they do not say, or it does not add up, it is what the reckoning puts there.</param>
    /// <returns>Null if it lies there, or why it stays on.</returns>
    public string? TakeOff(Settler who, Point at, Slings one, int[]? holds = null)
    {
        if (!_settlers.Contains(who) || !Bags.Each.Contains(one) || !who.On.HasFlag(one)) return "You have none on."; var body = who.Hitched ? who.OnBody() : null; var keep = Enumerable.Range(0, Bags.Kinds).Select(i => i < Callings.Wares ? body?[i] ?? who.Has((Ware)i) : Bags.IsGear((Ware)i) ? who.InBag((Ware)i) : 0).ToArray();
        bool Fits(int[] h) { if (h.Length != Bags.Kinds || Enumerable.Range(0, h.Length).Any(i => h[i] < 0 || h[i] > keep[i] || h[i] > 0 && Bags.Shape((Ware)i).Of == 0)) return false; Bags.Lay(w => h[(int)w], one, out int over); return over == 0; }
        if (holds == null || !Fits(holds)) { holds = new int[Bags.Kinds]; foreach (var p in Bags.Lay(w => keep[(int)w], who.On, out _)) if (Bags.Of(p.Bag) == one) holds[(int)p.What] += p.Count; }
        if (who.Squares) { Bags.Lay(w => keep[(int)w] - holds[(int)w], who.On & ~one, out int left); if (left > 0) return "What is left would not go in your other bags. Lay some of it down first."; }
        double goes = Enumerable.Range(0, holds.Length).Sum(i => holds[i] == 0 ? 0 : holds[i] * (i < Callings.Wares ? Settler.Heft((Ware)i) : Bags.GearWeighs((Ware)i))); if (one == Slings.Saddlebags && who.Weight - goes > who.Limit - who.BySaddle) return "You could not carry the rest without them. Lay some of it down first.";
        var c = new Chest { Id = _chestIds++, Keeper = who, At = at, Kind = Bags.Laid(one), Turn = (int)(Own(_chestIds, Day, 47) * 360) }; for (int i = 0; i < holds.Length; i++) if (i >= Callings.Wares) for (int n = holds[i]; n > 0; n--) { who.Touch(); if (!MovePacked(who, c, (Ware)i)) break; } else if (holds[i] > 0 && who.Spend((Ware)i, holds[i])) c.Books.Stock[i] = holds[i];
        who.Wear(one, false); _chests.Add(c); who.Touch(); return null;
    }
    /// <summary>Takes up a bag that lies there and puts it on, whosever it was, with what is in it.</summary>
    /// <param name="worth">What it was worth, with what was in it.</param>
    /// <returns>Null if they have it on, or why not.</returns>
    public string? PutOn(Settler who, Chest c, out long worth)
    {
        worth = 0; var one = Bags.Of(c.Kind); if (!_settlers.Contains(who) || !_chests.Contains(c) || one == Slings.None) return "It is not there any more."; if (who.On.HasFlag(one)) return one == Slings.Saddlebags ? "Your horse has its saddlebags on." : $"You have a {Bags.Named(one)} on already."; if (one == Slings.Saddlebags && !who.HasHorse) return "You have no horse to put them on.";
        var price = Nearest(c.At).Market.Price; worth = (long)(Bags.Leather(one) * price[(int)Ware.Leather] + Enum.GetValues<Ware>().Sum(w => c.Has(w) * price[(int)w]) + (c.Arms.Count + 3 * c.Suits.Count) * price[(int)Ware.Iron]);
        _chests.Remove(c); who.Wear(one, true); foreach (var w in Enum.GetValues<Ware>()) if (c.Has(w) is > 0 and var n) Give(who, c.At, w, n);
        var cMarks = AlignMarks(c.Arms, c.Marks, ref c.ArmMarks);
        for (int i = 0; i < c.Arms.Count; i++) { var a = c.Arms[i]; var m = cMarks[i]; if (who.RoomInBag(Bags.As(a.Arm))) AddArm(who.Packed.Arms, who.Packed.Marks, ref who.Packed.ArmMarks, a, m); else { var s = new Spill { Of = who, At = c.At, Day = Day, Free = false }; AddArm(s.Arms, s.Marks, ref s.ArmMarks, a, m); _spills.Add(s); } }
        foreach (var a in c.Suits) if (who.RoomInBag(Bags.As(a.Armour))) who.Packed.Suits.Add(a); else _spills.Add(new Spill { Of = who, At = c.At, Day = Day, Free = false, Armour = a.Armour, ArmourLeft = a.Left });
        if (c.Keeper != who) { c.Keeper.ChestLost = $"Somebody has gone off with the {c.Name} you left, and what was in it."; c.Keeper.ChestLostOn = Day; c.Keeper.Touch(); } who.Touch(); return null;
    }
}
