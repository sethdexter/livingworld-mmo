namespace LivingWorld.Sim;

/// <summary>The things that hold goods. A chest and a trunk shut, so they take coins, weapons and a lock; a barrel is for food and drink.</summary>
public enum Vessel : byte { Chest, Barrel, Crate, Sack, Cupboard, Trunk, Basket, Shelf, Cart, Pouch, Satchel, Pack, Saddlebags }

/// <summary>What one kind of them is: its name, the piece it is drawn as, what it is made of, how many kilograms it holds, and whether it shuts.</summary>
public readonly record struct Holder(string Name, string Piece, int Planks, int Cloth, double Holds, bool Shuts)
{
    public static readonly Holder[] All =
    {
        new("chest", "chest_ironbound", 4, 0, 150, true), new("barrel", "barrel", 2, 0, 120, false), new("crate", "crate", 2, 0, 100, false), new("sack", "sack", 0, 1, 40, false),
        new("cupboard", "cupboard", 3, 0, 80, false), new("trunk", "trunk_travel", 3, 0, 60, true), new("basket", "pack_basket", 0, 0, 20, false), new("shelf", "cloth_shelf", 2, 0, 30, false),
        new("cart", "", Realm.PlanksForACart, 0, Settler.OnTheCart, false),      // not made here but as a cart, and drawn as a vehicle: RealmCarts.cs
        new("pouch", "", 0, 0, Bags.OnFoot, false), new("satchel", "", 0, 0, Bags.OnFoot, false), new("back pack", "", 0, 0, Bags.OnFoot, false), new("saddlebags", "", 0, 0, Settler.InTheBags, false),      // somebody's bags, laid down: RealmBags.cs
    };
    /// <summary>How many kinds are made on a floor of one's own: all but the cart and the bags, which are the last.</summary>
    public static int Made => (int)Vessel.Cart;
    public static Holder Of(Vessel kind) => All[(int)kind];
    /// <summary>The kind a piece of the building kit stands for, if it holds anything.</summary>
    public static Vessel? Called(string piece) { for (int i = 0; i < All.Length; i++) if (All[i].Piece == piece) return (Vessel)i; return null; }
    /// <summary>What making one takes, in words.</summary>
    public string Costs => (Planks > 0 ? $"{Planks} planks and a tool" : Cloth > 0 ? $"{Cloth} cloth" : "nothing but the time");
}

/// <summary>
/// A chest somebody played has made and set down on ground they have built on. What is in it is not on them, so it does not fall with them.
/// It is planks and a place, no more: food in it goes off as in any larder, and whoever wants what is in it badly enough weighs the walls
/// round it, the lock on it and who would see against that want.
/// </summary>
public sealed partial class Chest
{
    public required int Id { get; init; } public required Settler Keeper { get; set; } public required Point At { get; init; }
    /// <summary>How it was turned when it was put up, in the degrees of the building kit.</summary>
    public int Turn { get; init; }
    /// <summary>The day after which it was last gone through while its keeper was away, plus one.</summary>
    public int RifledOn;
    /// <summary>What it is: a chest unless it was made as something else. Its name, how much it holds, and whether a ware goes in it.</summary>
    public Vessel Kind { get; init; }
    public string Name => Holder.Of(Kind).Name; public double Room => Holder.Of(Kind).Holds; public bool Shuts => Holder.Of(Kind).Shuts;
    /// <summary>How many times longer food keeps in it than in a pack: longest in a barrel, least on an open shelf or in a basket.</summary>
    public double Keeps => Kind == Vessel.Barrel ? 6 : Kind is Vessel.Basket or Vessel.Shelf or Vessel.Cart ? 1.5 : Kind > Vessel.Cart ? 1 : 3;
    public bool Takes(Ware w) => Takes(Kind, w); public static bool Takes(Vessel kind, Ware w) => kind != Vessel.Barrel || (int)w <= (int)Ware.Cheese || w == Ware.Ale;
    /// <summary>Whoever else last forced its lock, and what making that good costs, until it is told as a wrong (<see cref="Realm.BrokeIn"/>).</summary>
    public Settler? HarmedBy { get; internal set; } public long Harm { get; internal set; }
    internal readonly Family Books = new() { Id = -1 };
    internal readonly List<(Arm Arm, float Condition, int Mends)> Arms = new();
    List<Mark>? _marks; internal List<Mark> Marks => _marks ??= new();
    /// <summary>A smith has put a hasp and lock on it. A lock is broken with a tool and time, not with bare hands.</summary>
    public bool Locked { get; internal set; }
    /// <summary>The number of the key its lock opens to, or 0 for a lock from before there were keys.</summary>
    public int Key { get; internal set; }
    List<int>? _keys; /// <summary>Keys laid in it.</summary>
    public List<int> Keys => _keys ??= new();
    List<Paper>? _papers; /// <summary>Papers laid in it.</summary>
    public List<Paper> Papers => _papers ??= new();
    /// <summary>Its keeper lets their friends use it as their own. Who is a friend is for whoever runs the land to say.</summary>
    public bool Shared { get; internal set; }
    List<Money>? _lots; internal List<Money> Lots => _lots ??= new();
    public long Coins => Books.Coins; public int Has(Ware w) => (int)(Books.Stock[(int)w] + 1e-3f);
    public IEnumerable<Arm> Stowed => Arms.Select(a => a.Arm); public IEnumerable<(Arm Arm, int Condition)> Kept => Arms.Select(a => (a.Arm, (int)Math.Clamp(a.Condition, 0, 100)));
    public double Weight { get { double sum = Blocks * Labour.Weight[(int)Stuff.Block] + Arms.Count * Callings.Weighs[(int)Ware.Iron] + Suits.Sum(s => Bags.GearWeighs(Bags.As(s.Armour))); for (int w = 0; w < Callings.Wares; w++) sum += Books.Stock[w] * Callings.Weighs[w]; return sum; } }
    /// <summary>What happened to it lately, in words for its keeper.</summary>
    public string Word { get; internal set; } = ""; internal int WordOn = -1;
    /// <summary>
    /// The household that has taken the ground it stands on into use since its keeper had nothing built there any more, and the day they
    /// found it in their way, or -1. They wait as long as a village waits for its rent (<see cref="Realm.DaysToClear"/>).
    /// </summary>
    public int InWayOf { get; internal set; } = -1; public int InWaySince { get; internal set; } = -1;
    /// <summary>Who was caught at it, and on what day. They keep off it for a while.</summary>
    internal readonly Dictionary<int, int> CaughtAt = new();
    /// <summary>How much it holds, in kilograms, and how near somebody must stand to reach into it.</summary>
    public const double Holds = 150, Near = 3;
}

