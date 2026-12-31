namespace LivingWorld.Sim;

/// <summary>A bed somebody played has made on a floor of their own. Sleeping in it costs nobody anything, and is as warm as the room and the fire make it.</summary>
public sealed partial class Berth
{
    public required int Id { get; init; } public required Settler Keeper { get; set; } public required Point At { get; init; }
    /// <summary>How it was turned when it was put up, in the degrees of the building kit.</summary>
    public int Turn { get; init; }
    /// <summary>Where the feet of whoever lies in it are, and which way they point. Unturned, its head is to the north.</summary>
    public Point Foot => new(At.X + 0.85 * Math.Cos(Facing), At.Y + 0.85 * Math.Sin(Facing)); public double Facing => (Turn - 90) * Math.PI / 180;
    /// <summary>True if a hide lies on it and not a tick of cloth.</summary>
    public bool Hide { get; internal set; } internal Ware On => Hide ? Ware.Hide : Ware.Cloth;
}
/// <summary>A hearth of dressed stone on a floor of their own. A fire in it keeps its heat in the room and sends its smoke up, so fewer logs do.</summary>
public sealed class Hearth
{
    public required int Id { get; init; } public required Settler Keeper { get; set; } public required Point At { get; init; }
    /// <summary>How it was turned when it was put up, in the degrees of the building kit.</summary>
    public int Turn { get; init; }
    /// <summary>The day a fire last burned in it, or -1.</summary>
    public int LitOn { get; internal set; } = -1;
    /// <summary>The hour, counted from the land's first day, at which the wood put in it is burnt. It burns that wood, whoever put it there, and nothing else.</summary>
    public double Until { get; internal set; }
}

public sealed partial class Settler
{
    /// <summary>How many beds, hearths and bars of theirs last came down with what they stood in, and the day they did, or -1.</summary>
    public int BrokeWithHome { get; internal set; } public int BrokeOn { get; internal set; } = -1;
    /// <summary>What became of a chest they left on ground somebody else took into use, in words, and the day, or -1.</summary>
    public string ChestLost { get; internal set; } = ""; public int ChestLostOn { get; internal set; } = -1;
    /// <summary>The day they last slept in a bed of their own, or -1, and what that night was like, in words for them.</summary>
    public int SleptHomeOn { get; internal set; } = -1; public string NightWord { get; internal set; } = "";
}

// A home of one's own: where a player sleeps without paying anybody, as warm as they have made it.
public sealed partial class Realm
{
    readonly List<Berth> _berths = new(); readonly List<Hearth> _hearths = new(); int _homeIds;
    public IReadOnlyList<Berth> OwnBeds => _berths; public IReadOnlyList<Hearth> Hearths => _hearths;
    /// <summary>What a bed takes: planks for the frame and cloth for the tick. And a hearth: dressed blocks, and a plank for the mantel.</summary>
    public const int PlanksForABed = 4, ClothForABed = 1, BlocksForAHearth = 8, PlanksForAHearth = 1;
    /// <summary>How near their bed somebody must last have been seen to have slept in it, how near they must stand to see to it, and how far from it logs are fetched in the night.</summary>
    public const double HomeWithin = 30, LogsWithin = 6;
    /// <summary>What walls keep off of the cold where no fire burns, and what they save of the logs with a hearth in the room and without one.</summary>
    const double WallsKeepOff = 0.6, HearthSaves = 0.7, OpenFireSaves = 0.35;

