namespace LivingWorld.Sim;

/// <summary>What a played person has built by hand: the middles of the 2 m squares it stands on.</summary>
public sealed partial class Stead { public required Settler Keeper { get; init; } public readonly List<Point> Cells = new(); }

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

    /// <summary>All that somebody has standing on the ground, the whole list each time.</summary>
    public void SetBuilt(Settler who, Point[] cells)
    {
        var st = _steads.Find(x => x.Keeper == who); if (st == null) { if (cells.Length == 0) return; _steads.Add(st = new Stead { Keeper = who }); }
        if (st.Cells.Count == cells.Length && st.Cells.SequenceEqual(cells)) return;
        var was = new HashSet<Point>(st.Cells); var now = new HashSet<Point>(cells);
        // What a village holds against the ground rent stays where it is.
        foreach (var c in st.Cells) if (!now.Contains(c) && GroundHeld(who, c)) now.Add(c);
        // What others have pulled down is down, whatever the builder's list still says, until they have cleared it away.
        now.ExceptWith(st.Down); was.SymmetricExceptWith(now); st.Cells.Clear(); st.Cells.AddRange(now); if (st.Cells.Count == 0 && st.Owes < 1 && st.Ways.Count == 0 && st.Down.Count == 0) _steads.Remove(st);   // what is owed for the ground is not got rid of by pulling it down
        HandChanged(was); who.Touch();
    }
    /// <summary>The streets round these squares learn afresh what stands on them.</summary>
    void HandChanged(IReadOnlyCollection<Point> changed)
    {
        foreach (var s in Places) if (changed.Any(p => Map.Distance(p, s.Centre) < s.Streets.Reach + HandNear)) s.Streets.SetHand(_steads.SelectMany(x => x.Cells).Where(p => Map.Distance(p, s.Centre) < s.Streets.Reach + HandNear).ToList());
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
    public string? WhyNotBuild(Settler who, Point at)
    {
        if (Land.At(at) < 0) return "The land ends here.";
        if (Land.Wet(at)) return "That is water.";
        if (BuiltNear(at, 2, who)) return "Somebody else has built there.";
        if (SteadOf(who) is { } stead)
        {
            foreach (var c in stead.Down) if (Math.Abs(c.X - at.X) <= 1 && Math.Abs(c.Y - at.Y) <= 1) return "What stood here was pulled down. Clear away what is left of it first.";
            if (PlaceAt(at, 40) is { } told && stead.ToldIn.Contains(told.Id) && stead.Ways.Find(h => h.Place == told.Id && h.Told) is { } h) return $"The {NameOf(Families[h.Family])} family have told {told.Name} that what you built is in their way. Nobody there will see you build more until that is put right.";
        }
        if (SteadOf(who) is { } mine && Crowds(at) is { } owed && Late(mine, owed, RentWaits)) return Late(mine, owed, RentHolds) ? $"{owed.Name} holds what you built here against the {mine.OwesTo(owed.Id):N0} you owe for the ground." : $"You owe {owed.Name} {mine.OwesTo(owed.Id):N0} for the ground you have built on. Pay that first.";
        if (StripAt(at) is { Free: false } strip) return strip.Holder?.Keeper == who ? "That is your own ploughland. Give the strip up first." : strip.Family >= 0 ? $"The {NameOf(Families[strip.Family])} family ploughs that strip." : "Somebody ploughs that strip.";
        if (OnField(at, 1)) return "That lies in a field the village ploughs together.";
        foreach (var g in _gardens) if (Map.Distance(g.At, at) < Math.Max(4, Math.Sqrt(g.Size) * 0.75)) return Families.Find(f => f.Garden == g) is { } f ? $"That is the {NameOf(f)} family's garden." : "That is somebody's garden.";
        foreach (var w in Works) if (w.Plan == "bridge" && Map.Distance(w.Place.At, at) < 9) return "That would block the bridge.";
        foreach (var x in _benches) if (x.Keeper != who && Map.Distance(x.At, at) < 3) return "Somebody's workshop stands there.";
        if (PlaceAt(at, 40) is { } s)
        {
            if (s.Wall is { } wall) { foreach (var gate in wall.Gates) if (Map.Distance(gate.At, at) < 7) return "That would block a gate."; foreach (var run in wall.Runs) if (Off(at, run.A, run.B) < 3) return $"The palisade of {s.Name} runs there."; }
            if (Map.Distance(at, s.Centre) < s.Streets.SquareAt(Math.Atan2(at.Y - s.Centre.Y, at.X - s.Centre.X)) + 1) return $"That is the market place of {s.Name}. It is kept open for the well and the stalls.";
            if (s.Streets.OnPlot(at, 1)) return "Somebody's house stands there.";
            foreach (var w in s.Works) if (w.Plan is not ("wall" or "bridge") && Map.Distance(w.Place.At, at) < 6) return $"That is too close to the {w.Plan.Replace('_', ' ')}.";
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
        if (who.Has(Ware.Tool) < 1) return new(false, "You need a tool to dress stone.");
        if (who.DayLeft(Day) < 0.01) return new(false, "You have done a day's work. Your back will have no more of it.");
        who.Dressing += Strength(who) * DressedADay; int n = Math.Min((int)who.Dressing, who.Has(Stuff.Stone)); who.Dressing -= n; for (int i = 0; i < n; i++) who.Dress(); if (who.Has(Stuff.Stone) == 0) who.Dressing = 0;
        who.Touch(); return new(true, n > 0 ? $"You have dressed {n} {(n == 1 ? "block" : "blocks")}." : "The first block is taking shape.");
    }
    /// <summary>Somebody here who would dress the stone they carry today: who, how many blocks, and for what. Whoever is used to stone does more in the day.</summary>
    public (int Who, int Blocks, long Price)? DressingOffer(Settler who, Point at)
    {
        if (PlaceAt(at) is not { } s || who.Has(Stuff.Stone) < 1 || Shuns(s, who)) return null; (int, int, long)? best = null; double least = double.MaxValue;
        foreach (var p in Able(s))
        {
            var f = Families[p.Family]; if (p.Taken == Day || p.Calling == Job.Guard || Shuns(f, who) || _booths.Exists(b => b.Clerk == p.Id) || Marches(p.Id)) continue;
            double pace = DressedADay * Math.Max(p.SkillAt(Job.Builder), p.SkillAt(Job.Quarryman)) * (f.Stock[(int)Ware.Tool] >= 0.05 ? 1 : 0.6), each = Asks(p) / pace; if (each >= least) continue;
            int n = Math.Min(who.Has(Stuff.Stone), (int)pace); if (n < 1) continue; least = each; best = (p.Id, n, Math.Max(1, (long)Math.Ceiling(each * n)));
        }
        return best;
    }
    /// <summary>They put their own work down for the day and dress it. Returns how many blocks.</summary>
    public int HaveDressed(Settler who, Point at)
    {
        if (DressingOffer(who, at) is not { } o || who.Coins < o.Price) return 0; var p = Souls[o.Who]; var f = Families[p.Family];
        who.Pay(-o.Price); f.Coins += o.Price; f.Took += o.Price; p.Hire += 0.02 * o.Price; p.Taken = Day; p.For = -1; p.Doing = Doing.Work; p.Acting = Job.Builder; p.At = at; p.AtHome = false; WearTool(f); Learn(p, Job.Builder); Know(who, f.Id);
        for (int i = 0; i < o.Blocks; i++) who.Dress(); who.Touch(); return o.Blocks;
    }
}
