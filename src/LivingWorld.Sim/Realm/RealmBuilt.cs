namespace LivingWorld.Sim;

/// <summary>What a played person has built by hand: the middles of the 2 m squares it stands on.</summary>
public sealed partial class Stead
{
    internal Lots? Building;    // while the host has the pieces, including wide and inside doors
    public required Settler Keeper { get; set; } public readonly List<Point> Cells = new();
    /// <summary>
    /// Where walls stand at ground level, if whoever built has said: each pair is the middles of two squares side by side with a wall between
    /// them. Doorways and gaps are not in it. While nobody has said, every square built on is taken to be in the way like a wall.
    /// </summary>
    public readonly List<(Point A, Point B)> Shut = new(); public bool Said { get; internal set; }
    /// <summary>
    /// The squares with something over them, a roof or a floor upstairs, if whoever built has said. While nobody has said, the land does not
    /// ask: a room counts by its walls alone, as before.
    /// </summary>
    public readonly List<Point> Covered = new(); public bool RoofSaid { get; internal set; }
    /// <summary>The walls that still stand: not those of squares others have pulled down.</summary>
    internal List<(Point A, Point B)> Walls() { var mine = Squares(); var down = new HashSet<Point>(Down.Select(Square)); return Shut.Concat(Doors.Where(d => !d.Broken).Select(d => (d.A, d.B))).Where(e => (mine.Contains(e.A) || mine.Contains(e.B)) && !down.Contains(e.A) && !down.Contains(e.B)).ToList(); }
    /// <summary>The middle of the two-metre square a spot lies in.</summary>
    internal static Point Square(Point p) => new(Math.Floor(p.X / 2) * 2 + 1, Math.Floor(p.Y / 2) * 2 + 1);
    internal HashSet<Point> Squares() => new(Cells.Select(Square));
}

public sealed partial class Settler { /// <summary>How far the block in hand is dressed.</summary>
    internal double Dressing; }

/// <summary>
/// Ground a played person has built on is taken like anybody's: nobody ploughs it, digs it, pitches on it or builds through it, and they in turn build
/// on nobody's strip, garden, way or wall. And dressed stone: a block is rough stone, a tool and somebody's time, their own or a neighbour's.
/// </summary>
public sealed partial class Realm
{
    readonly List<Stead> _steads = new();
    public IReadOnlyList<Stead> Steads => _steads;
    /// <summary>How near to what somebody has built the plough and the spade keep off.</summary>
    const double OffBuilt = 4;

