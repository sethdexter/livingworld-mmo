namespace LivingWorld.Sim;

/// <summary>A bar on a floor of somebody's own, with pots for it: what an innkeeper has. Cheer is served over it out of ale laid by.</summary>
public sealed class Bar
{
    public required int Id { get; init; } public required Settler Keeper { get; init; } public required Point At { get; init; }
    /// <summary>Days of work put into building it so far.</summary>
    public double Done { get; internal set; }
    public bool Ready => Done >= Realm.BarDays - 0.01;
    /// <summary>True if cheer is served over it.</summary>
    public bool Serves { get; internal set; }
}

public sealed partial class Hostel
{
    /// <summary>What an evening's cheer costs at their bar there.</summary>
    public int CheerAsks { get; internal set; }
    /// <summary>Evenings of cheer put before the village this morning, served yesterday, and served since the first.</summary>
    public double CheerOffered { get; internal set; } public double ServedLast { get; internal set; } public double Served { get; internal set; }
    /// <summary>Ale drawn since the first, and the part of a mug still owed to the reckoning.</summary>
    public int AleDrawn { get; internal set; } internal double AleOwed;
}

// Cheer in a house somebody played keeps: the innkeeper's other ware, out of the same ale, over the same sort of bar, to the same people.
public sealed partial class Realm
{
    readonly List<Bar> _bars = new();
    public IReadOnlyList<Bar> Bars => _bars;
    static readonly Livelihood Innkeeping = Callings.Of(Job.Innkeeper)!;
    static double KitOf(Ware w) { foreach (var (k, n) in Innkeeping.Kit) if (k == w) return n; return 0; }
    /// <summary>What a bar takes, as an innkeeper's does: planks, pots to drink from, and days of work.</summary>
    public static readonly int PlanksForABar = (int)KitOf(Ware.Plank), PotsForABar = (int)KitOf(Ware.Pot); public static readonly double BarDays = Innkeeping.KitDays;
    /// <summary>Evenings of cheer one person serves in a day, and the ale that goes into one: an innkeeper's measure.</summary>
    public static readonly double CheerADay = Innkeeping.Makes[0].N, AleInCheer = Innkeeping.Takes[0].N / Innkeeping.Makes[0].N;

    public Bar? BarOf(Settler who, Point at) => _bars.Where(b => b.Keeper == who && Map.Distance(b.At, at) < Chest.Near).OrderBy(b => Map.Distance(b.At, at)).FirstOrDefault();
    IEnumerable<Bar> BarsOf(Hostel h) => _bars.Where(b => b.Keeper == h.Keeper && PlaceAt(b.At)?.Id == h.Place);
    /// <summary>What an evening's cheer has lately gone for in that village.</summary>
    public int CheerGoesFor(Settlement s) => Math.Max(1, (int)Math.Round(s.Market.Worth[(int)Ware.Cheer]));
    /// <summary>The ale laid by for a bar: in its keeper's chests a few steps from it.</summary>
    public int AleBy(Bar b) => _chests.Where(c => c.Keeper == b.Keeper && Map.Distance(c.At, b.At) < LogsWithin).Sum(c => c.Has(Ware.Ale));

    /// <summary>Why they cannot build a bar where they stand, in words for them, or null if they can.</summary>
    public string? WhyNoBar(Settler who, Point at)
    {
        if (!_settlers.Contains(who)) return "";
        if (OwnSquare(who, at) is not { } on) return "A bar wants a floor of your own under it. Build something here first (B).";
        if (Furnished(on)) return "Something stands here already.";
        if (PlaceAt(on) is not { } s || s.Market.Seat != s.Id) return "People go for an evening's cheer where the market is held. Nobody would come out here for it.";
        if (who.Has(Ware.Tool) < 1) return "You need a tool to build one.";
        if (who.Has(Ware.Plank) < PlanksForABar || who.Has(Ware.Pot) < PotsForABar) return $"A bar takes {PlanksForABar} planks, and {PotsForABar} pots to drink from.";
        if (who.DayLeft(Day) < 0.05) return "The day is done.";
        return null;
    }
    /// <summary>Lays out a bar where they stand and puts the rest of their day into it. It wants days of work before anything is served over it.</summary>
    public Bar? MakeBar(Settler who, Point at)
    {
        if (WhyNoBar(who, at) != null || OwnSquare(who, at) is not { } on || !who.Spend(Ware.Plank, PlanksForABar)) return null; who.Spend(Ware.Pot, PotsForABar);
        var b = new Bar { Id = _homeIds++, Keeper = who, At = on }; _bars.Add(b); b.Done = Math.Min(BarDays, Strength(who, 1)); who.Touch(); return b;
    }
    /// <summary>Puts what is left of their day into the bar they stand at. Returns the days of work it still wants.</summary>
    public double WorkOnBar(Settler who, Point at) { if (BarOf(who, at) is not { } b) return 0; if (!b.Ready) b.Done = Math.Min(BarDays, b.Done + Strength(who, 1)); who.Touch(); return Math.Max(0, BarDays - b.Done); }
    /// <summary>Takes their bar down. The pots come away whole; two planks are lost to the sawing.</summary>
    public bool BreakUpBar(Settler who, Point at) { if (BarOf(who, at) is not { } b) return false; _bars.Remove(b); b.Serves = false; who.Take(Ware.Plank, PlanksForABar - 2); who.Take(Ware.Pot, PotsForABar); who.Touch(); return true; }

