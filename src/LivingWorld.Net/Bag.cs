using LiteNetLib.Utils;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>What hangs on somebody for all to see: the weapons they have on them and not in their hand, and what they carry on the back: 0 nothing, 1 a satchel, 2 a full one, 3 a pack, 4 a full pack, each with a pouch at the belt, 5 the pouch alone, 6 a satchel and 7 a pack without it.</summary>
public readonly record struct Slung(Arm Back, Arm Other, byte Bag, Marks Marks = Marks.None, Shouldered Load = Shouldered.Nothing)
{
    internal ushort Bits => (ushort)((int)Back | (int)Other << 4 | Bag << 8 | ((int)Load & 1) << 11 | ((int)Marks & 3) << 12 | ((int)Load >> 1) << 14);      // the load takes the bits that the bag and the marks leave free
    internal static Slung Of(int bits) => new((Arm)(bits & 15), (Arm)(bits >> 4 & 15), (byte)(bits >> 8 & 7), (Marks)(bits >> 12 & 3), (Shouldered)(bits >> 11 & 1 | (bits >> 14 & 3) << 1));
    /// <summary>What of all somebody has lies over their shoulder: the heaviest of what goes in no bag. With a horse or a cart along it is on that.</summary>
    public static Shouldered Over(Func<Ware, int> has, int blocks, bool drawn)
    {
        if (drawn) return Shouldered.Nothing; var (load, most) = (Shouldered.Nothing, 0.0); double stone = blocks * Labour.Weight[(int)Stuff.Block]; if (stone > 0) (load, most) = (Shouldered.Blocks, stone);
        foreach (var w in Enum.GetValues<Ware>()) if (Bags.Shape(w).Of == 0 && has(w) * Settler.Heft(w) is var kg && kg > most) (load, most) = (As(w), kg); return load;
    }
    static Shouldered As(Ware w) => w switch { Ware.Plank => Shouldered.Planks, Ware.Log => Shouldered.Logs, Ware.Stone => Shouldered.Stone, _ => Shouldered.Sack };
    public static Slung Of(IEnumerable<Arm> bears, Arm inHand, Slings on, int weight, int onFoot)
    {
        var (back, other) = (Arm.None, Arm.None); foreach (var a in bears) if (a == inHand || a == Arm.None) continue; else if (back == Arm.None) back = a; else { other = a; break; }
        return new(back, other, (byte)((on & (Slings.Satchel | Slings.Pack)) == 0 ? on.HasFlag(Slings.Pouch) ? 5 : 0 : !on.HasFlag(Slings.Pouch) ? on.HasFlag(Slings.Pack) ? 7 : 6 : (on.HasFlag(Slings.Pack) ? 3 : 1) + (weight * 2 > onFoot ? 1 : 0)));
    }
    /// <summary>What one of the land has on them out of doors. They are people like the players: a satchel is on everybody grown, an axe on many, and whoever hauls or trades is laden.
    /// shortcut: read off their calling, since what a household owns is one store; read it off what they carry when each has things of their own.</summary>
    internal static Slung Of(Figure figure, Job job, int seed, bool moving, bool fromWork = false)
    {
        if (figure is Figure.Boy or Figure.Girl or Figure.Wagon or Figure.HorseWagon or >= Figure.Troll and not (Figure.Archer or Figure.Longbowman)) return default;
        bool hauls = moving && (job is Job.Merchant or Job.Grocer || Callings.Of(job) is { Loads: > 0 });
        return new(Folk.Holds(figure) != Arm.Axe && seed % 2 == 0 ? Arm.Axe : seed % 4 == 1 ? Arm.Dagger : Arm.None, Arm.None, (byte)(job is Job.Merchant ? 4 : hauls ? 2 : 1), Load: moving && fromWork && Callings.Of(job) is { Loads: >= 2, Makes: [var brings, ..] } ? As(brings.W) : Shouldered.Nothing);      // woodcutters come home under logs, quarrymen under stone
    }
}