    public Berth? BedOf(Settler who, Point at) => _berths.Where(b => b.Keeper == who && Map.Distance(b.At, at) < Chest.Near).OrderBy(b => Map.Distance(b.At, at)).FirstOrDefault();
    /// <summary>How long a log burns on a hearth, which keeps its heat: twice as long as in the open. And how many logs one holds at once.</summary>
    public const double HearthHoursALog = 2 * HoursALog; public const int HearthHolds = 8;
    /// <summary>The nearest hearth to there, whoever keeps it: anybody may put wood in one.</summary>
    public Hearth? HearthAt(Point at, double within = Chest.Near) => _hearths.Where(h => Map.Distance(h.At, at) < within).OrderBy(h => Map.Distance(h.At, at)).FirstOrDefault();
    public bool Burns(Hearth h, double hour) => h.Until > Hours(hour);
    public double HoursLeft(Hearth h, double hour) => Math.Max(0, h.Until - Hours(hour));
    /// <summary>The logs in it still to burn, the one on the fire counted.</summary>
    public int LogsIn(Hearth h, double hour) => (int)Math.Ceiling(HoursLeft(h, hour) / HearthHoursALog - 1e-9);
    /// <summary>The logs it still wants to burn through the night ahead, into the small hours.</summary>
    public int LogsToLast(Hearth h, double hour) => (int)Math.Ceiling(Math.Max(0, Hours(27) - Math.Max(h.Until, Hours(hour))) / HearthHoursALog - 1e-9);
    public string? WhyNotFeed(Settler who, Hearth h, double hour) => who.Has(Ware.Log) < 1 ? "You have no log to put in." : LogsIn(h, hour) >= HearthHolds ? "It holds no more." : null;
    /// <summary>Puts logs of theirs in it, whoever they are: as many as asked, as they carry and as it holds. A cold hearth burns again. Says how many went in.</summary>
    public int FeedHearth(Settler who, Hearth h, double hour, int logs = 1)
    {
        int n = Math.Min(Math.Min(logs, who.Has(Ware.Log)), HearthHolds - LogsIn(h, hour)); if (n <= 0 || !who.Spend(Ware.Log, n)) return 0;
        h.Until = Math.Max(h.Until, Hours(hour)) + n * HearthHoursALog; h.LitOn = Day; who.Touch(); h.Keeper.Touch(); return n;
    }
    /// <summary>How its fire stands, in words for anybody who looks at it.</summary>
    public string HearthSays(Hearth h, double hour)
    {
        double left = HoursLeft(h, hour); int more = LogsToLast(h, hour);
        return (left > 0 ? $"The wood in it will burn about {Math.Max(1, Math.Round(left)):0} hour{(left >= 1.5 ? "s" : "")} more." : "There is no wood in it.")
            + $" It burns the logs put in it, whoever brings them, and nothing else: up to {HearthHolds} at once, each about {HearthHoursALog:0} hours."
            + (Season != 3 ? "" : more > 0 ? $" To keep the frost off a bed in the room tonight it wants {(more == 1 ? "one log" : $"{more} logs")} more." : " It will see tonight through.");
    }
    public Hearth? HearthOf(Settler who, Point at) => _hearths.Where(h => h.Keeper == who && Map.Distance(h.At, at) < Chest.Near).OrderBy(h => Map.Distance(h.At, at)).FirstOrDefault();
    /// <summary>True if a bed, a hearth or a chest already stands on that square.</summary>
    bool Furnished(Point on) => _chests.Exists(c => Map.Distance(c.At, on) < 1.5) || _berths.Exists(b => Map.Distance(b.At, on) < 1.5) || _hearths.Exists(h => Map.Distance(h.At, on) < 1.5) || _bars.Exists(b => Map.Distance(b.At, on) < 1.5);

    /// <summary>Why they cannot make a bed where they stand, in words for them, or null if they can.</summary>
    public string? WhyNoBed(Settler who, Point at, bool brought = false, int? turn = null)
    {
        if (!_settlers.Contains(who)) return "";
        if (OwnSquare(who, at) is not { } on) return "A bed wants a floor of your own under it. Build something here first (B).";
        if (InDoorway(who, turn == null ? on : at, "bed", turn) is { } why) return why;
        if (turn == null && Furnished(on)) return "Something stands here already.";
        if (!brought && !who.HasTool(Ware.Hammer)) return "You need a hammer to make one.";
        if (!brought && (who.Has(Ware.Plank) < PlanksForABed || who.Has(Ware.Cloth) < ClothForABed && who.Has(Ware.Hide) < ClothForABed)) return $"A bed takes {PlanksForABed} planks, and a length of cloth for the tick, or a hide to lie on.";
        if (who.DayLeft(Day) < ChestTakes - 0.01) return "There is not enough of the day left to make one.";
        return null;
    }
    public Berth? MakeBed(Settler who, Point at, Ware? brought = null, int? turn = null)
    {
        if (WhyNoBed(who, at, brought != null, turn) != null || OwnSquare(who, at) is not { } on || Strength(who, ChestTakes) <= 0 || brought == null && !who.Spend(Ware.Plank, PlanksForABed)) return null; bool hide = brought is { } on1 ? on1 == Ware.Hide : !who.Spend(Ware.Cloth, ClothForABed) && who.Spend(Ware.Hide, ClothForABed);
        if (brought == null) Blunts(who, 0.1, Ware.Hammer); var b = new Berth { Id = _homeIds++, Keeper = who, At = turn == null ? on : at, Turn = turn ?? 0, Hide = hide }; _berths.Add(b); who.Touch(); return b;
    }
    /// <summary>Takes their bed apart. The tick comes away whole; one plank is lost to the sawing.</summary>
    public bool BreakUpBed(Settler who, Point at) { if (BedOf(who, at) is not { } b || !GivesBack(b)) return false; _berths.Remove(b); b.Let = false; Give(who, at, Ware.Plank, PlanksForABed - 1); Give(who, at, b.On, ClothForABed); who.Touch(); return true; }