public sealed partial class Realm
{
    readonly List<Chest> _chests = new(); public IReadOnlyList<Chest> Chests => _chests; int _chestIds;
    /// <summary>What a chest takes to make: planks, a tool to work them with, and a part of the day. And how many days they take to notice a lock is on it.</summary>
    public const int PlanksForAChest = 4; public const double ChestTakes = 0.25, LockTakes = 0.25;
    /// <summary>How many chests have been broken into or emptied by people of the land, by trolls, and for what was owed.</summary>
    public int ChestsRifled, ChestsSmashed, ChestsDistrained, ChestsCleared;

    public Chest? ChestAt(Point at, double within = Chest.Near) => _chests.Where(c => Map.Distance(c.At, at) < within).OrderBy(c => Map.Distance(c.At, at)).FirstOrDefault();
    /// <summary>Their own chest, if they stand at it.</summary>
    public Chest? ChestOf(Settler who, Point at, Vessel? kind = null) => _chests.Where(c => c.Keeper == who && (kind == null || c.Kind == kind) && Map.Distance(c.At, at) < Chest.Near).OrderBy(c => Map.Distance(c.At, at)).FirstOrDefault();
    Point? OwnSquare(Settler who, Point at)
    {
        if (SteadOf(who) is { } st) foreach (var c in st.Cells) if (Math.Abs(c.X - at.X) <= 1 && Math.Abs(c.Y - at.Y) <= 1) return c;
        // An inn they have bought and run themselves is a floor of their own too.
        if (InnAt(at) is { Owner: < 0 } inn && inn.Landlord == who && Map.Distance(inn.Place.At, at) < 5) return new Point(Math.Round(at.X), Math.Round(at.Y));
        return null;
    }

    /// <summary>Why a thing of a home may not stand on that very spot: before a door on either side of it, or, if somebody has aimed and turned it, in a wall or in something else.</summary>
    string? InDoorway(Settler who, Point at, string piece, int? turn)
    {
        if (SteadOf(who) is { } st) foreach (var d in st.Doors)
            if (Lots.InWay(piece, turn ?? 0, (float)(at.X - d.Middle.X), (float)(d.Middle.Y - at.Y), "wall_timber_door", d.A.X == d.B.X ? 0 : 90)) return "That would stand in a doorway. The way in is kept clear.";
        if (turn is not { } t) return null; var aim = new Aim(Lots.PartOf(piece)!, null, (float)at.X, 0, (float)-at.Y, t); return SteadOf(who)?.Building?.Refusal(aim) ?? InTheWay(aim);
    }

    /// <summary>What of the things of anybody's home stands where a piece is to go.</summary>
    public string? InTheWay(Aim aim)
    {
        if (aim.Floor != 0 || aim.Part.Role is not (Role.Thing or Role.Wall) && aim.Part.Piece != "fireplace_stone") return null; bool wall = aim.Part.Role == Role.Wall;
        string? At(Point at, string piece, int turn) => Map.Distance(at, new(aim.X, -aim.Z)) > 6 || wall && piece == "fireplace_stone" ? null : Lots.Obstacle(piece, turn, (float)at.X - aim.X, (float)-at.Y - aim.Z, aim.Part.Piece, aim.Turn, false);
        foreach (var c in _chests) if (c.Kind < Vessel.Cart && At(c.At, Holder.Of(c.Kind).Piece, c.Turn) is { } chest) return chest;
        foreach (var b in _berths) if (At(b.At, "bed", b.Turn) is { } bed) return bed;
        foreach (var b in _bars) if (At(b.At, "bar_counter", b.Turn) is { } bar) return bar;
        foreach (var h in _hearths) if (At(h.At, "fireplace_stone", h.Turn) is { } hearth) return hearth;
        return null;
    }