/// <summary>What somebody carries on the shoulder for all to see.</summary>
public enum Shouldered : byte { Nothing, Planks, Logs, Stone, Blocks, Sack }

/// <summary>What somebody wears that tells what they are about: a robber's cloth over nose and mouth, the band on the arm of whoever is hired to guard.</summary>
[Flags] public enum Marks : byte { None = 0, Cloth = 1, Band = 2 }

/// <summary>How it stands with somebody's cart: none, along with them and what draws it, standing by them, or left elsewhere.</summary>
public enum CartIs : byte { None, ByHand, ByOx, ByHorse, Here, Away }

/// <summary>A chest, barrel or other holder that a player has open before them, and what is in it.</summary>
/// <param name="Whose">0 their own, 1 a friend's, 2 somebody else's: what is taken from it is stolen.</param>
/// <param name="Holds">What it holds, in kilograms, or 0 if nothing can be put in.</param>
public sealed record Holding(int Id, Vessel Kind, byte Whose, int Holds, int Weighs, long Coins, int[] Goods, (Arm Arm, int Condition)[] Arms, (Armour Armour, int Left)[] Suits)
{
    /// <summary>Whether weapons and armour go in it: it shuts, or it is a bag that lies there, and then they must fit.</summary>
    public bool TakesGear(Ware gear) => Whose < 2 && (Holder.Of(Kind).Shuts || Bags.Of(Kind) != Slings.None && Bags.Shape(gear).Of > 0);
    public bool Takes(Ware w) => Whose < 2 && !Bags.IsGear(w) && w != Ware.Beast && !Callings.Service(w) && Chest.Takes(Kind, w); public bool Shuts => Whose < 2 && Holder.Of(Kind).Shuts;
    internal void Pack(NetDataWriter w) { w.Put(Id); w.Put((byte)Kind); w.Put(Whose); w.Put(Holds); w.Put(Weighs); w.Put(Coins); foreach (int n in Goods) w.Put((ushort)Math.Min(ushort.MaxValue, n)); w.Put((byte)Arms.Length); foreach (var (a, c) in Arms) { w.Put((byte)a); w.Put((byte)c); } w.Put((byte)Suits.Length); foreach (var (a, c) in Suits) { w.Put((byte)a); w.Put((byte)c); } }
    internal static Holding Unpack(NetDataReader r)
    {
        var h = new Holding(r.GetInt(), (Vessel)r.GetByte(), r.GetByte(), r.GetInt(), r.GetInt(), r.GetLong(), new int[Callings.Wares], Array.Empty<(Arm, int)>(), Array.Empty<(Armour, int)>()); for (int i = 0; i < h.Goods.Length; i++) h.Goods[i] = r.GetUShort();
        var arms = new (Arm, int)[r.GetByte()]; for (int i = 0; i < arms.Length; i++) arms[i] = ((Arm)r.GetByte(), r.GetByte()); var suits = new (Armour, int)[r.GetByte()]; for (int i = 0; i < suits.Length; i++) suits[i] = ((Armour)r.GetByte(), r.GetByte()); return h with { Arms = arms, Suits = suits };
    }
}