    /// <param name="brought">True where all it takes lies there already.</param>
    public string? WhyNoHearth(Settler who, Point at, bool brought = false, int? turn = null)
    {
        if (!_settlers.Contains(who)) return "";
        if (OwnSquare(who, at) is not { } on) return "A hearth wants a floor of your own under it. Build something here first (B).";
        if (InDoorway(who, turn == null ? on : at, "fireplace_stone", turn) is { } why) return why;
        if (turn == null && Furnished(on)) return "Something stands here already.";
        if (!brought && (who.Has(Stuff.Block) < BlocksForAHearth || who.Has(Ware.Plank) < PlanksForAHearth)) return $"A hearth takes {BlocksForAHearth} dressed blocks and a plank.";
        if (who.DayLeft(Day) < ChestTakes - 0.01) return "There is not enough of the day left to lay one.";
        return null;
    }
    public Hearth? MakeHearth(Settler who, Point at, bool brought = false, int? turn = null)
    {
        if (WhyNoHearth(who, at, brought, turn) != null || OwnSquare(who, at) is not { } on || Strength(who, ChestTakes) <= 0 || !brought && !who.Spend(Stuff.Block, BlocksForAHearth)) return null; if (!brought) who.Spend(Ware.Plank, PlanksForAHearth);
        var h = new Hearth { Id = _homeIds++, Keeper = who, At = turn == null ? on : at, Turn = turn ?? 0 }; _hearths.Add(h); who.Touch(); return h;
    }
    /// <summary>Takes their hearth down. The blocks come back as far as they can be carried; the mantel is firewood.</summary>
    public bool BreakUpHearth(Settler who, Point at) { if (HearthOf(who, at) is not { } h) return false; _hearths.Remove(h); if (who.Take(Stuff.Block, BlocksForAHearth) is < BlocksForAHearth and var took) LeaveLying(who, at, 0, BlocksForAHearth - took); who.Touch(); return true; }

    /// <summary>
    /// What stood on squares that have come down, pulled down by people or fallen in, once the building is off them (<see cref="ClearedAway"/>).
    /// A hearth and a bar were built into the house and a bed does not outlast a roof coming down on it: they come apart, and what breaking
    /// them up gives lies there, still the keeper's. Whoever had paid for the bed has the coins back. A chest is a box: it stands where it
    /// stood, in the open, with all that is in it.
    /// </summary>
    void WentWith(Stead st)
    {
        var on = new HashSet<Point>(st.Down.Select(Stead.Square)); var who = st.Keeper; bool down(Point at) => on.Contains(Stead.Square(at));
        int had = _berths.Count + _hearths.Count + _bars.Count;
        foreach (var b in _berths.Where(b => b.Keeper == who && down(b.At)).ToList()) { if (!GivesBack(b)) b.Guest = null; b.Let = false; _berths.Remove(b); Lies(who, b.At, 0, (Ware.Plank, PlanksForABed - 1), (b.On, ClothForABed)); }
        foreach (var h in _hearths.Where(h => h.Keeper == who && down(h.At)).ToList()) { _hearths.Remove(h); Lies(who, h.At, BlocksForAHearth); }
        foreach (var b in _bars.Where(b => b.Keeper == who && down(b.At)).ToList()) { b.Serves = false; _bars.Remove(b); Lies(who, b.At, 0, (Ware.Plank, PlanksForABar - 2), (Ware.Pot, PotsForABar)); }
        int gone = had - (_berths.Count + _hearths.Count + _bars.Count); if (gone > 0) { who.BrokeWithHome = (who.BrokeOn == Day ? who.BrokeWithHome : 0) + gone; who.BrokeOn = Day; }
    }
    /// <summary>Things of theirs lie on the ground there, with what of theirs came to lie on that square today.</summary>
    void Lies(Settler of, Point at, int blocks, params (Ware W, int N)[] goods)
    {
        var sq = Stead.Square(at); var s = _spills.Find(x => x.Of == of && x.Day == Day && !x.Free && Stead.Square(x.At) == sq);
        if (s == null) _spills.Add(s = new Spill { Of = of, At = at, Day = Day, Free = false });
        s.Blocks += blocks; foreach (var (w, n) in goods) s.Goods[(int)w] += n;
    }

