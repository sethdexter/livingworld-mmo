namespace LivingWorld.Sim;

// Weapons and armour that lie in a bag or a chest and are not worn. In the squares they are told apart from goods by a number above every ware's.
public static partial class Bags
{
    /// <summary>One more than the highest number that anything in a bag goes by.</summary>
    public const int Kinds = 160; const int Arms = 128, Suits = 144;
    public static Ware As(Arm a) => (Ware)(Arms + (int)a);
    public static Ware As(Armour a) => (Ware)(Suits + (int)a);
    public static bool IsGear(Ware w) => (int)w >= Arms;
    public static Arm ArmOf(Ware w) => (int)w is > Arms and < Suits ? (Arm)((int)w - Arms) : Arm.None;
    public static Armour ArmourOf(Ware w) => (int)w > Suits ? (Armour)((int)w - Suits) : Armour.None;
    /// <summary>What the like of it weighs in a bag. On the body it is worn, and weighs nothing here.</summary>
    public static double GearWeighs(Ware w) => ArmOf(w) != Arm.None ? Callings.Weighs[(int)Ware.Iron] : ArmourOf(w) switch { Armour.Padded => 4, Armour.Mail => 10, Armour.Plate => 15, _ => 0 };
    static Ware[]? _allGear; static Ware[] AllGear => _allGear ??= Enum.GetValues<Arm>().Where(a => a != Arm.None).Select(As).Concat(Enum.GetValues<Armour>().Where(a => a != Armour.None).Select(As)).ToArray();      // made when first asked for: which file of a class is set up first is not said
}

/// <summary>The weapons and armour lying in one bag, chest or the like, each with what it has been through.</summary>
public sealed class Rack
{
    internal readonly List<(Arm Arm, float Condition, int Mends)> Arms = new(); internal readonly List<Mark> Marks = new(); internal readonly List<(Armour Armour, int Left)> Suits = new();
    internal List<Mark?>? ArmMarks;
    public IEnumerable<(Arm Arm, int Condition)> Weapons => Arms.Select(a => (a.Arm, (int)Math.Clamp(a.Condition, 0, 100))); public IEnumerable<(Armour Armour, int Left)> Armours => Suits;
    public int Has(Ware gear) => Bags.ArmOf(gear) is not Arm.None and var a ? Arms.Count(x => x.Arm == a) : Suits.Count(x => x.Armour == Bags.ArmourOf(gear));
    public double Weight => Arms.Count * Bags.GearWeighs(Bags.As(Arm.Axe)) + Suits.Sum(s => Bags.GearWeighs(Bags.As(s.Armour)));
}

public sealed partial class Settler
{
    Rack? _packed; /// <summary>The weapons and armour in their bags. shortcut: not told by bag; which one they lie in is the client's to say, as with goods.</summary>
    public Rack Packed => _packed ??= new();
    /// <summary>How many of something, goods or gear, there are to lie in their bags.</summary>
    public int InBag(Ware w) => Bags.IsGear(w) ? Packed.Has(w) : Has(w);
    /// <summary>Whether one more weapon or suit of armour goes into their bags. With a cart along, goods can make way for it.</summary>
    internal bool RoomInBag(Ware gear) { if (Bags.Shape(gear).Of == 0) return false; Bags.Lay(k => (Bags.IsGear(k) || Squares ? InBag(k) : 0) + (k == gear ? 1 : 0), On, out int over); return over == 0; }
}

public sealed partial class Realm
{
    /// <summary>A weapon comes to somebody: on their body if there is a place for it, else into a bag. False if there is room in neither.</summary>
    static bool Gets(Settler who, (Arm Arm, float Condition, int Mends) a, Mark? m)
    {
        if (!who.Owns(a.Arm) && who.RoomForArm) { who.Gain(a.Arm, a.Condition, a.Mends); who.SetMark(a.Arm, m); return true; }
        if (!who.Measured || !who.RoomInBag(Bags.As(a.Arm))) return false; AddArm(who.Packed.Arms, who.Packed.Marks, ref who.Packed.ArmMarks, a, m); who.Touch(); return true;
    }
    static bool Gets(Settler who, (Armour Armour, int Left) a)
    {
        if (who.Armour == Armour.None) (who.Armour, who.ArmourLeft) = a; else if (who.RoomInBag(Bags.As(a.Armour))) who.Packed.Suits.Add(a); else return false; who.Touch(); return true;
    }

