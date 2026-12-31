namespace LivingWorld.Sim;

public sealed partial class Settler
{
    List<int>? _keys;   // a land kept from before has none: locks fitted then still open to their keeper
    /// <summary>The keys they carry, by the number of the lock each opens.</summary>
    public IReadOnlyList<int> Keys => _keys ??= new();
    public bool HasKey(int key) => key > 0 && Keys.Contains(key);
    internal void TakeKey(int key) { (_keys ??= new()).Add(key); Version++; }
    internal bool DropKey(int key) { bool had = (_keys ??= new()).Remove(key); if (had) Version++; return had; }
}

// A lock is fitted with one key, and the key is a thing: carried, laid in a chest, cut again by a smith, taken off somebody asleep
// or dead. The lock opens to whoever holds it and to nobody else, its keeper included. Whoever has lost theirs breaks their own lock.
public sealed partial class Realm
{
    int _keyIds;
    /// <summary>What a smith takes for a second key, as a share of what the lock cost, and of a bar of iron.</summary>
    public const double AKeyCosts = 0.25;

    int NewKey(Settler whom) { int key = ++_keyIds; whom.TakeKey(key); return key; }
    /// <summary>Whether a lock opens to them. A lock from before there were keys still knows its keeper.</summary>
    static bool Opens(Settler who, int key, Settler keeper) => key > 0 ? who.HasKey(key) : who == keeper;
    public bool HoldsKey(Settler who, Chest c) => !c.Locked || Opens(who, c.Key, c.Keeper);
    public bool HoldsKey(Settler who, Door d) => !d.Locked || d.Broken || KeeperOf(d) is not { } k || Opens(who, d.Key, k);

    /// <summary>What a key is the key to, as whoever carries it would say it.</summary>
    public string KeyTo(Settler who, int key)
    {
        if (_chests.Find(c => c.Locked && c.Key == key) is { } c) return $"{(c.Keeper == who ? "your" : "somebody's")} {c.Name} by {Nearest(c.At).Name}";
        foreach (var st in _steads) if (st.Doors.Find(d => d.Locked && d.Key == key) is { } d) return $"{(st.Keeper == who ? "your" : "somebody's")} door by {Nearest(d.Middle).Name}";
        return "a lock that is no more";
    }

    /// <summary>The lock they stand at and hold a key to, on a chest of theirs or a door: its key's number, or 0.</summary>
    int KeyHere(Settler who, Point at) => ChestOf(who, at) is { Locked: true, Key: > 0 } c && who.HasKey(c.Key) ? c.Key : DoorOf(who, at) is { Locked: true, Broken: false, Key: > 0 } d && who.HasKey(d.Key) ? d.Key : 0;
    /// <summary>A smith near who would cut a second key to the lock they stand at, from the one they carry.</summary>
    public (int Who, long Price)? KeyOffer(Settler who, Point at) => KeyHere(who, at) > 0 && LockFrom(who, at) is { } o ? (o.Who, Math.Max(1, (long)Math.Ceiling(o.Price * AKeyCosts))) : null;
    public bool CutKey(Settler who, Point at)
    {
        if (KeyOffer(who, at) is not { } o || who.Coins < o.Price) return false; var f = Families[Souls[o.Who].Family];
        f.Stock[(int)Ware.Iron] -= (float)AKeyCosts; who.Pay(-o.Price); long got = Levy(Places[Places[f.Place].Market.Seat], o.Price); f.Coins += got; f.Took += got; who.TakeKey(KeyHere(who, at)); Know(who, f.Id); who.Touch(); return true;
    }

    /// <summary>Lays a key they carry in a chest they may use, for whoever else may use it, or takes one out.</summary>
    public bool LayKey(Chest? c, Settler who, int key) { if (!Uses(who, c) || !c.Shuts && c.Kind != Vessel.Basket || !who.DropKey(key)) return false; c.Keys.Add(key); who.Touch(); return true; }
    public bool LiftKey(Chest? c, Settler who, int key) { if (!Uses(who, c) || !c.Keys.Remove(key)) return false; who.TakeKey(key); who.Touch(); return true; }

    /// <summary>Whoever has lost the key breaks the lock of their own chest: a tool's edge and a quarter of the day, as for anybody.</summary>
    public string? WhyNotBreakLock(Settler who, Point at) => ChestOf(who, at) is not { Locked: true } ? "There is no lock of yours here." : !who.HasTool(Ware.Crowbar) ? "You have no crowbar." : who.DayLeft(Day) < LockTakes - 0.01 ? "There is not enough of the day left." : null;
    public bool BreakLock(Settler who, Point at)
    {
        if (WhyNotBreakLock(who, at) != null || Strength(who, LockTakes) <= 0) return false; Blunts(who, 0.3, Ware.Crowbar); ChestOf(who, at)!.Locked = false; who.Touch(); return true;
    }
}
