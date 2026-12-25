namespace LivingWorld.Sim;

/// <summary>The letting of one keeper's beds in one village: what a night costs, who opens the door, and the box the coin goes into.</summary>
public sealed class Hostel
{
    public required int Id { get; init; } public required Settler Keeper { get; init; } public required int Place { get; init; }
    internal readonly Family Books = new() { Id = -1 };
    /// <summary>What lies in the box, and what came into it in the last day.</summary>
    public long Till => Books.Coins; public long TookToday { get; internal set; }
    /// <summary>What a bed costs a night.</summary>
    public int Asks { get; internal set; }
    /// <summary>Whoever is paid to keep the house while the keeper is away, or -1, and what they asked for a day.</summary>
    public int Host { get; internal set; } = -1; public int Wage { get; internal set; }
    /// <summary>Beds put before travellers this morning, guests last night, and guests since the first.</summary>
    public int Offered { get; internal set; } public int LastNight { get; internal set; } public int Guests { get; internal set; }
    /// <summary>What happened last, in words for the keeper, and the day it did.</summary>
    public string Word { get; internal set; } = ""; public int WordOn { get; internal set; } = -1;
}

public sealed partial class Berth
{
    /// <summary>True if it is kept for travellers who pay. Its keeper does not sleep in it.</summary>
    public bool Let { get; internal set; }
}

// Beds let by the night: travellers who need one away from home choose among every bed on offer in the village, a player's with the innkeepers'.
public sealed partial class Realm
{
    readonly List<Hostel> _hostels = new(); int _hostelIds;
    public IReadOnlyList<Hostel> Hostels => _hostels;
    /// <summary>How near a bed its keeper must have been since yesterday to open the door themselves.</summary>
    public const double OpensWithin = 60;

    /// <summary>The letting their bed here belongs to, if they have let any in that village.</summary>
    public Hostel? HostelAt(Settler who, Point at) => BedOf(who, at) is { } b && PlaceAt(b.At) is { } s ? _hostels.Find(h => h.Keeper == who && h.Place == s.Id) : null;
    IEnumerable<Berth> BedsOf(Hostel h) => _berths.Where(b => b.Keeper == h.Keeper && b.Let && PlaceAt(b.At)?.Id == h.Place);
    public int BedsLet(Hostel h) => BedsOf(h).Count();
    /// <summary>True if that person keeps somebody's stall or house for pay.</summary>
    bool KeepsFor(int soul) => _booths.Exists(b => b.Clerk == soul) || _hostels.Exists(h => h.Host == soul);