    /// <summary>Their letting in that village, begun if there is none: the same box and the same door for beds and bar.</summary>
    Hostel HostelFor(Settler who, Settlement s)
    {
        var h = _hostels.Find(x => x.Keeper == who && x.Place == s.Id); if (h == null) _hostels.Add(h = new Hostel { Id = _hostelIds++, Keeper = who, Place = s.Id, Asks = GoesFor(s) });
        if (h.CheerAsks == 0) h.CheerAsks = CheerGoesFor(s); return h;
    }
    /// <summary>Begins or stops serving cheer over the bar they stand at. The first time it asks what an evening's cheer goes for there.</summary>
    public bool ServeCheer(Settler who, Point at, bool serve)
    {
        if (BarOf(who, at) is not { } b) return false; if (!serve) { b.Serves = false; who.Touch(); return true; } if (!b.Ready || PlaceAt(b.At) is not { } s || s.Market.Seat != s.Id) return false;
        HostelFor(who, s); b.Serves = true; who.Touch(); return true;
    }
    /// <summary>Sets what an evening's cheer costs at their bar there. Returns the price now.</summary>
    public int SetCheerPrice(Settler who, Point at, int price) { if (HostelAt(who, at) is not { } h) return 0; h.CheerAsks = Math.Clamp(price, 1, 100_000); who.Touch(); return h.CheerAsks; }

    /// <summary>The evenings of cheer their bars there could serve today: what one person serves in a day, as far as the ale laid by goes.</summary>
    public double CheerToServe(Hostel h)
    {
        double ale = 0; bool any = false; foreach (var b in BarsOf(h)) if (b is { Ready: true, Serves: true }) { any = true; ale += AleBy(b); }
        return any ? Math.Max(0, Math.Min(CheerADay, Math.Floor((ale - h.AleOwed) / AleInCheer))) : 0;
    }
    /// <summary>In the morning the cheer that can be served stands on offer with every innkeeper's.</summary>
    void CheerOffer(Hostel h)
    {
        h.CheerOffered = 0; h.Books.Stock[(int)Ware.Cheer] = 0; if (_bars.Count == 0 || !Places[h.Place].Living || !DoorKept(h)) return; double n = CheerToServe(h); if (n < 1) return;
        h.CheerOffered = n; h.Books.Stock[(int)Ware.Cheer] = (float)n; _offers[(int)Ware.Cheer].Add(new Offer { F = h.Books, From = h.Books.Stock, Qty = (float)n, Had = (float)n, Ask = Math.Max(1, h.CheerAsks) });
    }
    /// <summary>The day after: what was served, and the ale it took out of the chests by the bar. Returns words for the keeper, or null if nobody came.</summary>
    string? CheerDay(Hostel h)
    {
        double served = Math.Clamp(h.CheerOffered - h.Books.Stock[(int)Ware.Cheer], 0, h.CheerOffered); h.Books.Stock[(int)Ware.Cheer] = 0; h.CheerOffered = 0; h.ServedLast = served; if (served < 0.01) return null;
        h.Served += served; double owed = h.AleOwed + served * AleInCheer; int draw = (int)Math.Floor(owed), drawn = 0;
        foreach (var b in BarsOf(h)) foreach (var c in _chests) { if (drawn == draw) break; if (c.Keeper != h.Keeper || Map.Distance(c.At, b.At) >= LogsWithin) continue; int n = Math.Min(draw - drawn, c.Has(Ware.Ale)); c.Books.Stock[(int)Ware.Ale] -= n; drawn += n; }
        h.AleOwed = drawn < draw ? 0 : owed - draw; h.AleDrawn += drawn;       // ale taken away during the day cannot be drawn; what was served is served
        return $"Your bar served {served:0.#} {(served is > 0.95 and < 1.05 ? "evening's" : "evenings'")} cheer{(drawn > 0 ? $" out of {drawn} ale" : "")}.";
    }
}
