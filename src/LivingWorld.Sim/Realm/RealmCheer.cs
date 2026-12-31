namespace LivingWorld.Sim;

/// <summary>A bar on a floor of somebody's own, with pots for it: what an innkeeper has. Cheer is served over it out of ale laid by.</summary>
public sealed class Bar
{
    public required int Id { get; init; } public required Settler Keeper { get; set; } public required Point At { get; init; }
    /// <summary>How it was turned when it was put up, in the degrees of the building kit.</summary>
    public int Turn { get; init; }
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
    /// <summary>Evenings served today to people who walked in and paid at the bar, not yet in the reckoning.</summary>
    internal double CheerWalked;
}

public sealed partial class Settler
{
    /// <summary>
    /// How much they feel the want of an evening's cheer. It grows by the day as a villager's does and stops at three; an evening among
    /// people takes one off. Past one, their work goes heavier (<see cref="Realm.Heart"/>).
    /// </summary>
    public double CheerDue { get; internal set; }
    /// <summary>The day they last sat down to an evening's cheer.</summary>
    public int CheeredOn { get; internal set; } = -1;
    /// <summary>Their <see cref="Soul.Habit"/>, as it stood this morning: what it takes off their work.</summary>
    internal double Sodden;
}

/// <summary>An evening's cheer to be had where somebody stands: at a bar somebody keeps, or at a village innkeeper's (then <see cref="Family"/> says whose). Why not, if not.</summary>
public readonly record struct CheerToHave(Bar? Bar, Hostel? Hostel, int Family, int Price, string? Why) { public bool Free => Why == null; }

// Cheer in a house somebody played keeps: the innkeeper's other ware, out of the same ale, over the same sort of bar, to the same people.
public sealed partial class Realm
{
    readonly List<Bar> _bars = new();
    public IReadOnlyList<Bar> Bars => _bars;
    static readonly Livelihood Innkeeping = Callings.Of(Job.Innkeeper)!;
    static double KitOf(Ware w) { foreach (var (k, n) in Innkeeping.Kit) if (k == w) return n; return 0; }
    /// <summary>What a bar takes, as an innkeeper's does: planks, pots to drink from, and days of work.</summary>
    public static readonly int PlanksForABar = (int)KitOf(Ware.Plank);
    // A constant: Lots.Parts reads it, and Realm in turn reads Lots, so a value worked out at the start would have each wait on the other.
    public const int PotsForABar = 8; public static readonly double BarDays = Innkeeping.KitDays;
    /// <summary>Evenings of cheer one person serves in a day, and the ale that goes into one: an innkeeper's measure.</summary>
    public static readonly double CheerADay = Innkeeping.Makes[0].N, AleInCheer = Innkeeping.Takes[0].N / Innkeeping.Makes[0].N;

    public Bar? BarOf(Settler who, Point at) => _bars.Where(b => b.Keeper == who && Map.Distance(b.At, at) < Chest.Near).OrderBy(b => Map.Distance(b.At, at)).FirstOrDefault();
    IEnumerable<Bar> BarsOf(Hostel h) => _bars.Where(b => b.Keeper == h.Keeper && PlaceAt(b.At)?.Id == h.Place);
    /// <summary>What an evening's cheer has lately gone for in that village.</summary>
    public int CheerGoesFor(Settlement s) => CheerAsked(s) is { Count: > 0 } asks ? asks[(asks.Count - 1) / 2] : Math.Max(1, (int)Math.Round(s.Market.Sold[(int)Ware.Cheer] >= 0.5 ? s.Market.Price[(int)Ware.Cheer] : s.Market.Worth[(int)Ware.Cheer]));
    /// <summary>
    /// What the inns that share a place's market ask for an evening today, the cheapest first: what anybody could learn by going round them.
    /// It is often well under what an evening costs to give, since an innkeeper who needs the coin takes what they can get.
    /// </summary>
    public IReadOnlyList<int> CheerAsked(Settlement s)
    {
        int cheer = (int)Ware.Cheer; var asks = new List<int>();
        foreach (var f in Families) if (!f.Gone && f.Ask[cheer] > 0 && Places[f.Place].Market == s.Market && f.Members.Any(i => Souls[i] is { Alive: true, Calling: Job.Innkeeper })) asks.Add(f.Ask[cheer]);
        asks.Sort(); return asks;
    }
    static readonly string[] HouseFirst = { "Red", "White", "Black", "Golden", "Green", "Old", "Blue", "Grey", "Crooked", "Merry", "Silver", "Laughing", "Sleeping", "Brown", "Royal", "Lame" },
        HouseSecond = { "Hart", "Lion", "Bear", "Plough", "Swan", "Oak", "Bell", "Crown", "Boar", "Fox", "Wheatsheaf", "Anchor", "Horseshoe", "Goose", "Lamb", "Stag", "Barrel" };
    /// <summary>What an inn is called: its own name for as long as it stands, out of its number, so no two in a land are alike until there are hundreds.</summary>
    public static string HouseName(Structure w) => $"The {HouseFirst[w.Id * 7 % HouseFirst.Length]} {HouseSecond[w.Id * 13 % HouseSecond.Length]}";
    /// <summary>The inn a household keeps as a house of its own, if it has built or taken on one.</summary>
    public Structure? InnOf(Family f) => Works.Find(w => w.Done && w.Owner == f.Id && w.Plan is "inn" or "waystation");
    /// <summary>The ale laid by for a bar: in its keeper's chests a few steps from it.</summary>
    public int AleBy(Bar b) => _chests.Where(c => c.Keeper == b.Keeper && Map.Distance(c.At, b.At) < LogsWithin).Sum(c => c.Has(Ware.Ale));