    /// <summary>Why the bed they stand at cannot be let, in words for them, or null if it can.</summary>
    public string? WhyNotLet(Settler who, Point at)
    {
        if (!_settlers.Contains(who)) return ""; if (BedOf(who, at) is not { } b) return "There is no bed of yours here.";
        if (PlaceAt(b.At) is not { } s) return "No traveller would look for a bed out here. They ask in a village.";
        if (s.Market.Seat != s.Id) return $"Travellers stop where the market is held, and {s.Name} has none. They would not find a bed here.";
        return null;
    }
    /// <summary>Puts the bed they stand at before travellers, or takes it back for themselves. The first bed let in a village asks what a bed goes for there.</summary>
    public bool LetBed(Settler who, Point at, bool let)
    {
        if (BedOf(who, at) is not { } b) return false; if (!let) { b.Let = false; who.Touch(); return true; } if (WhyNotLet(who, at) != null || PlaceAt(b.At) is not { } s) return false;
        var h = _hostels.Find(x => x.Keeper == who && x.Place == s.Id); if (h == null) _hostels.Add(h = new Hostel { Id = _hostelIds++, Keeper = who, Place = s.Id, Asks = GoesFor(s) });
        b.Let = true; who.Touch(); return true;
    }
    /// <summary>What a night in a bed has lately gone for in that village: what travellers are used to paying, not what is asked.</summary>
    public int GoesFor(Settlement s) => Math.Max(1, (int)Math.Round(s.Market.Worth[(int)Ware.Lodging]));
    /// <summary>Sets what a night costs in their beds there. Returns the price now.</summary>
    public int SetBedPrice(Settler who, Point at, int price) { if (HostelAt(who, at) is not { } h) return 0; h.Asks = Math.Clamp(price, 1, 100_000); who.Touch(); return h.Asks; }
    /// <summary>What somebody there would ask for a day of keeping the house.</summary>
    public int HostAsks(Hostel h) => ClerkAsks(Places[h.Place]);
    /// <summary>Hires somebody of the village who could do with the work to open the door and see to the guests. False if nobody will.</summary>
    public bool HireHost(Settler who, Point at)
    {
        if (HostelAt(who, at) is not { Host: < 0 } h) return false; var s = Places[h.Place];
        var p = Able(s).Where(p => p.Calling is not Job.Guard && !Shuns(Families[p.Family], who) && Families[p.Family].Trip?.Who != p.Id && Callings.Of(p.Calling) is not { Craft: true } && !KeepsFor(p.Id)).OrderBy(Asks).FirstOrDefault();
        if (p == null) return false; h.Host = p.Id; h.Wage = (int)Math.Ceiling(Asks(p)); p.Doing = Doing.Work; Know(who, p.Family); who.Touch(); return true;
    }
    public bool SendHostHome(Settler who, Point at) { if (HostelAt(who, at) is not { Host: >= 0 } h) return false; h.Host = -1; who.Touch(); return true; }
    /// <summary>Coins into the box (to pay a host from) or out of it, at one of their beds there. Returns what moved.</summary>
    public long MoveTakings(Settler who, Point at, long into)
    {
        if (HostelAt(who, at) is not { } h) return 0; long n = into >= 0 ? Math.Min(into, who.Coins) : -Math.Min(-into, h.Books.Coins); if (n == 0) return 0;
        who.Pay(-n); h.Books.Coins += n; who.Touch(); return n;
    }

    /// <summary>True if somebody is there to open the door: a host who is paid for it, or the keeper, seen by a bed or asleep at home since yesterday.</summary>
    public bool DoorKept(Hostel h)
    {
        if (h.Host >= 0 && Souls[h.Host] is { Alive: true, Sick: false } p && Families[p.Family].Place == h.Place) return true; var k = h.Keeper; if (k.Lodges) return false;
        return k.SleptHomeOn >= Day - 1 && SleepsAt(k) is { } own && PlaceAt(own.At)?.Id == h.Place || k.Stood is { } at && k.StoodOn >= Day - 1 && BedsOf(h).Any(b => Map.Distance(b.At, at) < OpensWithin);
    }
    /// <summary>
    /// The let beds that can be slept in tonight, and the logs it takes. Out of winter all of them. In winter a bed needs a fire: one fire does for
    /// every bed a few steps round it, and its logs must lie in the keeper's chests by the bed, since a guest does not go looking.
    /// </summary>
    (List<Berth> Beds, List<(Berth By, int Logs)> Fires) Fit(Hostel h)
    {
        var beds = new List<Berth>(); var fires = new List<(Berth, int)>(); var left = new Dictionary<Chest, int>();
        foreach (var b in BedsOf(h).OrderBy(b => b.Id))
        {
            if (Season != 3 || fires.Exists(f => Map.Distance(f.Item1.At, b.At) < LogsWithin)) { beds.Add(b); continue; }
            int need = LogsANight(b), have = 0; var by = _chests.Where(c => c.Keeper == h.Keeper && Map.Distance(c.At, b.At) < LogsWithin).ToList();
            foreach (var c in by) have += left.TryGetValue(c, out int n) ? n : left[c] = c.Has(Ware.Log); if (have < need) continue;
            int take = need; foreach (var c in by) { int n = Math.Min(take, left[c]); left[c] -= n; take -= n; }
            fires.Add((b, need)); beds.Add(b);
        }
        return (beds, fires);
    }
    /// <summary>How many of their let beds there could take a guest tonight.</summary>
    public int BedsFit(Hostel h) => Fit(h).Beds.Count;