    /// <summary>Puts a weapon from their hand or back, or the armour they wear, into a bag. False if it is too long for one, or there is no room.</summary>
    public bool Pack(Settler who, Ware gear)
    {
        if (!_settlers.Contains(who) || !who.RoomInBag(gear)) return false;
        if (Bags.ArmOf(gear) is not Arm.None and var a) { if (!who.Owns(a)) return false; var m = who.Unmark(a); AddArm(who.Packed.Arms, who.Packed.Marks, ref who.Packed.ArmMarks, who.Lose(a), m); }
        else { if (who.Armour == Armour.None || Bags.As(who.Armour) != gear) return false; who.Packed.Suits.Add((who.Armour, who.ArmourLeft)); who.Armour = Armour.None; who.ArmourLeft = 0; }
        who.Touch(); return true;
    }
    /// <summary>Takes a weapon or armour out of a bag and onto the body. What is there already goes into the bag for it.</summary>
    /// <param name="for_">The weapon that is to make way, if both places are taken. None: whichever goes in.</param>
    public bool Unpack(Settler who, Ware gear, Arm for_ = Arm.None)
    {
        if (!_settlers.Contains(who)) return false; var r = who.Packed;
        if (Bags.ArmOf(gear) is not Arm.None and var a)
        {
            int i = r.Arms.FindIndex(x => x.Arm == a); if (i < 0 || who.Owns(a)) return false; var it = r.Arms[i]; var m = TakeArmAt(r.Arms, r.Marks, ref r.ArmMarks, i);
            if (!who.RoomForArm && !(for_ != Arm.None ? Pack(who, Bags.As(for_)) : who.Bears.ToArray().Any(x => Pack(who, Bags.As(x))))) { AlignMarks(r.Arms, r.Marks, ref r.ArmMarks).Insert(i, m); r.Arms.Insert(i, it); if (m != null) r.Marks.Add(m); return false; }
            who.Gain(it.Arm, it.Condition, it.Mends); who.SetMark(a, m);
        }
        else
        {
            int i = r.Suits.FindIndex(x => Bags.As(x.Armour) == gear); if (i < 0) return false; var it = r.Suits[i]; r.Suits.RemoveAt(i);
            if (who.Armour != Armour.None && !Pack(who, Bags.As(who.Armour))) { r.Suits.Insert(i, it); return false; }
            (who.Armour, who.ArmourLeft) = it;
        }
        who.Touch(); return true;
    }
    /// <summary>Lays a weapon or armour out of a bag on the ground.</summary>
    public bool LayPacked(Settler who, Point at, Ware gear)
    {
        if (!_settlers.Contains(who)) return false; var r = who.Packed; int i = Bags.ArmOf(gear) != Arm.None ? r.Arms.FindIndex(x => Bags.As(x.Arm) == gear) : r.Suits.FindIndex(x => Bags.As(x.Armour) == gear); if (i < 0) return false;
        var s = new Spill { Of = who, At = at, Day = Day, Free = false }; if (Bags.ArmOf(gear) is not Arm.None) { var it = r.Arms[i]; AddArm(s.Arms, s.Marks, ref s.ArmMarks, it, TakeArmAt(r.Arms, r.Marks, ref r.ArmMarks, i)); } else { (s.Armour, s.ArmourLeft) = r.Suits[i]; r.Suits.RemoveAt(i); }
        _spills.Add(s); who.Touch(); return true;
    }
    /// <summary>Puts a weapon or armour into a chest or a bag that lies there: out of their own bag, or off the body.</summary>
    public bool StowGear(Chest? c, Settler who, Ware gear, bool worn)
    {
        if (!Uses(who, c) || !c.Shuts && Bags.Of(c.Kind) == Slings.None || c.Weight + Bags.GearWeighs(gear) > c.Room || !c.RoomFor(gear)) return false;
        if (!worn) { if (!MovePacked(who, c, gear)) return false; }
        else if (Bags.ArmOf(gear) is not Arm.None and var a) { if (!who.Owns(a)) return false; var m = who.Unmark(a); AddArm(c.Arms, c.Marks, ref c.ArmMarks, who.Lose(a), m); }
        else { if (who.Armour == Armour.None || Bags.As(who.Armour) != gear) return false; c.Suits.Add((who.Armour, who.ArmourLeft)); who.Armour = Armour.None; who.ArmourLeft = 0; }
        who.Touch(); return true;
    }
    static bool MovePacked(Settler who, Chest c, Ware gear)
    {
        var r = who.Packed; int i = Bags.ArmOf(gear) != Arm.None ? r.Arms.FindIndex(x => Bags.As(x.Arm) == gear) : r.Suits.FindIndex(x => Bags.As(x.Armour) == gear); if (i < 0) return false;
        if (Bags.ArmOf(gear) is not Arm.None) { var it = r.Arms[i]; AddArm(c.Arms, c.Marks, ref c.ArmMarks, it, TakeArmAt(r.Arms, r.Marks, ref r.ArmMarks, i)); } else { c.Suits.Add(r.Suits[i]); r.Suits.RemoveAt(i); } return true;
    }
    /// <summary>Armour out of a chest, onto the body or into a bag.</summary>
    public bool TakeSuit(Chest? c, Settler who, Armour a)
    {
        if (!Uses(who, c) || c.Suits.FindIndex(x => x.Armour == a) is not (>= 0 and var i) || !Gets(who, c.Suits[i])) return false; c.Suits.RemoveAt(i); Took(who, c, Named(a)); return true;
    }
}

public sealed partial class Chest
{
    List<(Armour Armour, int Left)>? _suits; internal List<(Armour Armour, int Left)> Suits => _suits ??= new();
    /// <summary>The armour in it, and the blows each will still take.</summary>
    public IEnumerable<(Armour Armour, int Left)> Armours => Suits;
    int InIt(Ware w) => !Bags.IsGear(w) ? Has(w) : Bags.ArmOf(w) is not Arm.None and var a ? Arms.Count(x => x.Arm == a) : Suits.Count(x => x.Armour == Bags.ArmourOf(w));
    /// <summary>Whether so many more go in by their squares, if it is a bag. A chest goes by weight alone.</summary>
    internal bool RoomFor(Ware w, int n = 1) { if (Bags.Of(Kind) == Slings.None) return true; if (Bags.Shape(w).Of == 0) return false; Bags.Lay(k => InIt(k) + (k == w ? n : 0), Bags.Of(Kind), out int over); return over == 0; }
}