    /// <summary>
    /// The room a spot on somebody's building lies in, where the walls are known: every square of theirs one can walk to from it without stepping
    /// through a wall or out to the rim, and how many sides of that room are wall and how many open. Null where nobody has said, or off their squares.
    /// </summary>
    (HashSet<Point> Squares, int Shut, int Open)? Room(Stead st, Point spot)
    {
        if (!st.Said) return null; var mine = st.Squares(); var at = Stead.Square(spot); if (!mine.Contains(at)) return null; var walls = new HashSet<(Point, Point)>(); foreach (var (a, b) in st.Walls()) { walls.Add((a, b)); walls.Add((b, a)); }
        static Point[] Round(Point p) => new[] { new Point(p.X + 2, p.Y), new Point(p.X - 2, p.Y), new Point(p.X, p.Y + 2), new Point(p.X, p.Y - 2) };
        // A square of theirs with open ground beside it and no wall between is as good as outside: the rim of a floor, or where the wall itself stands.
        bool Outside(Point p) => !mine.Contains(p) || Round(p).Any(q => !mine.Contains(q) && !walls.Contains((p, q)));
        var room = new HashSet<Point> { at }; var next = new Queue<Point>(); next.Enqueue(at); int shut = 0, open = 0;
        while (next.Count > 0 && room.Count < 400)
        {
            var p = next.Dequeue();
            foreach (var q in Round(p)) { if (walls.Contains((p, q))) { shut++; continue; } if (Outside(q)) { open++; continue; } if (room.Add(q)) next.Enqueue(q); }
        }
        return (room, shut, open);
    }
    /// <summary>How many squares of a room have nothing over them. None where nobody has said what is roofed.</summary>
    static int OpenToTheSky(Stead st, HashSet<Point> room) => st.RoofSaid ? room.Count(q => !st.Covered.Contains(q)) : 0;
    /// <summary>
    /// How much of the room a spot on somebody's building lies in has a roof or an upper floor over it, 0 to 1. Null where nobody has said
    /// what is roofed or where the walls are, or off their squares.
    /// </summary>
    public double? RoofOver(Settler keeper, Point at) => SteadOf(keeper) is { Said: true, RoofSaid: true } st && Room(st, at) is { } r ? 1 - OpenToTheSky(st, r.Squares) / (double)r.Squares.Count : null;
    /// <summary>
    /// How far a spot on somebody's building is shut in, 0 to 1. Where the walls are known: how much of the way round its room is wall; a
    /// doorway is open, and so is the edge of a floor with nothing on it. Where what is roofed is known too, the sky over each square of the
    /// room is one more side, shut where something is over it, and less so the worse the roof leaks (<see cref="Leaks(Settler)"/>): walls
    /// with no roof keep the wind off a small room and little off a big one.
    /// Where the walls are not known: the part of the eight squares round it built on.
    /// </summary>
    public double Walled(Settler keeper, Point at)
    {
        if (SteadOf(keeper) is not { } st) return 0;
        if (st.Said) { if (Room(st, at) is not { } r || r.Shut + r.Open == 0) return 0; if (!st.RoofSaid) return r.Shut / (double)(r.Shut + r.Open); int sky = OpenToTheSky(st, r.Squares); return (r.Shut + (r.Squares.Count - sky) * (1 - Leaking(st.Worn, st.Timber))) / (r.Shut + r.Open + r.Squares.Count); }
        int n = 0;
        for (int dx = -2; dx <= 2; dx += 2) for (int dy = -2; dy <= 2; dy += 2) { if (dx == 0 && dy == 0) continue; double x = at.X + dx, y = at.Y + dy; foreach (var p in st.Cells) if (Math.Abs(p.X - x) <= 1 && Math.Abs(p.Y - y) <= 1) { n++; break; } }
        return n / 8.0;
    }
    /// <summary>The hearth that warms a bed: the nearest of theirs within a few steps with no wall between the two.</summary>
    public Hearth? HearthBy(Berth b)
    {
        if (_hearths.Count == 0) return null; HashSet<Point>? reach = null;
        if (SteadOf(b.Keeper) is { Said: true } st)
        {
            var mine = st.Squares(); var walls = new HashSet<(Point, Point)>(); foreach (var (p, q) in st.Walls()) { walls.Add((p, q)); walls.Add((q, p)); }
            reach = new HashSet<Point> { Stead.Square(b.At) }; var next = new Queue<Point>(reach);
            while (next.Count > 0 && reach.Count < 100) { var p = next.Dequeue(); foreach (var q in new[] { new Point(p.X + 2, p.Y), new Point(p.X - 2, p.Y), new Point(p.X, p.Y + 2), new Point(p.X, p.Y - 2) }) if (mine.Contains(q) && !walls.Contains((p, q)) && Map.Distance(q, b.At) < LogsWithin && reach.Add(q)) next.Enqueue(q); }
        }
        return _hearths.Where(h => h.Keeper == b.Keeper && Map.Distance(h.At, b.At) < LogsWithin && (reach == null || reach.Contains(Stead.Square(h.At)))).OrderBy(h => Map.Distance(h.At, b.At)).FirstOrDefault();
    }
    /// <summary>The logs a winter night by this bed takes: all a fire in the open takes where nothing stands round it, fewer the better the room is walled, and fewest with a hearth in it.</summary>
    public int LogsANight(Berth b) => Math.Max(1, (int)Math.Round(FireLogs * (1 - (HearthBy(b) != null ? HearthSaves : OpenFireSaves) * Walled(b.Keeper, b.At))));
    /// <summary>The logs within reach of the bed at night: in the pack, and in their chests a few steps off.</summary>
    public int LogsInReach(Berth b) => b.Keeper.Has(Ware.Log) + _chests.Where(c => c.Keeper == b.Keeper && Map.Distance(c.At, b.At) < LogsWithin).Sum(c => c.Has(Ware.Log));
    /// <summary>The bed of their own they sleep in tonight: the nearest to where they were last seen, if that is near enough.</summary>
    public Berth? SleepsAt(Settler who) => who.Stood is { } at ? _berths.Where(b => b.Keeper == who && !b.Let && b.FullOn != Day && LentTonight(b) == null && Map.Distance(b.At, at) < HomeWithin).OrderBy(b => Map.Distance(b.At, at)).FirstOrDefault() : null;