    /// <summary>Why they cannot build a bar where they stand, in words for them, or null if they can.</summary>
    public string? WhyNoBar(Settler who, Point at, bool brought = false, int? turn = null)
    {
        if (!_settlers.Contains(who)) return "";
        if (OwnSquare(who, at) is not { } on) return "A bar wants a floor of your own under it. Build something here first (B).";
        if (InDoorway(who, turn == null ? on : at, "bar_counter", turn) is { } why) return why;
        if (turn == null && Furnished(on)) return "Something stands here already.";
        if (PlaceAt(on) is not { } s || s.Market.Seat != s.Id) return "People go for an evening's cheer where the market is held. Nobody would come out here for it.";
        if (!brought && !who.HasTool(Ware.Hammer)) return "You need a hammer to build one.";
        if (!brought && (who.Has(Ware.Plank) < PlanksForABar || who.Has(Ware.Pot) < PotsForABar)) return $"A bar takes {PlanksForABar} planks, and {PotsForABar} pots to drink from.";
        if (who.DayLeft(Day) < 0.05) return "You are exhausted.";
        return null;
    }
    /// <summary>Lays out a bar where they stand and puts the rest of their day into it. It wants days of work before anything is served over it.</summary>
    public Bar? MakeBar(Settler who, Point at, bool brought = false, int? turn = null)
    {
        if (WhyNoBar(who, at, brought, turn) != null || OwnSquare(who, at) is not { } on || !brought && !who.Spend(Ware.Plank, PlanksForABar)) return null; if (!brought) who.Spend(Ware.Pot, PotsForABar);
        var b = new Bar { Id = _homeIds++, Keeper = who, At = turn == null ? on : at, Turn = turn ?? 0 }; _bars.Add(b); b.Done = Math.Min(BarDays, Strength(who, Settler.ADay, Ware.Hammer)); who.Touch(); return b;
    }
    /// <summary>Puts what is left of their day into the bar they stand at. Returns the days of work it still wants.</summary>
    public double WorkOnBar(Settler who, Point at) { if (BarOf(who, at) is not { } b) return 0; if (!b.Ready) b.Done = Math.Min(BarDays, b.Done + Strength(who, Settler.ADay, Ware.Hammer)); who.Touch(); return Math.Max(0, BarDays - b.Done); }
    /// <summary>Takes their bar down. The pots come away whole; two planks are lost to the sawing.</summary>
    public bool BreakUpBar(Settler who, Point at) { if (BarOf(who, at) is not { } b) return false; _bars.Remove(b); b.Serves = false; Give(who, at, Ware.Plank, PlanksForABar - 2); Give(who, at, Ware.Pot, PotsForABar); who.Touch(); return true; }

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

    // ---- the want of it, and having it ----