    /// <summary>
    /// All that somebody has standing on the ground, the whole list each time. With it, if the caller knows, where the walls are: pairs of
    /// squares side by side with a wall between them at ground level, doorways and gaps left out. Then people walk over what is only a floor
    /// and through a doorway, and go round walls. Left out, every square is taken to be in the way, as before; an empty list is floors only.
    /// And, if the caller knows, the squares with a roof or an upper floor over them (<see cref="RoofsIn"/>): then a room is only as shut
    /// as its walls and what is over it together. Left out, nothing is asked about roofs.
    /// And, if the caller knows, the planks in all of it (<see cref="TimberIn"/>): then it weathers like anybody's house and wants planks
    /// now and then. Never said, it does not weather; left out later, the timber stays as it was last said.
    /// </summary>
    public void SetBuilt(Settler who, Point[] cells, (Point A, Point B)[]? shut = null, (Point A, Point B)[]? doors = null, Point[]? roofed = null, int? timber = null, Lots? building = null)
    {
        var st = _steads.Find(x => x.Keeper == who); if (st == null) { if (cells.Length == 0) return; _steads.Add(st = new Stead { Keeper = who }); }
        st.Building = building;
        SetTimber(st, timber);
        var over = roofed?.Select(Stead.Square).Distinct().OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
        if (st.RoofSaid != (over != null) || over != null && !st.Covered.SequenceEqual(over)) { st.RoofSaid = over != null; st.Covered.Clear(); if (over != null) st.Covered.AddRange(over); who.Touch(); }
        // Each wall as the two squares it stands between, whichever way round and however exactly the caller put it. What is not two squares side by side is no wall.
        var pairs = shut?.Select(e => (A: Stead.Square(e.A), B: Stead.Square(e.B))).Where(e => Math.Abs(e.A.X - e.B.X) + Math.Abs(e.A.Y - e.B.Y) == 2).Distinct().ToList();
        // A door is a wall with a way through it for those it opens to: it stands where the builder says one does, and only where walls are said at all.
        var ways = pairs == null ? null : doors?.Select(e => (A: Stead.Square(e.A), B: Stead.Square(e.B))).Where(e => Math.Abs(e.A.X - e.B.X) + Math.Abs(e.A.Y - e.B.Y) == 2 && !pairs.Contains(e) && !pairs.Contains((e.B, e.A))).ToList();
        bool walls = st.Said != (pairs != null) || pairs != null && !st.Shut.SequenceEqual(pairs); if (SetDoors(st, ways)) walls = true;
        if (walls) { st.Said = pairs != null; st.Shut.Clear(); if (pairs != null) st.Shut.AddRange(pairs); if (st.Cells.Count == cells.Length && st.Cells.SequenceEqual(cells)) { HandChanged(st.Cells); who.Touch(); return; } }
        if (st.Cells.Count == cells.Length && st.Cells.SequenceEqual(cells)) return;
        var was = new HashSet<Point>(st.Cells); var now = new HashSet<Point>(cells);
        // What a village holds against the ground rent stays where it is.
        foreach (var c in st.Cells) if (!now.Contains(c) && GroundHeld(who, c)) now.Add(c);
        // What others have pulled down is down, whatever the builder's list still says, until they have cleared it away.
        now.ExceptWith(st.Down); if (walls) was.UnionWith(now); else was.SymmetricExceptWith(now); st.Cells.Clear(); st.Cells.AddRange(now); if (st.Cells.Count == 0 && st.Owes < 1 && st.Ways.Count == 0 && st.Down.Count == 0) _steads.Remove(st);   // what is owed for the ground is not got rid of by pulling it down
        HandChanged(was); who.Touch();
    }
    /// <summary>The streets round these squares learn afresh what stands on them.</summary>
    void HandChanged(IReadOnlyCollection<Point> changed)
    {
        foreach (var s in Places)
        {
            bool Near(Point p) => Map.Distance(p, s.Centre) < s.Streets.Reach + HandNear; if (!changed.Any(Near)) continue;
            s.Streets.SetHand(_steads.SelectMany(x => x.Cells).Where(Near).ToList(), _steads.Where(x => x.Said).SelectMany(x => x.Cells).Where(Near), _steads.Where(x => x.Said).SelectMany(x => x.Walls()).Where(e => Near(e.A)));
        }
    }
    const double HandNear = 400;
    /// <summary>True if anything built by hand stands within so many metres.</summary>
    public bool BuiltNear(Point p, double within, Settler? notBy = null)
    {
        foreach (var st in _steads) if (st.Keeper != notBy) foreach (var c in st.Cells) if (Math.Abs(c.X - p.X) < within + 1 && Math.Abs(c.Y - p.Y) < within + 1) return true;
        return false;
    }
    /// <summary>Whose it is, if somebody has built on this spot.</summary>
    public Settler? BuiltBy(Point p) { foreach (var st in _steads) foreach (var c in st.Cells) if (Math.Abs(c.X - p.X) <= 1 && Math.Abs(c.Y - p.Y) <= 1) return st.Keeper; return null; }