    /// <summary>A night in a bed of their own. Nobody is paid. In winter it is as warm as the walls and the fire make it.</summary>
    void SleepsAtHome(Settler who, Berth bed)
    {
        who.SleptHomeOn = Day; void Mend() { if (who.DaysHungry == 0) who.Restore(Math.Min(100, who.Health + BedMends)); }
        if (Season != 3) { who.Slept = Night.Home; who.NightWord = "You slept in your own bed."; Mend(); return; }
        int need = LogsANight(bed); double walled = Walled(who, bed.At);
        var hearth = HearthBy(bed);
        if (Burns(who, bed, need))
        {
            who.Slept = Night.Home; Mend();
            who.NightWord = hearth != null ? "You slept in your own bed. The fire on your hearth kept the frost out." : $"You slept in your own bed. {(need == 1 ? "One log" : $"{need} logs")} on the fire kept the frost out."; return;
        }
        int bites = (int)Math.Round(ColdBites * (1 - WallsKeepOff * walled)); who.Slept = Night.Cold; who.Weaken(bites, ColdLeaves);
        if (hearth != null) { who.NightWord = (RoofOver(who, bed.At) is < 1 ? "There is no roof over your bed, and the fire on your hearth was out before morning." : "The fire on your hearth was out before morning, and the cold got in.") + " It burns only the logs put in it."; return; }
        if (RoofOver(who, bed.At) is < 1) { who.NightWord = $"There is no roof over your bed, and the cold came down on it. {(need == 1 ? "One log" : $"{need} logs")} would have kept the frost off; a roof would spare some."; return; }
        who.NightWord = walled >= 0.6 ? $"The walls kept the wind off your bed, but with no fire the cold got in. {(need == 1 ? "One log" : $"{need} logs")} would have kept it out." : $"Your bed was nearly as cold as the open ground. {need} logs would have kept the frost off; walls round it would spare some.";
    }
}