    /// <summary>Why they cannot make a chest where they stand, in words for them, or null if they can.</summary>
    public string? WhyNoChest(Settler who, Point at, Vessel kind = Vessel.Chest, bool brought = false, int? turn = null)
    {
        if (!_settlers.Contains(who) || kind >= Vessel.Cart) return ""; var h = Holder.Of(kind); string a = $"A {h.Name}";
        if (OwnSquare(who, at) is not { } on) return $"{a} wants a floor of your own under it. Build something here first (B).";
        if (InDoorway(who, kind == Vessel.Chest && turn == null ? on : at, h.Piece, turn) is { } why) return why;
        // A chest has a square to itself. The smaller things stand wherever there is room for them, several to a square.
        if (turn != null) { } else if (kind == Vessel.Chest ? _chests.Exists(c => Map.Distance(c.At, on) < 1.5) : _chests.Exists(c => Map.Distance(c.At, at) < Apart)) return (kind == Vessel.Chest ? "A chest stands" : "Something stands") + " here already.";
        if (turn == null && kind == Vessel.Chest && Furnished(on)) return "Something stands here already.";
        if (!brought && h.Planks > 0 && !who.HasTool(Ware.Hammer)) return "You need a hammer to make one.";
        if (!brought && who.Has(Ware.Plank) < h.Planks) return $"{a} takes {h.Planks} planks.";
        if (!brought && who.Has(Ware.Cloth) < h.Cloth) return $"{a} takes {h.Cloth} cloth.";
        if (who.DayLeft(Day) < ChestTakes - 0.01) return "There is not enough of the day left to make one.";
        return null;
    }
    /// <summary>How near each other two things that hold goods may stand.</summary>
    const double Apart = 0.8;
    /// <summary>Makes a chest of their planks, with their tool, on the square of their own they stand on: or another thing that holds goods, where they stand on it.</summary>
    public Chest? MakeChest(Settler who, Point at, Vessel kind = Vessel.Chest, bool brought = false, int? turn = null)
    {
        var h = Holder.Of(kind);
        if (WhyNoChest(who, at, kind, brought, turn) != null || OwnSquare(who, at) is not { } on || Strength(who, ChestTakes) <= 0 || !brought && (!who.Spend(Ware.Plank, h.Planks) || !who.Spend(Ware.Cloth, h.Cloth))) return null;
        if (!brought && h.Planks > 0) Blunts(who, 0.1, Ware.Hammer); var c = new Chest { Id = _chestIds++, Keeper = who, At = kind == Vessel.Chest && turn == null ? on : at, Turn = turn ?? 0, Kind = kind }; _chests.Add(c); who.Touch(); return c;
    }
    /// <summary>Takes an empty chest apart again. One plank is lost to the sawing.</summary>
    public bool BreakUp(Settler who, Point at, Vessel? kind = null)
    {
        if (ChestOf(who, at, kind) is not { } c || c.Kind > Vessel.Cart || c.Coins > 0 || c.Arms.Count > 0 || c.Suits.Count > 0 || c.Papers.Count > 0 || c.Blocks > 0 || Enum.GetValues<Ware>().Any(w => c.Has(w) > 0)) return false; var h = Holder.Of(c.Kind);
        if (c.Kind == Vessel.Cart) who.HasCart = false; _chests.Remove(c); Give(who, at, Ware.Plank, Math.Max(0, h.Planks - 1)); Give(who, at, Ware.Cloth, h.Cloth); who.Touch(); return true;
    }

