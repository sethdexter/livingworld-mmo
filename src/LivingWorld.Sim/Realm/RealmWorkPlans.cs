namespace LivingWorld.Sim;

// Stalls and workshops are planned from the build menu: marked out as an outline, raised with what is brought, and only then do they stand as a
// Booth or a Bench. What a plan needs beyond the pieces: leave to build (the paper in the bag) and, for a stall, a spot on the market square.
public sealed partial class Realm
{
    public static bool IsStallPiece(string piece) => piece is "market_stall_red" or "market_stall_green";
    /// <summary>Every piece of the build menu's work section, the stalls, and notice boards.</summary>
    public static bool IsWorkPiece(string piece) => IsStallPiece(piece) || piece == NoticeBoard || Lots.PartOf(piece)?.Group == "Work";

    /// <summary>The craft a work piece is the bench of, for whoever plans it: their own calling first. Null for a piece that is no workshop.</summary>
    public static Job? ShopJob(Settler who, string piece)
    {
        var jobs = Callings.All.Where(c => c.Bench == piece && (OwnCrafts.Contains(c) || c.Job == Job.Scribe)).Select(c => c.Job).ToList();
        if (piece == "forge") jobs.Add(Job.Smith); else if (piece == "bread_oven") jobs.Add(Job.Baker);
        return jobs.Count == 0 ? null : jobs[0];      // shortcut: a bench two crafts share (workbench) goes to the first of them, when players pick one in the plan
    }

    /// <summary>Why a stall cannot be planned or finished here: the rules of taking a plot, without its price.</summary>
    public string? WhyNoStallPlan(Settler who, Point at)
    {
        if (PlaceAt(at) is not { } s || !CanPlot(who, s, at)) return "A stall stands on the market square of a village, one to a keeper.";
        if (!_settlers.Contains(who) || FineOn(who, s.Id) > 0 || _booths.Count(b => (b.Stands || b.Reserved) && b.Keeper == who) >= Shopkeeping.ShopsAtOnce(who.Career.WorksAt(Profession.Commerce, Day))) return "You cannot keep another stall here.";
        if (WhyNoStall(who, s.Id) is { } barred) return barred;
        if (s.Streets.OnPlot(at, 1.6) || Land.Wet(at) || _booths.Any(b => (b.Stands || b.Reserved) && b.Plot is { } p && Map.Distance(p, at) < RealmFrames.StallApart)) return "There is no room for a stall here.";
        return null;
    }
    /// <summary>Why this work piece cannot be planned here, beyond what any piece needs; null for one that is no stall or workshop.</summary>
    public string? WhyNoWorkPlan(Settler who, string piece, Point at) => IsStallPiece(piece) ? WhyNoStallPlan(who, at) : ShopJob(who, piece) != null ? NoShop(who, at) : null;

    /// <summary>Where leave to build is needed, the paper for it must be in the bag; this says who sells it. Null where none is needed or they hold it.</summary>
    public string? WhyNoPaper(Settler who, Point at)
    {
        if (LacksLeave(who, at) is not { } s || who.Papers.Any(p => p.BuildsIn == s.Id + 1)) return null;
        int by = Keeping(s); return $"You need the paper of leave to build in {s.Name} in your bag. {Souls[by >= 0 ? by : s.Leader].Name} sells it, for {s.BuildAsk:N0}.";
    }

    /// <summary>A finished stall plan stands as the keeper's stall.</summary>
    public bool StallStands(Settler who, Point at, double turn)
    {
        if (PlaceAt(at) is not { } s || WhyNoStallPlan(who, at) != null) return false;
        var b = new Booth { Id = _booths.Count, Keeper = who, Place = s.Id, Plot = at, Facing = turn * Math.PI / 180, Stands = true }; b.Books.Place = s.Id; _booths.Add(b); who.Touch(); return true;
    }
}
