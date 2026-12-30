using LiteNetLib.Utils;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>What hangs on somebody for all to see: the weapons they have on them and not in their hand, and what they carry on the back: 0 nothing, 1 a satchel, 2 a full one, 3 a pack, 4 a full pack.</summary>
public readonly record struct Slung(Arm Back, Arm Other, byte Bag, Marks Marks = Marks.None)
{
    internal ushort Bits => (ushort)((int)Back | (int)Other << 4 | Bag << 8 | (int)Marks << 12);
    internal static Slung Of(int bits) => new((Arm)(bits & 15), (Arm)(bits >> 4 & 15), (byte)(bits >> 8 & 15), (Marks)(bits >> 12 & 15));
    public static Slung Of(IEnumerable<Arm> bears, Arm inHand, bool pack, int weight, int onFoot)
    {
        var (back, other) = (Arm.None, Arm.None); foreach (var a in bears) if (a == inHand || a == Arm.None) continue; else if (back == Arm.None) back = a; else { other = a; break; }
        return new(back, other, (byte)((pack ? 3 : 1) + (weight * 2 > onFoot ? 1 : 0)));
    }
    /// <summary>What one of the land has on them out of doors. They are people like the players: a satchel is on everybody grown, an axe on many, and whoever hauls or trades is laden.
    /// shortcut: read off their calling, since what a household owns is one store; read it off what they carry when each has things of their own.</summary>
    internal static Slung Of(Figure figure, Job job, int seed, bool moving)
    {
        if (figure is Figure.Boy or Figure.Girl or Figure.Wagon or Figure.HorseWagon or >= Figure.Troll and not (Figure.Archer or Figure.Longbowman)) return default;
        bool hauls = moving && (job is Job.Merchant or Job.Grocer || Callings.Of(job) is { Loads: > 0 });
        return new(Folk.Holds(figure) != Arm.Axe && seed % 2 == 0 ? Arm.Axe : seed % 4 == 1 ? Arm.Dagger : Arm.None, Arm.None, (byte)(job is Job.Merchant ? 4 : hauls ? 2 : 1));
    }
}

/// <summary>What somebody wears that tells what they are about: a robber's cloth over nose and mouth, the band on the arm of whoever is hired to guard.</summary>
[Flags] public enum Marks : byte { None = 0, Cloth = 1, Band = 2 }

/// <summary>Everything a player has on them, for their own bag page.</summary>
public sealed class Belongings
{
    public long Coins; public int Weight, Limit, OnFoot, Blocks, ArmourLeft, Arrows, Keys, Papers, Doses, Clothes; public bool HasPack, Loaded, HasHood, Hooded, Torch, Hurt; public Armour Armour; public Arm InHand;
    public readonly int[] Goods = new int[Callings.Wares]; public (Arm Arm, int Condition)[] Arms = Array.Empty<(Arm, int)>();
    public int Has(Ware w) => Goods[(int)w];
    public Slung Slung => Slung.Of(Arms.Select(a => a.Arm), InHand, HasPack, Weight, OnFoot) with { Marks = Marks };
    public Marks Marks;
    internal static byte[] Pack(Settler me, Arm inHand, Marks marks = Marks.None)
    {
        var w = new NetDataWriter(); w.Put((byte)Tells.Bag); w.Put(me.Coins); w.Put(me.Weight); w.Put(me.Limit); w.Put(me.OnFoot); w.Put(me.Has(Stuff.Block)); w.Put(me.ArmourLeft); w.Put(me.Arrows); w.Put(me.Keys.Count); w.Put(me.Papers.Count); w.Put(me.Doses); w.Put((int)Math.Round(me.Condition(Gear.Clothes)));
        w.Put(me.HasPack); w.Put(me.Hitched || me.HasHorse); w.Put(me.HasHood); w.Put(me.Hooded); w.Put(me.TorchLit); w.Put(me.Health < 100 || me.Bleeds); w.Put((byte)me.Armour); w.Put((byte)inHand); w.Put((byte)marks);
        for (int i = 0; i < Callings.Wares; i++) w.Put((ushort)Math.Min(ushort.MaxValue, me.Has((Ware)i)));
        var arms = me.Bears.ToArray(); w.Put((byte)arms.Length); foreach (var a in arms) { w.Put((byte)a); w.Put((byte)Math.Clamp(Upkeep.Of(a) is { } g ? me.Condition(g) : 100, 0, 100)); } return w.CopyData();
    }
    internal static Belongings Unpack(NetDataReader from)
    {
        var b = new Belongings { Coins = from.GetLong(), Weight = from.GetInt(), Limit = from.GetInt(), OnFoot = from.GetInt(), Blocks = from.GetInt(), ArmourLeft = from.GetInt(), Arrows = from.GetInt(), Keys = from.GetInt(), Papers = from.GetInt(), Doses = from.GetInt(), Clothes = from.GetInt(), HasPack = from.GetBool(), Loaded = from.GetBool(), HasHood = from.GetBool(), Hooded = from.GetBool(), Torch = from.GetBool(), Hurt = from.GetBool(), Armour = (Armour)from.GetByte(), InHand = (Arm)from.GetByte(), Marks = (Marks)from.GetByte() };
        for (int i = 0; i < b.Goods.Length; i++) b.Goods[i] = from.GetUShort(); b.Arms = new (Arm, int)[from.GetByte()]; for (int i = 0; i < b.Arms.Length; i++) b.Arms[i] = ((Arm)from.GetByte(), from.GetByte()); return b;
    }
}

sealed partial class Dealings
{
    /// <summary>For tests that hand somebody a cartload: nobody is held to what a body carries.</summary>
    public static bool CarryAnything;

    /// <summary>What they do at their bag, wherever they stand. False if it was something else.</summary>
    bool BagDo(string what)
    {
        if (!what.StartsWith("bag:")) return false; var w = what.Split(':'); int N(int i) => i < w.Length && int.TryParse(w[i], out int n) ? n : -1; if (_busy == Busy.Lie || Bound) return true;
        switch (w[1])
        {
            case "lay" when N(2) is >= 0 and < Callings.Wares: if (_realm.LayDown(Me, At, (Ware)N(2), N(3)) is > 0 and var n) _word = $"You lay down {Realm.Counted(n, (Ware)N(2))}."; break;
            case "layarm" when Enum.IsDefined((Arm)N(2)): if (_realm.LayDown(Me, At, (Arm)N(2))) _word = $"You lay down {Combat.Of((Arm)N(2)).Name}."; break;
            case "doff": if (Me.Armour != Armour.None) _word = _realm.Doff(Me, At); break;
            case "hood": _word = _realm.Hood(Me, !Me.Hooded).Say; break;
            case "makehood": _word = _realm.MakeHood(Me).Say; break;
            case "coat": _word = _realm.ChangeClothes(Me).Say; break;
            case "bind": _word = _realm.Bind(Me) ? "You bind the wound with herbs." : "There is nothing to bind, or nothing to bind it with."; break;
            case "sew": _word = _realm.SewPack(Me) ? "You sew a pack for your back." : $"A pack takes {Realm.Counted(Bags.LeatherForAPack, Ware.Leather)}."; break;
        }
        return true;
    }
}