/// <summary>Everything a player has on them, for their own bag page.</summary>
public sealed class Belongings
{
    public long Coins; public int Weight, Limit, OnFoot, Blocks, ArmourLeft, Arrows, Keys, Papers, Doses, Clothes; public Slings On; public bool Loaded, HasHood, Hooded, Torch, Lantern, Hurt; public Armour Armour; public Arm InHand;
    public readonly int[] Goods = new int[Callings.Wares]; public (Arm Arm, int Condition)[] Arms = Array.Empty<(Arm, int)>();
    public int Has(Ware w) => Goods[(int)w];
    /// <summary>The weapons and armour in their bags, and how many of anything lie in them.</summary>
    public (Arm Arm, int Condition)[] Packed = Array.Empty<(Arm, int)>(); public (Armour Armour, int Left)[] Suits = Array.Empty<(Armour, int)>();
    public int InBag(Ware w) => !Bags.IsGear(w) ? Has(w) : Bags.ArmOf(w) is not Arm.None and var a ? Packed.Count(x => x.Arm == a) : Suits.Count(x => x.Armour == Bags.ArmourOf(w));
    public double GearWeighs => Packed.Sum(x => Bags.GearWeighs(Bags.As(x.Arm))) + Suits.Sum(x => Bags.GearWeighs(Bags.As(x.Armour)));
    public Slung Slung => Slung.Of(Arms.Select(a => a.Arm), InHand, On, Weight, OnFoot) with { Marks = Marks, Load = Load };
    public Shouldered Load => Slung.Over(Has, Blocks, Loaded || Hauls);
    public Marks Marks;
    /// <summary>What they have open before them.</summary>
    public Holding? Open;
    /// <summary>What F says by their own cart: the client opens the bag page at it, where the cart lies open beside the bags.</summary>
    public const string ByTheCart = "F  load or unload your cart";
    /// <summary>Their cart, what is on it, and where it stands if it is not here.</summary>
    public CartIs Cart; public bool HasHorse; public Point CartAt; public int CartBlocks; public readonly int[] OnCart = new int[Callings.Wares];
    public bool Hauls => Cart is CartIs.ByHand or CartIs.ByOx or CartIs.ByHorse;
    public int CartWeighs { get { double sum = CartBlocks * Labour.Weight[(int)Stuff.Block]; for (int i = 0; i < OnCart.Length; i++) sum += OnCart[i] * Settler.Heft((Ware)i); return (int)Math.Ceiling(sum); } }
    public int CartHolds => Cart == CartIs.ByHand ? Settler.ByHandOnTheCart : Settler.OnTheCart;
    internal static byte[] Pack(Settler me, Arm inHand, Marks marks = Marks.None, Chest? cart = null, Point at = default, Holding? open = null)
    {
        var w = new NetDataWriter(); w.Put((byte)Tells.Bag); w.Put(me.Coins); w.Put(me.Weight); w.Put(me.Limit); w.Put(me.OnFoot); w.Put(me.Has(Stuff.Block)); w.Put(me.ArmourLeft); w.Put(me.Arrows); w.Put(me.Keys.Count); w.Put(me.Papers.Count); w.Put(me.Doses); w.Put((int)Math.Round(me.Condition(Gear.Clothes)));
        w.Put((byte)me.On); w.Put(me.Hitched || me.HorseWith); w.Put(me.HasHood); w.Put(me.Hooded); w.Put(me.TorchLit); w.Put(me.ByLantern); w.Put(me.Health < 100 || me.Bleeds); w.Put((byte)me.Armour); w.Put((byte)inHand); w.Put((byte)marks);
        for (int i = 0; i < Callings.Wares; i++) w.Put((ushort)Math.Min(ushort.MaxValue, me.Has((Ware)i)));
        var arms = me.Bears.ToArray(); w.Put((byte)arms.Length); foreach (var a in arms) { w.Put((byte)a); w.Put((byte)Math.Clamp(Upkeep.Of(a) is { } g ? me.Condition(g) : 100, 0, 100)); }
        var packed = me.Packed.Weapons.ToArray(); w.Put((byte)packed.Length); foreach (var (a, c) in packed) { w.Put((byte)a); w.Put((byte)c); } var suits = me.Packed.Armours.ToArray(); w.Put((byte)suits.Length); foreach (var (a, left) in suits) { w.Put((byte)a); w.Put((byte)left); }
        bool by = cart != null && Map.Distance(cart.At, at) < Chest.Near; var state = !me.HasCart ? CartIs.None : me.ByHand ? CartIs.ByHand : me.ByHorse ? CartIs.ByHorse : me.Hitched ? CartIs.ByOx : cart != null && !by ? CartIs.Away : CartIs.Here; w.Put((byte)state); w.Put(me.HasHorse);
        if (state == CartIs.Away) { w.Put((float)cart!.At.X); w.Put((float)cart.At.Y); } if (state == CartIs.Here) { w.Put(cart?.Blocks ?? 0); for (int i = 0; i < Callings.Wares; i++) w.Put((ushort)Math.Min(ushort.MaxValue, cart?.Has((Ware)i) ?? 0)); }
        if (state is CartIs.ByHand or CartIs.ByOx or CartIs.ByHorse) foreach (int n in me.OnBody()) w.Put((ushort)Math.Min(ushort.MaxValue, n));
        w.Put(open != null); open?.Pack(w);
        return w.CopyData();
    }
    internal static Belongings Unpack(NetDataReader from)
    {
        var b = new Belongings { Coins = from.GetLong(), Weight = from.GetInt(), Limit = from.GetInt(), OnFoot = from.GetInt(), Blocks = from.GetInt(), ArmourLeft = from.GetInt(), Arrows = from.GetInt(), Keys = from.GetInt(), Papers = from.GetInt(), Doses = from.GetInt(), Clothes = from.GetInt(), On = (Slings)from.GetByte(), Loaded = from.GetBool(), HasHood = from.GetBool(), Hooded = from.GetBool(), Torch = from.GetBool(), Lantern = from.GetBool(), Hurt = from.GetBool(), Armour = (Armour)from.GetByte(), InHand = (Arm)from.GetByte(), Marks = (Marks)from.GetByte() };
        for (int i = 0; i < b.Goods.Length; i++) b.Goods[i] = from.GetUShort(); b.Arms = new (Arm, int)[from.GetByte()]; for (int i = 0; i < b.Arms.Length; i++) b.Arms[i] = ((Arm)from.GetByte(), from.GetByte());
        b.Packed = new (Arm, int)[from.GetByte()]; for (int i = 0; i < b.Packed.Length; i++) b.Packed[i] = ((Arm)from.GetByte(), from.GetByte()); b.Suits = new (Armour, int)[from.GetByte()]; for (int i = 0; i < b.Suits.Length; i++) b.Suits[i] = ((Armour)from.GetByte(), from.GetByte());
        b.Cart = (CartIs)from.GetByte(); b.HasHorse = from.GetBool(); if (b.Cart == CartIs.Away) b.CartAt = new(from.GetFloat(), from.GetFloat()); if (b.Cart == CartIs.Here) { b.CartBlocks = from.GetInt(); for (int i = 0; i < b.OnCart.Length; i++) b.OnCart[i] = from.GetUShort(); }
        // With the cart along, all of it is theirs to use, and what their body does not carry is on the cart.
        if (b.Hauls) { b.CartBlocks = b.Blocks; b.Blocks = 0; for (int i = 0; i < b.Goods.Length; i++) { int keep = from.GetUShort(); b.OnCart[i] = b.Goods[i] - keep; b.Goods[i] = keep; } b.Weight = Math.Max(0, (int)Math.Ceiling(b.Weight - (double)b.CartWeighs)); b.Limit = b.OnFoot + (b.On.HasFlag(Slings.Saddlebags) ? Settler.InTheBags : 0); b.Loaded = b.HasHorse; }
        if (from.GetBool()) b.Open = Holding.Unpack(from); return b;
    }
}