    /// <summary>In the morning the beds that are fit and have somebody to open the door stand on offer with every other bed in the village.</summary>
    void GuestBeds(Market m)
    {
        foreach (var h in _hostels)
        {
            if (h.Place != m.Seat) continue; h.Offered = 0; h.Books.Stock[(int)Ware.Lodging] = 0; if (!Places[h.Place].Living || !DoorKept(h)) continue; int n = BedsFit(h); if (n == 0) continue;
            h.Offered = n; h.Books.Stock[(int)Ware.Lodging] = n; _offers[(int)Ware.Lodging].Add(new Offer { F = h.Books, From = h.Books.Stock, Qty = n, Had = n, Ask = Math.Max(1, h.Asks) });
        }
    }
    /// <summary>The night after: who came, what was burnt for them, and the host's day paid out of the box.</summary>
    void GuestsDay()
    {
        for (int i = _hostels.Count - 1; i >= 0; i--)
        {
            var h = _hostels[i]; int came = Math.Clamp((int)Math.Ceiling(h.Offered - h.Books.Stock[(int)Ware.Lodging] - 0.05), 0, h.Offered);       // a bed taken for part of a night is a guest all the same h.Books.Stock[(int)Ware.Lodging] = 0; h.Offered = 0;
            h.LastNight = came; h.Guests += came; h.TookToday = h.Books.Took; h.Books.Took = 0; int burnt = 0;
            if (came > 0 && Season == 3)
            {
                var (beds, fires) = Fit(h); var used = beds.Take(came).ToList(); var k = h.Keeper;
                var own = !k.Lodges && k.SleptHomeOn == Day && k.Slept == Night.Home ? SleepsAt(k) : null;       // the keeper's own fire tonight does for the beds round it
                foreach (var (by, logs) in fires)
                {
                    if (!used.Exists(b => Map.Distance(b.At, by.At) < LogsWithin) || own != null && Map.Distance(own.At, by.At) < LogsWithin) continue; int take = logs; burnt += logs; if (HearthBy(by) is { } hearth) hearth.LitOn = Day;
                    foreach (var c in _chests) { if (take == 0) break; if (c.Keeper != h.Keeper || Map.Distance(c.At, by.At) >= LogsWithin) continue; int n = Math.Min(take, c.Has(Ware.Log)); c.Books.Stock[(int)Ware.Log] -= n; take -= n; }
                }
            }
            if (came > 0) { h.Word = $"{(came == 1 ? "A traveller" : $"{came} travellers")} slept under your roof and left {h.TookToday} coins in the box.{(burnt > 0 ? $" {(burnt == 1 ? "One log" : $"{burnt} logs")} went on the fire for them." : "")}"; h.WordOn = Day; h.Keeper.Touch(); }
            if (h.Host >= 0)
            {
                var p = Souls[h.Host]; var f = Families[p.Family];
                if (!p.Alive || f.Place != h.Place || !Places[h.Place].Living) { h.Host = -1; h.Word = "Whoever kept your house is not there any more."; h.WordOn = Day; h.Keeper.Touch(); }
                else if (h.Books.Coins < h.Wage) { h.Host = -1; h.Word = $"There were not {h.Wage} coins in the box for {p.Name}'s day. They have gone home."; h.WordOn = Day; h.Keeper.Touch(); }
                else { h.Books.Coins -= h.Wage; f.Coins += h.Wage; f.Took += h.Wage; }
            }
            if (h.Host < 0 && h.Books.Coins == 0 && !BedsOf(h).Any()) _hostels.RemoveAt(i);
        }
    }
}
