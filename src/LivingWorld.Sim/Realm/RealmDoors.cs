namespace LivingWorld.Sim;

/// <summary>A door in a wall of what somebody has built: between two squares side by side, as a wall is. Whole, it is a wall to everybody its keeper has not let in.</summary>
public sealed class Door
{
    public required Point A { get; init; } public required Point B { get; init; }
    /// <summary>A lock fitted by a smith. Nobody without a tool of their own gets through it.</summary>
    public bool Locked { get; internal set; }
    /// <summary>Standing open. Until somebody shuts it anybody may walk through, lock or no lock.</summary>
    public bool Open { get; internal set; }
    /// <summary>The number of the key the lock opens to, or 0 for a lock from before there were keys.</summary>
    public int Key { get; internal set; }
    /// <summary>Broken in, and the day it was. Until it is mended the doorway stands open.</summary>
    public bool Broken { get; internal set; } public int BrokenOn { get; internal set; } = -1;
    /// <summary>What happened to it last, in words for its keeper, and the day it did.</summary>
    public string Word { get; internal set; } = ""; public int WordOn { get; internal set; } = -1;
    /// <summary>Whoever else last forced or broke it, and what making that good costs, until it is told as a wrong (<see cref="Realm.BrokeIn"/>).</summary>
    public Settler? HarmedBy { get; internal set; } public long Harm { get; internal set; }
    public Point Middle => new((A.X + B.X) / 2, (A.Y + B.Y) / 2);
}

public sealed partial class Stead
{
    /// <summary>The doors in its walls at ground level, as whoever built has said.</summary>
    public readonly List<Door> Doors = new();
}

// Doors: a doorway with a door in it keeps weather and strangers out as a wall does, takes a lock, and can be broken in.
public sealed partial class Realm
{
    /// <summary>What mending a broken door takes, with a tool and a quarter of the day.</summary>
    public const int PlanksToMendADoor = 1;
    /// <summary>How far a chest behind a locked door is safe at the very best.</summary>
    const double HardAtMost = 0.95;
    public int DoorsBroken { get; private set; }

    /// <summary>
    /// Where doors stand at ground level in what has been built by hand, as <see cref="SetBuilt"/> wants them: pairs of neighbouring squares
    /// with a door piece between them, the middles of both on the map (y north), the western or southern square first. An inside wall's
    /// open doorway is no door.
    /// </summary>
    public static (Point A, Point B)[] DoorsIn(IEnumerable<Lot> lots)
    {
        var doors = new HashSet<(int X, int Y, bool East)>();
        foreach (var lot in lots) foreach (var p in lot.Pieces)
        {
            if (Lots.FloorOf(p) != 0 || !p.Piece.Contains("_door") || p.Piece.StartsWith("partition") || Lots.PartOf(p.Piece) is not { Role: Role.Wall, Fit: LivingWorld.Sim.Fit.Edge }) continue;
            int turn = (p.Turn % 360 + 360) % 360; float x = (lot.X + p.X) / Lots.Cell, y = -(lot.Z + p.Z) / Lots.Cell;
            if (turn % 180 == 0) doors.Add(((int)MathF.Floor(x), (int)MathF.Round(y) - 1, false)); else doors.Add(((int)MathF.Round(x) - 1, (int)MathF.Floor(y), true));
        }
        return doors.OrderBy(s => s).Select(s => (Middle(s.X, s.Y), s.East ? Middle(s.X + 1, s.Y) : Middle(s.X, s.Y + 1))).ToArray();
        static Point Middle(int x, int y) => new(x * Lots.Cell + Lots.Cell / 2, y * Lots.Cell + Lots.Cell / 2);
    }

    /// <summary>
    /// The squares of what has been built by hand that have something over them, as <see cref="SetBuilt"/> wants them: a roof piece at any
    /// height, or a floor upstairs. The middles of the squares on the map (y north).
    /// </summary>
    public static Point[] RoofsIn(IEnumerable<Lot> lots)
    {
        var over = new HashSet<(int X, int Y)>();
        foreach (var lot in lots) foreach (var p in lot.Pieces)
        {
            if (Lots.PartOf(p.Piece) is not { } part || part.Fit == LivingWorld.Sim.Fit.Edge || !(part.Role == Role.Roof || part.Role == Role.Floor && Lots.FloorOf(p) > 0)) continue;
            over.Add(((int)MathF.Floor((lot.X + p.X) / Lots.Cell), (int)MathF.Floor(-(lot.Z + p.Z) / Lots.Cell)));
        }
        return over.OrderBy(s => s).Select(s => new Point(s.X * Lots.Cell + Lots.Cell / 2, s.Y * Lots.Cell + Lots.Cell / 2)).ToArray();
    }