sealed partial class Dealings
{
    /// <summary>For tests that hand somebody a cartload: nobody is held to what a body carries.</summary>
    public static bool CarryAnything;

    /// <summary>Their own cart, if it stands within reach.</summary>
    // A cart from a land kept before carts stood anywhere is stood here the first time it is wanted.
    Chest? MyCart()
    {
        if (Me.HasCart && !Me.Hitched && _realm.CartOf(Me) == null) _realm.StandCart(Me, At, 0);
        return _realm.CartOf(Me) is { } c && Map.Distance(c.At, At) < Chest.Near ? c : null;
    }
    /// <summary>What they have open before them: the chest of the page they are on, if its lid comes up for them, or a household's.</summary>
    internal Holding? InOpen()
    {
        if (Lid() is { } c)
            return new(c.Id, c.Kind, (byte)(c.Keeper == Me ? 0 : Shares(c) ? 1 : 2), (int)c.Room, (int)Math.Ceiling(c.Weight), c.Coins, Enumerable.Range(0, Callings.Wares).Select(w => c.Has((Ware)w)).ToArray(), c.Kept.Take(200).ToArray(), c.Armours.Take(200).ToArray());
        if (Household() is not (>= 0 and var family)) return Bin(); var f = _realm.Families[family];
        return new(-1 - family, Vessel.Chest, 2, 0, 0, 0, Enumerable.Range(0, Callings.Wares).Select(w => Callings.Service((Ware)w) ? 0 : (int)f.Stock[w]).ToArray(), Array.Empty<(Arm, int)>(), Array.Empty<(Armour, int)>());
    }
    Chest? Lid() => _page.StartsWith("chest:") && AtHand() is { } c && _page == "chest:" + c.Id && _realm.Opens(Me, c, c.Keeper == Me || Shares(c)) ? c : null;
    int Household() => _page.StartsWith("store:") && int.TryParse(_page[6..], out int f) && _frames.StoreAt(At, RealmFrames.StoreReach + 1) == f ? f : -1;
    /// <summary>Takes something out of what stands open. If it is somebody else's that is theft, for whoever sees it.</summary>
    string Lift(Ware? w, Arm arm, long count, Armour suit = Armour.None)
    {
        const string no = "You cannot carry any more.";
        if (Household() is >= 0 and var family)
        {
            if (w == null || count <= 0) return ""; var deed = _frames.StealFrom(Me, family, (int)count, At, Part, Now, Watched.Count > 0 ? Stir.Loud : Stirs, Low, w); if (deed is { Done: true, Seen: 0 }) _realm.Did(Me, "stole"); return Said(deed);
        }
        if (BinOut(w, arm, count, suit) is { } binned) return binned;
        if (Lid() is not { } c) return "That has changed.";
        if (c.Keeper == Me || Shares(c)) return w is { } ware ? _realm.TakeOut(c, Me, ware, (int)count) is > 0 and var n ? $"{Large(Realm.Counted(n, ware))}." : no : arm != Arm.None ? _realm.Unstow(c, Me, arm) ? "You take it up again." : "There is no room for it on you or in your bags." : suit != Armour.None ? _realm.TakeSuit(c, Me, suit) ? $"You take up {Realm.Named(suit)}." : "There is no room for it on you or in your bags." : _realm.MoveCoins(c, Me, -count) is < 0 and var out0 ? $"{-out0:N0} coins out of it." : no;
        if (_realm.Child(Me) || _realm.Child(c.Keeper)) return _realm.Child(Me) ? "You are too young for that." : "It is a child's. Nobody robs a child.";
        var (what, value) = _realm.Pilfer(Me, c, w, arm, count, suit); return what == "" ? no : $"You take {what}. {_realm.Wronged(CrimeKind.Theft, Me, c.Keeper, At, value, Saw()).Say}".TrimEnd();
    }
    static bool Gear(int n) => n is > 0 and < Bags.Kinds && (Bags.ArmOf((Ware)n) is not Arm.None and var a && Enum.IsDefined(a) || Bags.ArmourOf((Ware)n) is not Armour.None and var s && Enum.IsDefined(s));
    /// <summary>What they do at their bag, wherever they stand. False if it was something else.</summary>
    bool BagDo(string what)
    {
        if (!what.StartsWith("bag:")) return false; var w = what.Split(':'); int N(int i) => i < w.Length && int.TryParse(w[i], out int n) ? n : -1; if (_busy == Busy.Lie || Bound) return true;
        switch (w[1])
        {
            case "lay" when N(2) is >= 0 and < Callings.Wares:
                int off0 = N(3); if (N(4) == 1 && !Me.Hitched) off0 = MyCart() is { } from ? _realm.TakeOut(from, Me, (Ware)N(2), off0) : 0;      // off a cart that stands here, as much as they can lift
                if ((N(4) == 1 && Me.Hitched ? _realm.LayDownOffTheCart(Me, At, (Ware)N(2), off0) : _realm.LayDown(Me, At, (Ware)N(2), off0)) is > 0 and var n) _word = $"You lay down {Realm.Counted(n, (Ware)N(2))}."; break;
            case "layarm" when Enum.IsDefined((Arm)N(2)): if (_realm.LayDown(Me, At, (Arm)N(2))) _word = $"You lay down {Combat.Of((Arm)N(2)).Name}."; break;
            case "cart" when w.Length > 2 && w[2] is "shafts" or "hitch" or "hitchhorse" or "unhitch": _word = LandDo(w[2], _ => -1, At) ?? ""; break;
            case "load" when N(2) is >= 0 and < Callings.Wares && Me.Hitched: _word = _realm.Stow(Me, (Ware)N(2), Math.Max(0, N(3))) is > 0 and var up ? $"{Large(Realm.Counted(up, (Ware)N(2)))} on the cart." : "The cart will not take any more."; break;
            case "unload" when N(2) is >= 0 and < Callings.Wares && Me.Hitched: _word = _realm.Stow(Me, (Ware)N(2), -Math.Max(0, N(3))) is > 0 and var down ? $"{Large(Realm.Counted(down, (Ware)N(2)))} off the cart." : "You cannot carry any more."; break;
            case "load" when N(2) is >= 0 and < Callings.Wares && MyCart() is { } c: _word = _realm.PutIn(c, Me, (Ware)N(2), N(3)) is > 0 and var put ? $"{Large(Realm.Counted(put, (Ware)N(2)))} on the cart." : "The cart will not take any more."; break;
            case "unload" when N(2) is >= 0 and < Callings.Wares && MyCart() is { } c: _word = _realm.TakeOut(c, Me, (Ware)N(2), N(3)) is > 0 and var off ? $"{Large(Realm.Counted(off, (Ware)N(2)))} off the cart." : "You cannot carry any more."; break;
            case "blocks" when MyCart() is { } c: _realm.MoveBlocks(c, Me, N(2) == 1 ? 10_000 : -10_000); break;
            case "in" when N(2) is >= 0 and < Callings.Wares && BinIn((Ware)N(2), Math.Max(0, N(3))): break;
            case "in" when N(2) is >= 0 and < Callings.Wares && Lid() is { } into: _word = _realm.PutIn(into, Me, (Ware)N(2), N(3)) is > 0 and var laid ? $"{Large(Realm.Counted(laid, (Ware)N(2)))} into the {into.Name}." : into.Takes((Ware)N(2)) ? "It will not hold any more." : "It takes food and drink only."; break;
            // Weapons and armour go by their number among all that lies in bags. The last word says whether it comes off the body or out of a bag.
            case "ingear" when Gear(N(2)) && Lid() is { } into: _word = _realm.StowGear(into, Me, (Ware)N(2), N(3) == 1) ? $"You lay it in the {into.Name}." : into.Shuts ? "It will not hold any more." : Bags.Of(into.Kind) != Slings.None ? "It does not fit in there." : "It does not shut. Weapons and armour go in a chest or a trunk."; break;
            case "pack" when Gear(N(2)): _word = _realm.Pack(Me, (Ware)N(2)) ? "" : Bags.Shape((Ware)N(2)).Of == 0 ? "It is too long for any bag." : "There is no room for it in your bags."; break;
            case "unpack" when Gear(N(2)): _word = _realm.Unpack(Me, (Ware)N(2), Enum.IsDefined((Arm)N(3)) ? (Arm)N(3) : Arm.None) ? Bags.ArmourOf((Ware)N(2)) is not Armour.None and var on ? $"You put on {Realm.Named(on)}." : "" : Me.Owns(Bags.ArmOf((Ware)N(2))) && Bags.ArmOf((Ware)N(2)) != Arm.None ? "You bear one like it already." : "What you have there would not go in your bags."; break;
            case "laygear" when Gear(N(2)): if (_realm.LayPacked(Me, At, (Ware)N(2))) _word = "You lay it down."; break;
            case "outsuit" when Enum.IsDefined((Armour)N(2)) && N(2) > 0: _word = Lift(null, Arm.None, 1, (Armour)N(2)); break;
            case "incoins" when TaxOpen() is { }: _word = "Only what is gathered in tax goes in it."; break;
            case "incoins" when LooseStall() is { } till: _realm.MoveCoins(till, Math.Max(0, N(2))); break;
            case "incoins" when Lid() is { } into: _word = _realm.MoveCoins(into, Me, Math.Max(0, N(2))) is > 0 and var moved ? $"{moved:N0} coins into the {into.Name}." : into.Shuts ? "There is nothing to move." : "It does not shut. Coins go in a chest or a trunk."; break;
            case "out" when N(2) is >= 0 and < Callings.Wares: _word = Lift((Ware)N(2), Arm.None, N(3)); break;
            case "outarm" when Enum.IsDefined((Arm)N(2)) && N(2) > 0: _word = Lift(null, (Arm)N(2), 1); break;
            case "outcoins": _word = Lift(null, Arm.None, Math.Max(0, N(2))); break;
            case "doff": if (Me.Armour != Armour.None) _word = _realm.Doff(Me, At); break;
            case "eat" when N(2) is >= 0 and < Callings.Wares: _word = _realm.Eat(Me, (Ware)N(2)); break;
            case "share" when N(2) is >= 0 and < Callings.Wares: _word = Share((Ware)N(2)); break;
            case "hood": _word = _realm.Hood(Me, !Me.Hooded).Say; break;
            case "makehood": _word = _realm.MakeHood(Me).Say; break;
            case "coat": _word = _realm.ChangeClothes(Me).Say; break;
            case "bind": _word = _realm.Bind(Me) ? "You bind the wound with herbs." : "There is nothing to bind, or nothing to bind it with."; break;
            case "sew" when Bags.Each.Contains((Slings)N(2)): _word = _realm.Sew(Me, (Slings)N(2)) ? N(2) == (int)Slings.Saddlebags ? "You sew saddlebags, and your horse has them on." : $"You sew a {Bags.Named((Slings)N(2))}, and put it on." : $"That takes {Realm.Counted(Bags.Leather((Slings)N(2)), Ware.Leather)}."; break;
            case "off" when Bags.Each.Contains((Slings)N(2)):
                var held = new int[Bags.Kinds]; foreach (string s in w.Length > 3 ? w[3].Split('.') : []) if (s.Split('x') is [var ware, var many] && int.TryParse(ware, out int k) && k >= 0 && k < held.Length && int.TryParse(many, out int c0)) held[k] = c0;
                // A step before them, unless a wall is in the way.
                var spot = new Point(At.X + 0.7 * Math.Cos(Facing), At.Y + 0.7 * Math.Sin(Facing)); if (Yards.Between(At, spot, 0, true)) spot = At;
                _word = _realm.TakeOff(Me, spot, (Slings)N(2), w.Length > 3 ? held : null) ?? $"You take off your {Bags.Named((Slings)N(2))} and lay {(N(2) == (int)Slings.Saddlebags ? "them" : "it")} down. F by it opens it."; break;
        }
        return true;
    }
}