    /// <summary>Why somebody cannot build on a spot, in words for them, or null if the ground is free.</summary>
    public string? WhyNotBuild(Settler who, Point at, bool stall = false)
    {
        if (Land.At(at) < 0) return "The land ends here.";
        if (Land.Wet(at)) return "That is water.";
        if (BuiltNear(at, 2, who)) return "Somebody else has built there.";
        // Nobody builds or sets anything down before a household's door.
        foreach (var h in Houses) if (h.Household >= 0 && Map.Distance(h.Pitch.Middle, at) < 16) { var (x, front, _) = Architect.WayIn(h.Design); if (Map.Distance(h.Pitch.On(x, front + 1.2), at) < 2.2) return $"That is the way in to the {NameOf(Families[h.Household])} family's house."; }
        if (SteadOf(who) is { } stead)
        {
            foreach (var c in stead.Down) if (Math.Abs(c.X - at.X) <= 1 && Math.Abs(c.Y - at.Y) <= 1) return "What stood here was pulled down. Clear away what is left of it first.";
            if (PlaceAt(at, 40) is { } told && stead.ToldIn.Contains(told.Id) && stead.Ways.Find(h => h.Place == told.Id && h.Told) is { } h) return $"{Household(Families[h.Family], true)} have told {told.Name} that what you built is in their way. Nobody there will see you build more until that is put right.";
        }
        if (SteadOf(who) is { } mine && Crowds(at) is { } owed && Late(mine, owed, RentWaits)) return Late(mine, owed, RentHolds) ? $"{owed.Name} holds what you built here against the {mine.OwesTo(owed.Id):N0} you owe for the ground." : $"You owe {owed.Name} {mine.OwesTo(owed.Id):N0} for the ground you have built on. Pay that first.";
        if (Crowds(at) is { } here && who.Leaves.Find(l => l.Fine > 0 && l.Place == here.Id) is { } fined) return $"You owe {here.Name} {fined.Fine:N0} for building without leave. Pay that first.";
        if (StripAt(at) is { Free: false } strip) return strip.Holder?.Keeper == who ? "That is your own ploughland. Give the strip up first." : strip.Family >= 0 ? $"The {NameOf(Families[strip.Family])} family ploughs that strip." : "Somebody ploughs that strip.";
        if (OnField(at, 1)) return "That lies in a field the village ploughs together.";
        foreach (var g in _gardens) if (Map.Distance(g.At, at) < Math.Max(4, Math.Sqrt(g.Size) * 0.75)) return Families.Find(f => f.Garden == g) is { } f ? $"That is the {NameOf(f)} family's garden." : "That is somebody's garden.";
        foreach (var w in Works) if (w.Plan == "bridge" && Map.Distance(w.Place.At, at) < 9) return "That would block the bridge.";
        foreach (var x in _benches) if (x.Keeper != who && Map.Distance(x.At, at) < 3) return "Somebody's workshop stands there.";
        foreach (var x in OwnTents) if (Map.Distance(x.At, at) < 3) return x.Keeper == who ? "Your tent stands there. Strike it first." : "Somebody's tent stands there.";
        if (PlaceAt(at, 40) is { } s)
        {
            if (s.Wall is { } wall) { foreach (var gate in wall.Gates) if (Map.Distance(gate.At, at) < 7) return "That would block a gate."; foreach (var run in wall.Runs) if (Off(at, run.A, run.B) < 3) return $"The wall of {s.Name} runs there."; foreach (var run in wall.Keep) if (Off(at, run.A, run.B) < 3) return $"The keep of {s.Name} stands there."; }
            if (!stall && Map.Distance(at, s.Centre) < s.Streets.SquareAt(Math.Atan2(at.Y - s.Centre.Y, at.X - s.Centre.X)) + 1) return $"That is the market place of {s.Name}. It is kept open for the well and the stalls.";
            if (s.Streets.OnPlot(at, 1)) return "Somebody's house stands there.";
            foreach (var w in s.Works) if (w.Plan is not ("wall" or "bridge") && Map.Distance(w.Place.At, at) < 6) return $"That is too close to the {Structure.Called(w.Plan)}.";
            foreach (int i in s.Families) if (Families[i] is { Gone: false } f && InATent(f) && Map.Distance(f.Tent.At, at) < 4) return $"The {NameOf(f)} family's tent stands there.";
        }
        // A way people have worn is theirs to walk, except what leads to the builder's own door.
        if (Tread.At(at) > 0.6 && !BuiltNear(at, 3)) return "People walk here every day. Leave them the way.";
        return null;
    }

    // ---- dressed stone ----