    /// <summary>The evenings of cheer an adult comes to want in a day, by how sociable they are: the villagers' measure.</summary>
    internal static double CheerWanted(double sociable) => 0.02 + 0.12 * sociable;
    /// <summary>What somebody played comes to want in a day: a villager's of a middling nature. And where the want stops growing, as a villager's does.</summary>
    public static readonly double CheerWantedADay = CheerWanted(0.5); public const double CheerDueAtMost = 3;
    /// <summary>How much of their work is lost to a heavy heart at the most, when they have gone without for as long as it can be felt.</summary>
    const double Heavy = 0.1;
    /// <summary>What part of their strength they put into work: all of it until they feel the want of company, less as it grows.</summary>
    public static double Heart(Settler who) => (1 - Heavy * Math.Clamp((who.CheerDue - 1) / (CheerDueAtMost - 1), 0, 1)) * (1 - 0.3 * who.Sodden);
    /// <summary>A day without: the want grows. Whoever nobody plays, or whose whereabouts nobody has told, looks after themselves.</summary>
    void Longs(Settler who) { who.Sodden = PersonOf(who)?.Habit ?? 0; if (who.Lodges || who.Stood == null) { who.CheerDue = 0; return; } who.CheerDue = Math.Min(CheerDueAtMost, who.CheerDue + CheerWantedADay); }