    /// <summary>Puts wares from the pack into their chest, as many as it will hold. Returns how many.</summary>
    public int PutIn(Settler who, Point at, Ware w, int count) => PutIn(ChestOf(who, at), who, w, count);
    /// <summary>The same with a chest they are known to stand at: their own, or one that is shared with them.</summary>
    public int PutIn(Chest? c, Settler who, Ware w, int count)
    {
        if (!Uses(who, c) || Callings.Service(w) || w == Ware.Beast || !c.Takes(w)) return 0;
        double each = Callings.Weighs[(int)w]; int room = each <= 0 ? count : (int)Math.Floor((c.Room - c.Weight) / each + 1e-6), n = Math.Min(Math.Min(count, who.Has(w)), room);
        while (n > 0 && !c.RoomFor(w, n)) n--;
        if (n <= 0 || !who.Spend(w, n)) return 0; c.Books.Stock[(int)w] += n; who.Touch(); return n;
    }
    /// <summary>Takes wares out of their chest, as many as they can carry. Returns how many.</summary>
    public int TakeOut(Settler who, Point at, Ware w, int count) => TakeOut(ChestOf(who, at), who, w, count);
    public int TakeOut(Chest? c, Settler who, Ware w, int count)
    {
        if (!Uses(who, c) || count <= 0) return 0; int n = who.Take(w, Math.Min(count, c.Has(w))); c.Books.Stock[(int)w] = Math.Max(0, c.Books.Stock[(int)w] - n); if (n > 0) { who.Touch(); Took(who, c, $"{n} {Named(w)}"); } return n;
    }
    /// <summary>Coins into their chest, or out of it if the number is below nought. Returns how many moved.</summary>
    public long MoveCoins(Settler who, Point at, long coins) => MoveCoins(ChestOf(who, at), who, coins);
    public long MoveCoins(Chest? c, Settler who, long coins)
    {
        if (!Uses(who, c) || coins > 0 && !c.Shuts) return 0; SortPurse(who, c.At); long n = coins > 0 ? Math.Min(coins, who.Coins) : -Math.Min(-coins, c.Coins); if (n == 0) return 0; if (n > 0) foreach (var l in who.Unpocket(n)) Pile(c.Lots, l); else who.Pocket(LotsOf(c, -n)); c.Books.Coins += n; who.Touch(); if (n < 0) Took(who, c, $"{-n:N0} coins"); return n;
    }
    /// <summary>Lays a weapon of theirs in the chest.</summary>
    public bool Stow(Settler who, Point at, Arm arm) => Stow(ChestOf(who, at), who, arm);
    public bool Stow(Chest? c, Settler who, Arm arm)
    {
        return arm != Arm.None && StowGear(c, who, Bags.As(arm), true);
    }
    /// <summary>Takes a weapon back out, onto the body or into a bag.</summary>
    public bool Unstow(Settler who, Point at, Arm arm) => Unstow(ChestOf(who, at), who, arm);
    public bool Unstow(Chest? c, Settler who, Arm arm)
    {
        if (!Uses(who, c) || c.Arms.FindIndex(a => a.Arm == arm) is not (>= 0 and var i) || !Gets(who, c.Arms[i], c.Marks)) return false; var a = c.Arms[i]; c.Arms.RemoveAt(i); who.Touch(); Took(who, c, Combat.Of(a.Arm).Name); return true;
    }
    /// <summary>Lets their friends use the chest they stand at, or no longer.</summary>
    public bool Share(Settler who, Point at, bool shared) { if (ChestOf(who, at) is not { } c) return false; c.Shared = shared; who.Touch(); return true; }
    /// <summary>Whether they can lift its lid as things stand: it is theirs or shared with them and they have its key, or nothing shuts it off from them.</summary>
    public bool Opens(Settler who, Chest c, bool theirs) => theirs ? Uses(who, c) : HoldsKey(who, c) && !LockedOut(who, c.Keeper, c.At);
    /// <summary>One thing out of a chest that stands open and is not theirs: so many of a ware, a weapon, or with neither coins. Who saw it is for whoever called this to settle, as with <see cref="Rifle"/>.</summary>
    public (string What, long Value) Pilfer(Settler who, Chest c, Ware? w, Arm arm, long count, Armour suit = Armour.None)
    {
        if (!_settlers.Contains(who) || !Opens(who, c, false) || count <= 0) return ("", 0); var price = Nearest(c.At).Market.Price; string what; long value;
        if (w is { } ware) { int n = who.Take(ware, (int)Math.Min(count, c.Has(ware))); if (n <= 0) return ("", 0); c.Books.Stock[(int)ware] = Math.Max(0, c.Books.Stock[(int)ware] - n); (what, value) = (Counted(n, ware), (long)(n * price[(int)ware])); }
        else if (arm != Arm.None) { if (c.Arms.FindIndex(a => a.Arm == arm) is not (>= 0 and var i) || !Gets(who, c.Arms[i], c.Marks)) return ("", 0); c.Arms.RemoveAt(i); (what, value) = (Combat.Of(arm).Name, (long)price[(int)Ware.Iron]); }
        else if (suit != Armour.None) { if (c.Suits.FindIndex(a => a.Armour == suit) is not (>= 0 and var i) || !Gets(who, c.Suits[i])) return ("", 0); c.Suits.RemoveAt(i); (what, value) = (Named(suit), (long)(3 * price[(int)Ware.Iron])); }
        else { long n = Math.Min(count, c.Coins); if (n <= 0) return ("", 0); who.Pocket(LotsOf(c, n)); c.Books.Coins -= n; (what, value) = ($"{n:N0} coins", n); }
        Tell(c, "Somebody has been through your chest."); who.Touch(); return (what, value);
    }
    static bool Uses(Settler who, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] Chest? c) => c != null && (c.Keeper == who || c.Shared) && (!c.Locked || Opens(who, c.Key, c.Keeper));
    /// <summary>The keeper hears what a friend has had out of it, as long as the list is worth reading.</summary>
    void Took(Settler who, Chest c, string what) { if (c.Keeper != who && (c.WordOn != Day || c.Word.Length < 240)) Tell(c, $"A friend took {what} out of your {c.Name}."); }

    /// <summary>A smith here who would put a lock on the chest they stand at: one they have made, for that and their time.</summary>
    public (int Who, long Price)? LockOffer(Settler who, Point at) => ChestOf(who, at) is { Locked: false, Shuts: true } ? LockFrom(who, at) : null;
    /// <summary>True if any stead has a door: so that lands without one do not go looking.</summary>
    bool _steadDoors => _steads.Exists(st => st.Doors.Count > 0);
    /// <summary>The smith near a spot who would make a lock cheapest, and for what.</summary>
    (int Who, long Price)? LockFrom(Settler who, Point at)
    {
        if (PlaceAt(at, 400) is not { } s || Shuns(s, who)) return null; (int, long)? best = null; var m = s.Market;
        foreach (int i in s.Families)
        {
            var f = Families[i]; if (f.Gone || Shuns(f, who) || f.Stock[(int)Ware.Lock] < 1 && f.Stock[(int)Ware.Iron] < 1 || f.Members.Select(k => Souls[k]).FirstOrDefault(p => p.Calling == Job.Smith && !p.Sick) is not { } smith) continue;
            long price = (long)Math.Ceiling(Math.Max(f.Ask[(int)Ware.Lock], m.Price[(int)Ware.Lock]) + LockTakes * Asks(smith)); if (best == null || price < best.Value.Item2) best = (smith.Id, price);
        }
        return best;
    }
    /// <summary>Has that smith fit the lock. False if nobody will, or the coins are not there.</summary>
    public bool FitLock(Settler who, Point at)
    {
        if (LockOffer(who, at) is not { } o || who.Coins < o.Price || ChestOf(who, at) is not { } c) return false; var f = Families[Souls[o.Who].Family];
        SpendsALock(f); who.Pay(-o.Price); long got = Levy(Places[Places[f.Place].Market.Seat], o.Price); f.Coins += got; f.Took += got; c.Locked = true; c.Key = NewKey(who); Know(who, f.Id); who.Touch(); return true;
    }

    // ---- what stands between it and whoever wants what is in it ----

    /// <summary>How far inside what its keeper has built the chest stands, 0 to 1: how its spot is walled in (<see cref="Walled"/>).</summary>
    public double Within(Chest c) => Walled(c.Keeper, c.At);
    /// <summary>How likely somebody who comes for it by night gets nothing for their trouble: walls round it, and a lock.</summary>
    public double Hard(Chest c) { double hard = Math.Min(0.9, 0.5 * Within(c) + (c.Locked ? ALock : 0)); return LockedIn(c.Keeper, c.At) ? Math.Min(HardAtMost, 1 - (1 - hard) * (1 - ALock)) : hard; }
    /// <summary>What a lock adds to the chance that somebody who comes by night gets nothing: on a chest, and again on the door before it.</summary>
    const double ALock = 0.4;
    /// <summary>True if its keeper was about the place today, as far as the land has been told.</summary>
    /// <summary>True if its keeper is about: seen near it today, or asleep in a bed of their own near it last night.</summary>
    public bool KeeperAbout(Chest c) => Minded(c);
    bool Minded(Chest c) => c.Keeper.Stood is { } p && c.Keeper.StoodOn == Day && Map.Distance(p, c.At) < MindsWithin
        || !c.Keeper.Lodges && c.Keeper.SleptHomeOn >= Day - 1 && _berths.Exists(b => b.Keeper == c.Keeper && Map.Distance(b.At, c.At) < MindsWithin);
    const double MindsWithin = 60, KnownWithin = 80; const int KeepsOff = 30, WordStays = 10;
    /// <summary>How likely somebody at it by night is seen: the guards of the place as for any larder, the longer it takes the likelier, and its keeper if they are there.</summary>
    double SeenAt(Chest c, Settlement s) { double seen = 1 - 0.75 * Math.Pow(0.6, s.Market.Hands[(int)Job.Guard]) * (1 - 0.5 * Hard(c)); return Minded(c) ? Math.Max(seen, 0.85) : seen; }
    /// <summary>A household knows of a chest that stands near their door, or whose keeper they have had dealings with.</summary>
    bool KnowsOf(Family f, Chest c) => c.Keeper.DealingsWith(f.Id) > 0 || Map.Distance(HomeOf(f), c.At) < KnownWithin;
    bool InPlace(Chest c, Settlement s) => Map.Distance(c.At, s.Centre) < s.Streets.Reach + 400;
    void Tell(Chest c, string word) { c.Word = c.WordOn == Day ? $"{c.Word} {word}" : word; c.WordOn = Day; c.Keeper.Touch(); }
    static double FoodIn(Chest c) => Larder(c.Books);

    /// <summary>
    /// Somebody hungry who knows of a chest weighs it: what they need against what stands in the way and who would see, each by their own nature.
    /// A lock keeps out whoever has no tool to break it with. True if they went for it, whatever came of it.
    /// </summary>
    bool Rifles(Family f, Soul p, Settlement s, double eats, double need)
    {
        Chest? best = null; double most = 0;
        foreach (var c in _chests)
        {
            if (Child(c.Keeper) || !InPlace(c, s) || !KnowsOf(f, c) || (c.Locked || _steadDoors && LockedIn(c.Keeper, c.At)) && f.Stock[(int)Ware.Hammer] < 0.05 || c.CaughtAt.TryGetValue(f.Id, out int on) && Day - on < KeepsOff) continue; double has = FoodIn(c) > 0.5 ? 1 : c.Coins > 0 ? 0.7 : 0; if (has <= 0) continue;
            double pull = need * has * (1 - Hard(c)) - p.Nature.Careful * SeenAt(c, s); if (pull > most) { most = pull; best = c; }
        }
        if (best == null) return false; var x = best; ChestsRifled++; bool seen = _rng.Chance(SeenAt(x, s)), through = !_rng.Chance(Hard(x)); if (seen) x.CaughtAt[f.Id] = Day; string who = $"{p.Name} of the {NameOf(f)} family";
        if (!through) { Tell(x, seen ? $"{who} was seen trying your {x.Name} in the night, and got nothing." : x.Locked ? $"Somebody tried the lock on your {x.Name} in the night. It held." : $"Somebody was about your {x.Name} in the night."); return true; }
        bool broke = x.Locked; if (x.Locked) { x.Locked = false; f.Stock[(int)Ware.Hammer] = Math.Max(0, f.Stock[(int)Ware.Hammer] - 0.05f); }
        if (_steadDoors && LockedIn(x.Keeper, x.At)) { foreach (var d in DoorsBefore(x.Keeper, x.At).Take(1)) Forced(d, "The lock on your door was forced in the night."); f.Stock[(int)Ware.Hammer] = Math.Max(0, f.Stock[(int)Ware.Hammer] - 0.05f); }
        var m = s.Market; string took; double worth;
        if (FoodIn(x) > 0.5)
        {
            int w = 0; for (int k = 1; k <= (int)Ware.Cheese; k++) if (x.Books.Stock[k] * Callings.Feeds[k] > x.Books.Stock[w] * Callings.Feeds[w]) w = k;
            float n = (float)Math.Min(x.Books.Stock[w], Math.Ceiling(eats * 3 / Callings.Feeds[w])); worth = n * m.Price[w]; took = $"{Math.Round(n):0} {Named((Ware)w)}";
            if (seen) { Caught++; long fine = Math.Min(Math.Max(0, f.Coins), (long)worth); f.Coins -= fine; x.Books.Coins += fine; } else { x.Books.Stock[w] -= n; f.Stock[w] += n; }
        }
        else
        {
            long n = Math.Min(x.Coins, (long)Math.Ceiling(eats * m.Plain * 3)); worth = n; took = $"{n:N0} coins"; if (seen) Caught++; else { x.Books.Coins -= n; f.Coins += n; }
        }
        Thefts++; s.Stolen += 0.015 * worth; string lost = broke ? " The lock is broken." : "";
        Tell(x, seen ? $"{who} was caught at your {x.Name} in the night. They are hungry.{lost}" : $"{took} went from your {x.Name} in the night.{lost}");
        return true;
    }

    /// <summary>Raiders who have the run of a place break open what chests they come upon. A lock is nothing to a club; walls only hide it.</summary>
    void Smashes(Clan clan, Settlement s, int day, ref double carried, double carry)
    {
        foreach (var c in _chests)
        {
            if (!InPlace(c, s) || c.Coins == 0 && FoodIn(c) < 0.5 || Own(c.Id, day, 46) >= 1 - 0.6 * Within(c)) continue; double food = 0;
            for (int w = 0; w <= (int)Ware.Cheese; w++) { float n = (float)Math.Min(c.Books.Stock[w], Math.Max(0, carry - carried) / Callings.Feeds[w]); c.Books.Stock[w] -= n; carried += n * Callings.Feeds[w]; food += n; }
            long coins = c.Coins / 2; c.Books.Coins -= coins; clan.Coins += coins; c.Locked = false; ChestsSmashed++;
            if (_steadDoors && SteadOf(c.Keeper) is { } home) foreach (var d in DoorsBefore(c.Keeper, c.At).Take(1)) BreakIn(home, d, "Trolls broke your door in.");
            Tell(c, $"Trolls broke your {c.Name} open.{(coins > 0 ? $" {coins:N0} coins are gone." : "")}{(food >= 1 ? " They carried off the food in it." : coins == 0 ? " They had their arms full already, and left what was in it." : "")}");
        }
    }

    /// <summary>The household that uses the ground a spot lies on: ploughs it as their strip, has their garden on it, or their house. -1 if none does.</summary>
    public int UsesGround(Point at) => GroundOf(at)?.Id ?? -1;
    Family? GroundOf(Point at)
    {
        if (StripAt(at) is { Family: >= 0 } strip && !Families[strip.Family].Gone) return Families[strip.Family];
        foreach (var g in _gardens) if (Map.Distance(g.At, at) < Math.Max(4, Math.Sqrt(g.Size) * 0.75) && Families.Find(x => !x.Gone && x.Garden == g) is { } f) return f;
        foreach (var h in Houses) if (h.Pitch.Covers(at) && Families.Find(x => !x.Gone && x.Home == h) is { } f) return f;
        return null;
    }
    /// <summary>True while something of its keeper's is built under it, or was and has not been cleared away yet.</summary>
    bool OnOwnFloor(Chest c) { if (SteadOf(c.Keeper) is not { } st) return false; bool by(Point p) => Math.Abs(p.X - c.At.X) <= 1 && Math.Abs(p.Y - c.At.Y) <= 1; return st.Cells.Any(by) || st.Down.Any(by); }
    /// <summary>The days a household that has taken the ground under a chest into use will still leave it be. Null where it is in nobody's way.</summary>
    public int? DaysToClear(Chest c) => c.InWayOf >= 0 ? Math.Max(0, RentHolds - (Day - c.InWaySince)) : null;
    /// <summary>
    /// A chest whose keeper has nothing built under it any more stands on ground that is free again. While nobody uses that ground it stands.
    /// A household that takes it under the plough, into their garden or under their house finds it in their way; they leave it be as long as
    /// a village waits for its rent, and then break it up: what is in it is theirs, as what lies about is the finder's.
    /// </summary>
    void ChestsInTheWay()
    {
        foreach (var c in _chests.ToList())
        {
            var f = OnOwnFloor(c) ? null : GroundOf(c.At);
            if (f == null) { if (c.InWayOf >= 0) { c.InWayOf = -1; c.InWaySince = -1; c.Keeper.Touch(); } continue; }
            if (c.InWayOf != f.Id) { c.InWayOf = f.Id; c.InWaySince = Day; c.Keeper.Touch(); continue; }
            if (Day - c.InWaySince < RentHolds) continue;
            long coins = c.Coins; f.Coins += coins; c.Books.Coins = 0; for (int w = 0; w < Callings.Wares; w++) { f.Stock[w] += c.Books.Stock[w]; c.Books.Stock[w] = 0; }
            f.Stock[(int)Ware.Iron] += c.Arms.Count + c.Suits.Count; c.Arms.Clear(); c.Suits.Clear(); c.Marks.Clear(); f.Stock[(int)Ware.Plank] += Math.Max(0, Holder.Of(c.Kind).Planks - 1); if (Bags.Of(c.Kind) is not Slings.None and var bag) f.Stock[(int)Ware.Leather] += Bags.Leather(bag); if (c.Kind == Vessel.Cart) c.Keeper.HasCart = false; _chests.Remove(c); ChestsCleared++;
            c.Keeper.ChestLost = $"The {NameOf(f)} family{(PlaceAt(c.At, 400) is { } s ? $" of {s.Name}" : "")} broke up the {c.Name} you left on ground they use now. What was in it is theirs{(coins > 0 ? $", {coins:N0} coins with it" : "")}."; c.Keeper.ChestLostOn = Day; c.Keeper.Touch();
        }
    }

    /// <summary>Food put away goes off more slowly than food carried about (<see cref="Chest.Keeps"/>). And those the keeper owes do not wait for ever while coin lies in a box on their own ground.</summary>
    void ChestsDay()
    {
        if (_chests.Count == 0) return; ChestsInTheWay();
        foreach (var c in _chests)
        {
            for (int w = 0; w <= (int)Ware.Cheese; w++) c.Books.Stock[w] *= (float)(1 - (1 - Callings.Lasts[w]) / c.Keeps);
            if (c.WordOn >= 0 && Day - c.WordOn > WordStays) { c.Word = ""; c.WordOn = -1; }
            if (c.Coins == 0 || SteadOf(c.Keeper) is not { } st) continue;
            // The village that holds what they built for the ground rent has the chest open before witnesses and counts out its due.
            if (Crowds(c.At) is { } s && Late(st, s, RentHolds))
            {
                long due = Math.Min(c.Coins, (long)st.OwesTo(s.Id)); if (due > 0) { c.Books.Coins -= due; s.Treasury += due; st.Owed[s.Id] -= due; c.Locked = false; ChestsDistrained++; if (LockedIn(c.Keeper, c.At)) foreach (var d in DoorsBefore(c.Keeper, c.At).Take(1)) Forced(d, $"{s.Name} had the lock on your door forced."); Tell(c, $"{s.Name} had your chest opened and counted out {due:N0} for the ground you owe on."); }
            }
            // A household that has told the village they are owed for the way round takes it where it lies, if they dare.
            foreach (var h in st.Ways)
            {
                if (!h.Told || h.Owed < 1 || c.Coins == 0 || !InPlace(c, Places[h.Place])) continue; var f = Families[h.Family]; if (f.Gone || Head(f) is not { } p || (c.Locked || LockedIn(c.Keeper, c.At)) && f.Stock[(int)Ware.Hammer] < 0.05) continue;
                var at = Places[h.Place]; double need = Math.Min(1, h.Owed / (3.0 * Math.Max(1, at.Market.DaysPay)));
                if (need * (1 - Hard(c)) <= 0.5 * p.Nature.Careful * SeenAt(c, at) || !_rng.Chance(0.3) || _rng.Chance(Hard(c))) continue;
                long due = Math.Min(c.Coins, (long)Math.Ceiling(h.Owed)); c.Books.Coins -= due; f.Coins += due; h.Owed = Math.Max(0, h.Owed - due); if (LockedIn(c.Keeper, c.At)) foreach (var d in DoorsBefore(c.Keeper, c.At).Take(1)) Forced(d, "The lock on your door was forced."); if (c.Locked) { c.Locked = false; f.Stock[(int)Ware.Hammer] = Math.Max(0, f.Stock[(int)Ware.Hammer] - 0.05f); } ChestsDistrained++;
                Tell(c, $"The {NameOf(f)} family took {due:N0} out of your chest for the way you have made them walk.");
            }
        }
    }

    /// <summary>What a burglar gets from a keeper who is away: one part in this many, and of coins at least so many.</summary>
    public const int ShareTaken = 5, AtLeastTaken = 10;
    /// <summary>Whether a chest whose keeper is away has been gone through today already. There is no second helping.</summary>
    public bool PickedOver(Chest c) => false;     // no longer held to once a day; kept for the page that asks
    /// <summary>
    /// Somebody played goes through a chest that is not theirs: coins, weapons they have none of, and what they can carry. A lock costs them
    /// a crowbar's edge and a good part of the day. Whether anybody saw, and what follows, is for whoever called this to settle with <see cref="Wronged"/>.
    /// </summary>
    /// <returns>What it was, in words, what it was worth, and whose.</returns>
    public (string What, long Value, Settler? Of) Rifle(Settler who, Point at, bool quiet = false)
    {
        if (!_settlers.Contains(who) || ChestAt(at) is not { } c || c.Keeper == who) return ("", 0, null); if (PickedOver(c)) return ("", 0, c.Keeper);
        // Quietly: the lock is worked open, not broken. It may not give, it leaves scratches and no damage, and the chest's lock stays whole.
        if (quiet)
        {
            // Each lock in the way is its own try and its own quarter of the day: first the door, then the chest.
            bool Tries() => who.HasTool(Ware.Awl) && who.DayLeft(Day) >= LockTakes - 0.01 && Strength(who, LockTakes) > 0 && Picks(who);
            if (LockedOut(who, c.Keeper, c.At)) { if (!Tries()) return ("", 0, c.Keeper); foreach (var d in DoorsBefore(c.Keeper, c.At).OrderBy(d => Map.Distance(d.Middle, who.Stood ?? c.At)).Take(1)) Forced(d, "There are fresh scratches on the lock of your door, and it stood unlocked."); c.Keeper.Touch(); }
            if (!HoldsKey(who, c)) { if (!Tries()) return ("", 0, c.Keeper); c.Locked = false; c.Keeper.Touch(); }
        }
        if (LockedOut(who, c.Keeper, c.At)) { if (!who.HasTool(Ware.Crowbar) || who.DayLeft(Day) < LockTakes - 0.01 || Strength(who, LockTakes) <= 0) return ("", 0, c.Keeper); Blunts(who, 0.3, Ware.Crowbar); foreach (var d in DoorsBefore(c.Keeper, c.At).OrderBy(d => Map.Distance(d.Middle, who.Stood ?? c.At)).Take(1)) { Forced(d, "The lock on your door was forced."); Harms(d, who, LockWorth(c.At)); } c.Keeper.Touch(); }
        if (!HoldsKey(who, c)) { if (!who.HasTool(Ware.Crowbar) || who.DayLeft(Day) < LockTakes - 0.01 || Strength(who, LockTakes) <= 0) return ("", 0, c.Keeper); Blunts(who, 0.3, Ware.Crowbar); c.Locked = false; if (c.HarmedBy != who) { c.HarmedBy = who; c.Harm = 0; } c.Harm += LockWorth(c.At); }
        // From a keeper who is away only a little goes, and only once a day: a share of the coins, one weapon, part of the best ware, no keys.
        bool little = false;     // the owner's choice of 27 Dec 2026: from a keeper who is away a thief takes whatever they can carry, as from anybody
        long coins = little ? Math.Min(c.Coins, Math.Max(AtLeastTaken, c.Coins / ShareTaken)) : c.Coins;
        var got = new List<string>(); long value = coins; var price = Nearest(c.At).Market.Price; int only = -1; if (little) { double top = 0; for (int w = 0; w < Callings.Wares; w++) if (c.Has((Ware)w) * price[w] > top) { top = c.Has((Ware)w) * price[w]; only = w; } }
        if (coins > 0) { got.Add($"{coins:N0} coins"); who.Pocket(LotsOf(c, coins)); c.Books.Coins -= coins; }
        if (!little && c.Keys.Count > 0) { got.Add(c.Keys.Count == 1 ? "a key" : $"{c.Keys.Count} keys"); foreach (int k in c.Keys) who.TakeKey(k); c.Keys.Clear(); }
        if (!little && c.Papers.Count > 0 && who.Papers.Count < PapersAtMost) { int fit = 0; foreach (var p in c.Papers.ToArray()) if (who.Papers.Count < PapersAtMost) { who.TakePaper(p); c.Papers.Remove(p); fit++; } got.Add(fit == 1 ? "a paper" : $"{fit} papers"); }
        foreach (var a in c.Arms.ToArray()) if (Gets(who, a, c.Marks)) { c.Arms.Remove(a); got.Add(Combat.Of(a.Arm).Name); value += (long)price[(int)Ware.Iron]; if (little) break; }
        if (!little) foreach (var a in c.Suits.ToArray()) if (Gets(who, a)) { c.Suits.Remove(a); got.Add(Named(a.Armour)); value += (long)(3 * price[(int)Ware.Iron]); }
        for (int w = 0; w < Callings.Wares; w++) if ((!little || w == only) && c.Has((Ware)w) > 0 && who.Take((Ware)w, little ? Math.Max(1, c.Has((Ware)w) / ShareTaken) : c.Has((Ware)w)) is > 0 and var n) { c.Books.Stock[w] = Math.Max(0, c.Books.Stock[w] - n); got.Add($"{n} {Named((Ware)w)}"); value += (long)(n * price[w]); }
        if (got.Count > 0) { Tell(c, "Somebody has been through your chest."); if (little) c.RifledOn = Day + 1; } who.Touch(); return (string.Join(", ", got), value, c.Keeper);
    }
}