    /// <summary>Takes the doors as the builder now says they stand. A door that is still there keeps its lock and its damage; one that is gone takes them with it. True if anything changed.</summary>
    bool SetDoors(Stead st, List<(Point A, Point B)>? doors)
    {
        static (Point, Point) Key(Point a, Point b) => a.X < b.X || a.X == b.X && a.Y < b.Y ? (a, b) : (b, a);
        var now = (doors ?? new()).Select(e => Key(e.A, e.B)).Distinct().ToList(); if (now.Count == st.Doors.Count && st.Doors.All(d => now.Contains(Key(d.A, d.B)))) return false;
        var kept = st.Doors.Where(d => now.Contains(Key(d.A, d.B))).ToList(); foreach (var (a, b) in now) if (!kept.Exists(d => Key(d.A, d.B) == (a, b))) kept.Add(new Door { A = a, B = b });
        st.Doors.Clear(); st.Doors.AddRange(kept); return true;
    }

    /// <summary>The door of theirs they stand at.</summary>
    public Door? DoorOf(Settler who, Point at) => SteadOf(who)?.Doors.Where(d => Map.Distance(d.Middle, at) < Chest.Near).OrderBy(d => Map.Distance(d.Middle, at)).FirstOrDefault();
    /// <summary>The doors a thief has to get through to a spot on somebody's building: those in the walls of its room, if the room is shut all round. Empty where it stands open anyway.</summary>
    public IReadOnlyList<Door> DoorsBefore(Settler keeper, Point at)
    {
        if (SteadOf(keeper) is not { Said: true } st || st.Doors.Count == 0 || Room(st, at) is not { Open: 0 } room || OpenToTheSky(st, room.Squares) > 0) return Array.Empty<Door>();     // over a wall with no roof behind it, nobody needs the door
        var round = DoorsRound(keeper, at); return round.Any(d => d.Open) ? Array.Empty<Door>() : round;       // one that stands open keeps nobody out
    }
    /// <summary>The doors in the walls of the room a spot lies in, if it is walled all round, roof or none: the ways in and out for whoever goes on their feet.</summary>
    public IReadOnlyList<Door> DoorsRound(Settler keeper, Point at)
    {
        if (SteadOf(keeper) is not { Said: true } st || st.Doors.Count == 0 || Room(st, at) is not { Open: 0 } room) return Array.Empty<Door>();
        return st.Doors.Where(d => !d.Broken && room.Squares.Contains(d.A) != room.Squares.Contains(d.B)).ToList();
    }
    /// <summary>True if every way in to that spot is through a locked door.</summary>
    public bool LockedIn(Settler keeper, Point at) => DoorsBefore(keeper, at) is { Count: > 0 } doors && doors.All(d => d.Locked);