    /// <summary>Blocks a skilled hand dresses in a day.</summary>
    public const double DressedADay = 10;
    /// <summary>A spell of dressing the rough stone in the pack.</summary>
    public Spell DressStone(Settler who)
    {
        if (who.Has(Stuff.Stone) < 1) return new(false, "You have no rough stone. Quarrymen sell it.");
        if (!who.HasTool(Ware.Hammer)) return new(false, "You need a hammer to dress stone.");
        if (who.DayLeft(Day) < 0.01) return new(false, "You are exhausted. Rest a while, or sleep.");
        who.Dressing += Strength(who, tool: Ware.Hammer) * DressedADay; int n = Math.Min((int)who.Dressing, who.Has(Stuff.Stone)); who.Dressing -= n; for (int i = 0; i < n; i++) who.Dress(); if (who.Has(Stuff.Stone) == 0) who.Dressing = 0;
        who.Touch(); return new(true, n > 0 ? $"You have dressed {n} {(n == 1 ? "block" : "blocks")}." : "The first block is taking shape.");
    }
    /// <summary>Somebody here who would dress the stone they carry today: who, how many blocks, and for what. Whoever is used to stone does more in the day.</summary>
    public (int Who, int Blocks, long Price)? DressingOffer(Settler who, Point at)
    {
        if (PlaceAt(at) is not { } s || who.Has(Stuff.Stone) < 1 || Shuns(s, who)) return null; (int, int, long)? best = null; double least = double.MaxValue;
        foreach (var p in Able(s))
        {
            var f = Families[p.Family]; if (p.Taken == Day || p.Calling == Job.Guard || Shuns(f, who) || KeepsFor(p.Id) || Marches(p.Id)) continue;
            double pace = DressedADay * Math.Max(p.SkillAt(Job.Builder), p.SkillAt(Job.Quarryman)) * Tooled(f, Job.Builder), each = Asks(p) / pace; if (each >= least) continue;
            int n = Math.Min(who.Has(Stuff.Stone), (int)pace); if (n < 1) continue; least = each; best = (p.Id, n, Math.Max(1, (long)Math.Ceiling(each * n)));
        }
        return best;
    }
    /// <summary>They put their own work down for the day and dress it. Returns how many blocks.</summary>
    public int HaveDressed(Settler who, Point at)
    {
        if (DressingOffer(who, at) is not { } o || who.Coins < o.Price) return 0; var p = Souls[o.Who]; var f = Families[p.Family];
        who.Pay(-o.Price); f.Coins += o.Price; f.Took += o.Price; p.Hire += 0.02 * o.Price; p.Taken = Day; p.For = -1; p.Doing = Doing.Work; p.Acting = Job.Builder; p.At = at; p.AtHome = false; WearTool(f, Job.Builder); Learn(p, Job.Builder); Know(who, f.Id);
        for (int i = 0; i < o.Blocks; i++) who.Dress(); who.Touch(); return o.Blocks;
    }

    // ---- loads fetched for a building ----

    /// <summary>How much of a day's wage it is worth to somebody to fetch one load, and how far off they still do.</summary>
    const double LoadPay = 0.15, FetchesWithin = 1500;
    /// <summary>Somebody near who would fetch planks from whoever here has most to spare, no more than a body carries: who, from which family, how many, and for how much in all.</summary>
    public (int Who, int From, int Planks, long Price)? LoadOffer(Settler who, Point at, int wants, Func<int, bool> free)
    {
        if (wants < 1) return null;
        foreach (var s in Places.Where(s => s.Living && Map.Distance(s.Centre, at) < FetchesWithin && !Shuns(s, who)).OrderBy(s => Map.Distance(s.Centre, at))) if (LoadFrom(s, who, wants, free) is { } o) return o; return null;
    }
    (int, int, int, long)? LoadFrom(Settlement s, Settler who, int wants, Func<int, bool> free)
    {
        var from = s.Families.Select(i => Families[i]).Where(f => !f.Gone && !Shuns(f, who) && f.Stock[(int)Ware.Plank] >= 1).OrderByDescending(f => f.Stock[(int)Ware.Plank]).FirstOrDefault(); if (from == null) return null;
        var p = Able(s).Where(p => p.Taken != Day && p.Calling != Job.Guard && !Shuns(Families[p.Family], who) && !KeepsFor(p.Id) && !Marches(p.Id) && free(p.Id)).OrderBy(Asks).FirstOrDefault(); if (p == null) return null;
        int n = Math.Min(Math.Min(wants, (int)from.Stock[(int)Ware.Plank]), (int)(PackLoad / Settler.Heft(Ware.Plank))); while (n > 1 && Timber(s, n) + Carriage(p) > who.Coins) n--; return (p.Id, from.Id, n, Timber(s, n) + Carriage(p));
    }
    long Timber(Settlement s, int n) => (long)Math.Ceiling(n * s.Market.Price[(int)Ware.Plank]); long Carriage(Soul p) => (long)Math.Ceiling(LoadPay * Asks(p));
    /// <summary>Pays for a load: the timber to whoever had it, the carrying to whoever fetches it.</summary>
    public bool SendLoad(Settler who, (int Who, int From, int Planks, long Price) o)
    {
        var p = Souls[o.Who]; var from = Families[o.From]; var home = Families[p.Family]; if (who.Coins < o.Price || from.Stock[(int)Ware.Plank] < o.Planks) return false; long carries = Math.Min(o.Price, Carriage(p)), timber = o.Price - carries;
        who.Pay(-o.Price); from.Stock[(int)Ware.Plank] -= o.Planks; from.Coins += timber; from.Took += timber; home.Coins += carries; home.Took += carries; Know(who, home.Id); who.Touch(); return true;
    }
}