    /// <summary>Ale by their serving bars that is not spoken for by what was served today.</summary>
    double AleLeft(Hostel h) { double ale = 0; foreach (var b in BarsOf(h)) if (b is { Ready: true, Serves: true }) ale += AleBy(b); return ale - h.AleOwed - (ServedToday(h) + h.CheerWalked) * AleInCheer; }
    double ServedToday(Hostel h) => Math.Clamp(h.CheerOffered - h.Books.Stock[(int)Ware.Cheer], 0, h.CheerOffered);
    /// <summary>
    /// An evening's cheer to be had where they stand: over a bar somebody else keeps, a few steps off, or else at the nearest village
    /// innkeeper's within <see cref="HomeWithin"/> metres, who serves as long as they have ale. Null if there is neither. <c>Why</c> says why not, if not.
    /// </summary>
    public CheerToHave? CheerAt(Settler guest, Point at)
    {
        if (!_settlers.Contains(guest)) return null; string? had = null;     // an inn is a public house: a drink is bought by the mug, as many as they like
        var b = _bars.Where(b => b.Keeper != guest && b.Ready && Map.Distance(b.At, at) < Chest.Near).OrderBy(b => Map.Distance(b.At, at)).FirstOrDefault();
        if (b != null && PlaceAt(b.At) is { } s && _hostels.Find(x => x.Keeper == b.Keeper && x.Place == s.Id) is { } h)
        {
            string? why = had ?? (!b.Serves ? "Nothing is served here now." : !DoorKept(h) ? "Nobody is here to serve you." : AleLeft(h) < AleInCheer ? "The ale has run out."
                : guest.Coins < h.CheerAsks ? $"A mug of ale is {h.CheerAsks} coins." : null);
            return new(b, h, -1, h.CheerAsks, why);
        }
        if (PlaceAt(at, 400) is not { } v) return null; Family? inn = null; double near = HomeWithin;
        foreach (int i in v.Families) { var f = Families[i]; if (f.Gone || !f.Members.Exists(k => Souls[k].Calling == Job.Innkeeper) || Math.Min(Map.Distance(HomeOf(f), at), Works.Where(w => w.Done && w.Owner == f.Id && w.Plan is "inn" or "waystation").Select(w => Map.Distance(w.Place.At, at)).DefaultIfEmpty(1e9).Min()) is var far && far >= near) continue; near = far; inn = f; }       // at their door, or in the inn they keep
        if (inn == null) return null; var m = Places[v.Market.Seat].Market; int price = Math.Max(1, (int)Math.Ceiling(Math.Max(inn.Ask[(int)Ware.Cheer], m.Price[(int)Ware.Cheer])));
        string? no = had ?? (Shuns(inn, guest) ? "They will not serve you." : inn.Stock[(int)Ware.Ale] < AleInCheer ? "Their ale has run out." : guest.Coins < price ? $"A mug of ale is {price} coins." : null);
        return new(null, null, inn.Id, price, no);
    }
    /// <summary>
    /// Sits down to an evening's cheer where they stand, at the price they were shown: refused if it has changed since. The coin goes into the
    /// keeper's box or to the innkeeper, less the village's dues, as a villager's does, and the ale comes out of theirs. One evening a day.
    /// </summary>
    public bool TakeCheer(Settler guest, Point at, int price)
    {
        if (CheerAt(guest, at) is not { Why: null } o || o.Price != price || guest.Coins < price) return false;
        if (o.Hostel is { } h) { var s = Places[Places[h.Place].Market.Seat]; guest.Pay(-price); long got = Levy(s, price); h.Books.Coins += got; h.Books.Took += got; s.Market.SoldToday[(int)Ware.Cheer]++; s.Market.PaidToday[(int)Ware.Cheer] += price; h.CheerWalked += 1; h.Keeper.Touch(); }
        else { var f = Families[o.Family]; var s = Places[Places[f.Place].Market.Seat]; guest.Pay(-price); long got = Levy(s, price); f.Coins += got; f.Took += got; Serve(f, Ware.Cheer, 1); s.Market.SoldToday[(int)Ware.Cheer]++; s.Market.PaidToday[(int)Ware.Cheer] += price; Know(guest, f.Id); }
        /* the first mug of the day is the evening out; more do not mend the heart further */ if (guest.CheeredOn != Day) guest.CheerDue = Math.Max(0, guest.CheerDue - 1); guest.CheeredOn = Day; if (PersonOf(guest) is { } drinker) Swallows(drinker, 1); guest.Touch(); return true;
    }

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
    /// <summary>Cheer stood on offer all day and nobody sat down. The keeper hears what anybody in the village could tell them: what an evening goes for there, or that few go out at all.</summary>
    string NobodyCame(Hostel h)
    {
        var m = Places[h.Place].Market; int cheer = (int)Ware.Cheer; string seat = Places[m.Seat].Name; var asked = CheerAsked(Places[h.Place]); int goes = CheerGoesFor(Places[h.Place]);
        // People look in at two or three houses and sit down in the cheapest, so it is the others' asking that tells why nobody came.
        return m.Sold[cheer] < 0.5 ? $"Nobody came to your bar. Hardly anybody round {seat} goes out of an evening these days."
            : asked.Count > 0 && asked[0] < h.CheerAsks ? $"Nobody came to your bar. {(asked.Count == 1 ? $"The inn round {seat} asks {asked[0]}" : asked[0] == asked[^1] ? $"The inns round {seat} ask {asked[0]}" : $"The inns round {seat} ask {asked[0]} to {asked[^1]}")} for an evening; you ask {h.CheerAsks}."
            : asked.Count == 0 && goes < h.CheerAsks ? $"Nobody came to your bar. An evening goes for about {goes} round {seat}; you ask {h.CheerAsks}."
            : "Nobody came to your bar today.";
    }
    /// <summary>The day after: what was served, and the ale it took out of the chests by the bar. Returns words for the keeper, or null if nothing stood on offer.</summary>
    string? CheerDay(Hostel h)
    {
        double served = ServedToday(h) + h.CheerWalked, offered = h.CheerOffered; h.Books.Stock[(int)Ware.Cheer] = 0; h.CheerOffered = 0; h.CheerWalked = 0; h.ServedLast = served;
        if (served < 0.01) return offered < 1 ? null : NobodyCame(h);
        h.Served += served; double owed = h.AleOwed + served * AleInCheer; int draw = (int)Math.Floor(owed), drawn = 0;
        foreach (var b in BarsOf(h)) foreach (var c in _chests) { if (drawn == draw) break; if (c.Keeper != h.Keeper || Map.Distance(c.At, b.At) >= LogsWithin) continue; int n = Math.Min(draw - drawn, c.Has(Ware.Ale)); c.Books.Stock[(int)Ware.Ale] -= n; drawn += n; }
        h.AleOwed = drawn < draw ? 0 : owed - draw; h.AleDrawn += drawn;       // ale taken away during the day cannot be drawn; what was served is served
        return $"Your bar served {served:0.#} {(served is > 0.95 and < 1.05 ? "evening's" : "evenings'")} cheer{(drawn > 0 ? $" out of {drawn} ale" : "")}.";
    }
}