    /// <summary>A smith here who would put a lock on the door they stand at, as on a chest.</summary>
    public (int Who, long Price)? DoorLockOffer(Settler who, Point at) => DoorOf(who, at) is { Locked: false, Broken: false } ? LockFrom(who, at) : null;
    public bool FitDoorLock(Settler who, Point at)
    {
        if (DoorLockOffer(who, at) is not { } o || who.Coins < o.Price || DoorOf(who, at) is not { } d) return false; var f = Families[Souls[o.Who].Family];
        SpendsALock(f); who.Pay(-o.Price); long got = Levy(Places[Places[f.Place].Market.Seat], o.Price); f.Coins += got; f.Took += got; d.Locked = true; d.Key = NewKey(who); Know(who, f.Id); who.Touch(); return true;
    }
    /// <summary>Puts a lock they carry on the door or the chest they stand at, both of them their own.</summary>
    public bool FitOwnLock(Settler who, Point at, bool door)
    {
        var d = door && DoorOf(who, at) is { Locked: false, Broken: false } x ? x : null; var c = !door && ChestOf(who, at) is { Locked: false, Shuts: true } y ? y : null; if (d == null && c == null || !who.Spend(Ware.Lock, 1)) return false;
        if (d != null) { d.Locked = true; d.Key = NewKey(who); } else { c!.Locked = true; c.Key = NewKey(who); } who.Touch(); return true;
    }
    /// <summary>Why they cannot mend the door they stand at, or null if they can.</summary>
    public string? WhyNotMend(Settler who, Point at)
    {
        if (DoorOf(who, at) is not { } d) return "There is no door of yours here."; if (!d.Broken) return "It is whole.";
        if (!who.HasTool(Ware.Hammer)) return "You need a hammer to mend it."; if (who.Has(Ware.Plank) < PlanksToMendADoor) return "Mending it takes a plank.";
        if (who.DayLeft(Day) < ChestTakes - 0.01) return "There is not enough of the day left to mend it."; return null;
    }
    /// <summary>Mends their broken door: a plank, a hammer and a quarter of the day. The lock, if it had one, is gone.</summary>
    public bool MendDoor(Settler who, Point at)
    {
        if (WhyNotMend(who, at) != null || DoorOf(who, at) is not { } d || SteadOf(who) is not { } st || Strength(who, ChestTakes) <= 0 || !who.Spend(Ware.Plank, PlanksToMendADoor)) return false;
        d.Broken = false; HandChanged(st.Cells); who.Touch(); return true;
    }
    /// <summary>Whoever's door stands at a spot, and whose it is.</summary>
    public (Door Door, Settler Keeper)? DoorAt(Point at)
    {
        (Door, Settler)? best = null; double near = Chest.Near;
        foreach (var st in _steads) foreach (var d in st.Doors) if (Map.Distance(d.Middle, at) is var far && far < near) { near = far; best = (d, st.Keeper); }
        return best;
    }
    /// <summary>Breaks in the door they stand at, their own or another's: a crowbar and a quarter of the day, as forcing a lock takes. True if it is broken now.</summary>
    public bool BreakDoor(Settler who, Point at)
    {
        if (!_settlers.Contains(who) || DoorAt(at) is not { Door.Broken: false } x || !who.HasTool(Ware.Crowbar) || who.DayLeft(Day) < LockTakes - 0.01 || Strength(who, LockTakes) <= 0) return false;
        if (x.Keeper != who) Harms(x.Door, who, MendWorth(at) + (x.Door.Locked ? LockWorth(at) : 0));
        Blunts(who, 0.3, Ware.Crowbar); BreakIn(SteadOf(x.Keeper)!, x.Door, x.Keeper == who ? "You broke your door in." : "Somebody broke your door in."); who.Touch(); return true;
    }
    /// <summary>Opens a door that is shut, or shuts one that is open. Whoever calls it has seen to it that they may.</summary>
    public void Swing(Door d) { if (d.Broken) return; d.Open = !d.Open; KeeperOf(d)?.Touch(); }
    /// <summary>Why they cannot force a barred door now, or null if they can.</summary>
    public string? WhyNotForce(Settler who) => !who.HasTool(Ware.Crowbar) ? "You have no crowbar." : who.DayLeft(Day) < LockTakes - 0.01 ? "There is not enough of the day left." : null;
    /// <summary>Forces the door of a household of the land that has barred it: a crowbar and a quarter of the day, as with a lock, and a wrong done to them. Null if it cannot be done.</summary>
    public Deed? ForceIn(Settler who, int family, Point at, List<int> saw)
    {
        if (!_settlers.Contains(who) || family < 0 || family >= Families.Count || WhyNotForce(who) != null || Families[family].Members.FindIndex(i => Souls[i] is { Alive: true } p && p.Grown(Day)) is not (>= 0 and var k) || Strength(who, LockTakes) <= 0) return null;
        Blunts(who, 0.3, Ware.Crowbar); return Wronged(CrimeKind.BreakingIn, who, Families[family].Members[k], MendWorth(at), 0, 0, saw);
    }
    // ---- who a locked door opens to ----

    /// <summary>Whose door it is.</summary>
    public Settler? KeeperOf(Door d) => _steads.Find(st => st.Doors.Contains(d))?.Keeper;
    bool Behind(Settler keeper, Door d, Point at) => DoorsRound(keeper, at).Contains(d);
    /// <summary>
    /// True if the house behind a door is open to whoever comes: there is a bed let or a bar serving in the room it leads to, and somebody
    /// keeps the door (<see cref="DoorKept"/>: the keeper about, or a host hired for it) to let people in.
    /// </summary>
    public bool OpenHouse(Door d)
    {
        if (_hostels.Count == 0 || d.Broken || KeeperOf(d) is not { } k || PlaceAt(d.Middle) is not { } s || _hostels.Find(h => h.Keeper == k && h.Place == s.Id) is not { } house || !DoorKept(house)) return false;
        return _berths.Exists(b => b.Keeper == k && b.Let && Behind(k, d, b.At)) || _bars.Exists(b => b.Keeper == k && b is { Ready: true, Serves: true } && Behind(k, d, b.At));
    }
    /// <summary>
    /// Whether a door opens to somebody who comes to it from outside. One that is not locked, or is broken in, opens to anybody. A locked one
    /// opens to its keeper, to a guest who has paid for a bed behind it tonight, and to whoever comes while the house is open.
    /// </summary>
    public bool OpensTo(Door d, Settler who)
    {
        if (!d.Locked || d.Broken || KeeperOf(d) is not { } k || Opens(who, d.Key, k)) return true;
        return _berths.Exists(b => b.Keeper == k && b.Guest == who && Spoken(b) && Behind(k, d, b.At)) || OpenHouse(d);
    }
    /// <summary>True if every way to that spot is through a locked door that does not open to them: they would have to force one.</summary>
    public bool LockedOut(Settler who, Settler keeper, Point at) => LockedIn(keeper, at) && !DoorsBefore(keeper, at).Any(d => OpensTo(d, who));

    // ---- breaking in as a wrong ----

    /// <summary>What a lock costs to have again where that is: the lock and the smith's part of a day.</summary>
    public long LockWorth(Point at) { var m = Nearest(at).Market; return (long)Math.Ceiling(m.Price[(int)Ware.Lock] + LockTakes * m.DaysPay); }
    /// <summary>What mending a door broken in costs there: the plank and the part of a day.</summary>
    public long MendWorth(Point at) { var m = Nearest(at).Market; return (long)Math.Ceiling(PlanksToMendADoor * m.Price[(int)Ware.Plank] + ChestTakes * m.DaysPay); }
    static void Harms(Door d, Settler who, long cost) { if (d.HarmedBy != who) { d.HarmedBy = who; d.Harm = 0; } d.Harm += cost; }
    /// <summary>What they have broken or forced of other people's near a spot and nobody has yet been told of, by whose it is.</summary>
    public IReadOnlyDictionary<Settler, long> HarmDone(Settler who, Point at)
    {
        var all = new Dictionary<Settler, long>();
        foreach (var st in _steads) foreach (var d in st.Doors) if (d.HarmedBy == who && d.Harm > 0 && Map.Distance(d.Middle, at) < HomeWithin) all[st.Keeper] = all.GetValueOrDefault(st.Keeper) + d.Harm;
        foreach (var c in _chests) if (c.HarmedBy == who && c.Harm > 0 && Map.Distance(c.At, at) < HomeWithin) all[c.Keeper] = all.GetValueOrDefault(c.Keeper) + c.Harm;
        return all;
    }
    /// <summary>
    /// Somebody has broken in a door or forced a lock that is not theirs, near that spot. Call it after <see cref="BreakDoor"/> or a
    /// <see cref="Rifle"/> that went through a lock, with whoever could see: it is a wrong like a theft, worth what the damage costs to
    /// make good, which the keeper gets when the fine is paid. Null if they did no such thing there, or it has been told already.
    /// </summary>
    public Deed? BrokeIn(Settler who, Point at, List<int> saw)
    {
        if (!_settlers.Contains(who)) return null; Deed? last = null;
        foreach (var (keeper, cost) in HarmDone(who, at))
        {
            last = Wronged(CrimeKind.BreakingIn, who, keeper, at, cost, saw);
            foreach (var d in SteadOf(keeper)?.Doors ?? new()) if (d.HarmedBy == who) { d.HarmedBy = null; d.Harm = 0; }
            foreach (var c in _chests) if (c.Keeper == keeper && c.HarmedBy == who) { c.HarmedBy = null; c.Harm = 0; }
        }
        return last;
    }

    /// <summary>A door is broken in: it stands open until mended, and its lock is gone.</summary>
    void BreakIn(Stead st, Door d, string word) { d.Broken = true; d.Open = false; d.BrokenOn = Day; d.Locked = false; d.Word = word; d.WordOn = Day; DoorsBroken++; HandChanged(st.Cells); st.Keeper.Touch(); }
    /// <summary>A lock on a door is forced: the door stays whole, the lock does not.</summary>
    void Forced(Door d, string word) { d.Locked = false; d.Word = word; d.WordOn = Day; }
}
