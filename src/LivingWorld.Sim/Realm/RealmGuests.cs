namespace LivingWorld.Sim;

/// <summary>The letting of one keeper's beds in one village: what a night costs, who opens the door, and the box the coin goes into.</summary>
public sealed partial class Hostel
{
    public required int Id { get; init; } public required Settler Keeper { get; set; } public required int Place { get; init; }
    internal readonly Family Books = new() { Id = -1 };
    /// <summary>What lies in the box, and what came into it in the last day.</summary>
    public long Till => Books.Coins; public long TookToday { get; internal set; }
    /// <summary>What a bed costs a night.</summary>
    public int Asks { get; internal set; }
    /// <summary>Whoever is paid to keep the house while the keeper is away, or -1, and what they asked for a day.</summary>
    public int Host { get; internal set; } = -1; public int Wage { get; internal set; }
    /// <summary>Beds put before travellers this morning, guests last night, and guests since the first.</summary>
    public int Offered { get; internal set; } public int LastNight { get; internal set; } public int Guests { get; internal set; }
    /// <summary>The nights' lodging those beds came to this morning: a bed counts for as much of a night as its room shelters (<see cref="Realm.Shelters"/>).</summary>
    public double Lodging { get; internal set; }
    /// <summary>What happened last, in words for the keeper, and the day it did.</summary>
    public string Word { get; internal set; } = ""; public int WordOn { get; internal set; } = -1;
    /// <summary>Guests who took a bed themselves and slept in it tonight; counted with the travellers when the night is reckoned.</summary>
    internal int Walked;
}
/// <summary>A let bed as somebody who might sleep in it finds it: whose letting, the price of a night, and why it cannot be had tonight, or null if it can.</summary>
public readonly record struct BedToHave(Berth Bed, Hostel Hostel, int Price, string? Why) { public bool Free => Why == null; }

public sealed partial class Settler
{
    /// <summary>The letting (<see cref="Hostel.Id"/>) under whose roof they slept last night in a bed they paid for, or -1.</summary>
    public int SleptUnder { get; internal set; } = -1;
}

public sealed partial class Berth
{
    /// <summary>True if it is kept for travellers who pay. Its keeper does not sleep in it.</summary>
    public bool Let { get; internal set; }
    /// <summary>Somebody who has paid for it themselves, the day they did (it is theirs for that night only), what they paid and what of it reached the box.</summary>
    public Settler? Guest { get; internal set; } public int GuestOn { get; internal set; } = -1; public int GuestPaid { get; internal set; } public long GuestGot { get; internal set; }
}

// Beds let by the night: travellers who need one away from home choose among every bed on offer in the village, a player's with the innkeepers'.
public sealed partial class Realm
{
    readonly List<Hostel> _hostels = new(); int _hostelIds;
    public IReadOnlyList<Hostel> Hostels => _hostels;
    /// <summary>How near a bed its keeper must have been since yesterday to open the door themselves.</summary>
    public const double OpensWithin = 60;

    /// <summary>The letting their bed here belongs to, if they have let any in that village.</summary>
    public Hostel? HostelAt(Settler who, Point at) => (BedOf(who, at)?.At ?? BarOf(who, at)?.At) is { } p && PlaceAt(p) is { } s ? _hostels.Find(h => h.Keeper == who && h.Place == s.Id) : null;
    IEnumerable<Berth> BedsOf(Hostel h) => _berths.Where(b => b.Keeper == h.Keeper && b.Let && PlaceAt(b.At)?.Id == h.Place);
    public Point? HostPost(int id)
    {
        if (_hostels.Find(h => h.Host == id) is not { } h) return null;
        return BarsOf(h).FirstOrDefault(b => b.Serves)?.At ?? BedsOf(h).FirstOrDefault()?.At;
    }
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
        if (BedOf(who, at) is not { } b) return false; if (!let) { if (!GivesBack(b)) return false; b.Let = false; who.Touch(); return true; } if (WhyNotLet(who, at) != null || PlaceAt(b.At) is not { } s) return false;
        HostelFor(who, s); b.Let = true; who.Touch(); return true;
    }
    /// <summary>What a night in a bed has lately gone for in that village: what travellers are used to paying, not what is asked. Never more than a bed is reckoned worth there, which is what holds where none has been let for long.</summary>
    public int GoesFor(Settlement s) => Math.Max(1, (int)Math.Round(Math.Min(s.Market.Price[(int)Ware.Lodging], s.Market.Worth[(int)Ware.Lodging])));
    /// <summary>Sets what a night costs in their beds there. Returns the price now.</summary>
    public int SetBedPrice(Settler who, Point at, int price) { if (HostelAt(who, at) is not { } h) return 0; h.Asks = Math.Clamp(price, 1, 100_000); who.Touch(); return h.Asks; }
    /// <summary>What somebody there would ask for a day of keeping the house.</summary>
    public int HostAsks(Hostel h) => ClerkAsks(Places[h.Place]);
    /// <summary>Hires somebody of the village who could do with the work to open the door and see to the guests. False if nobody will.</summary>
    public bool HireHost(Settler who, Point at) => HostelAt(who, at) is { } h && HireHost(h, -1);
    bool HireHost(Hostel h, int soul)
    {
        if (h.Host >= 0) return false; var who = h.Keeper; var p = WouldMind(Places[h.Place], who).FirstOrDefault(p => soul < 0 || p.Id == soul);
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
        return k.SleptHomeOn >= Day - 1 && SleepsAt(k) is { } own && PlaceAt(own.At)?.Id == h.Place || k.Stood is { } at && k.StoodOn >= Day - 1 && (BedsOf(h).Any(b => Map.Distance(b.At, at) < OpensWithin) || BarsOf(h).Any(b => Map.Distance(b.At, at) < OpensWithin));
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
            if (HearthBy(b) is { } lit && lit.Until >= Hours(27)) { fires.Add((b, 0)); beds.Add(b); continue; }      // a hearth that will burn the night through wants nothing more
            int need = LogsANight(b), have = 0; var by = _chests.Where(c => c.Keeper == h.Keeper && Map.Distance(c.At, b.At) < LogsWithin).ToList();
            foreach (var c in by) have += left.TryGetValue(c, out int n) ? n : left[c] = c.Has(Ware.Log); if (have < need) continue;
            int take = need; foreach (var c in by) { int n = Math.Min(take, left[c]); left[c] -= n; take -= n; }
            fires.Add((b, need)); beds.Add(b);
        }
        return (beds, fires);
    }
    /// <summary>How many of their let beds there could take a guest tonight.</summary>
    public int BedsFit(Hostel h) => Fit(h).Beds.Count;

    // ---- a guest who walks in ----

    /// <summary>True if somebody has paid for that bed for tonight.</summary>
    bool Spoken(Berth b) => b.Guest != null && b.GuestOn == Day;
    /// <summary>Beds of that letting travellers took at this morning's market, for tonight.</summary>
    int Promised(Hostel h) => Math.Clamp((int)Math.Ceiling(h.Lodging - h.Books.Stock[(int)Ware.Lodging] - 0.05), 0, h.Offered);
    /// <summary>
    /// How much of a night's lodging a let bed is to a traveller, 0 to 1: as much as its room is shut by walls and roof
    /// (<see cref="Walled"/>). A bed with nothing round or over it is no lodging; they can lie under the sky for nothing. Where the builder
    /// has not said what is roofed, a bed counts whole, as it did.
    /// </summary>
    public double Shelters(Berth b) => SteadOf(b.Keeper) is not { } st ? 0 : st is { Said: true, RoofSaid: true } ? Walled(b.Keeper, b.At) : 1;
    /// <summary>
    /// The let bed of somebody else they stand at, and whether it can be had tonight: a bed must be free of travellers and of others who paid,
    /// somebody must be there to open the door, and in winter there must be logs for its fire. Null where there is none within reach.
    /// </summary>
    public BedToHave? LetBedAt(Settler guest, Point at)
    {
        var b = _berths.Where(b => b.Let && b.Keeper != guest && Map.Distance(b.At, at) < Chest.Near).OrderBy(b => Map.Distance(b.At, at)).FirstOrDefault(); if (b == null || PlaceAt(b.At) is not { } s || _hostels.Find(x => x.Keeper == b.Keeper && x.Place == s.Id) is not { } h) return null;
        string? why = null; var fit = Fit(h).Beds;
        if (!_settlers.Contains(guest)) why = "";
        else if (Spoken(b)) why = b.Guest == guest ? "It is yours for tonight." : "Somebody has paid for this bed tonight.";
        else if (_berths.Exists(o => o.Guest == guest && Spoken(o))) why = "You have paid for a bed tonight already.";
        else if (!DoorKept(h)) why = "Nobody is here to let you in.";
        else if (!fit.Contains(b)) why = "There are no logs laid by for a fire. Nobody would sleep here in this cold.";
        else if (fit.Count - Promised(h) - fit.Count(Spoken) < 1) why = "Every bed here is taken tonight.";
        else if (guest.Coins < h.Asks) why = $"A night is {h.Asks} coins.";
        return new BedToHave(b, h, h.Asks, why);
    }
    /// <summary>
    /// Pays for tonight in the let bed they stand at, at the price they were shown: refused if it has changed since. The coin goes into the
    /// keeper's box, less the village's dues, as a traveller's does. It is theirs for this one night.
    /// </summary>
    public bool TakeLetBed(Settler guest, Point at, int price)
    {
        if (LetBedAt(guest, at) is not { Why: null } o || o.Price != price || guest.Coins < price) return false; var (b, h) = (o.Bed, o.Hostel); var s = Places[Places[h.Place].Market.Seat];
        guest.Pay(-price); long got = Levy(s, price); h.Books.Coins += got; h.Books.Took += got; s.Market.SoldToday[(int)Ware.Lodging]++; s.Market.PaidToday[(int)Ware.Lodging] += price;
        b.Guest = guest; b.GuestOn = Day; b.GuestPaid = price; b.GuestGot = got; guest.Touch(); h.Keeper.Touch(); return true;
    }
    /// <summary>
    /// Before a bed somebody has paid for tonight is taken back or apart, they get their coin again: out of the box, then out of the keeper's
    /// purse, and the dues from the village. False, and nothing moves, if the keeper cannot make it good.
    /// </summary>
    bool GivesBack(Berth b)
    {
        if (!Spoken(b)) { b.Guest = null; return true; } var guest = b.Guest!; var h = PlaceAt(b.At) is { } at ? _hostels.Find(x => x.Keeper == b.Keeper && x.Place == at.Id) : null; long box = h?.Books.Coins ?? 0;
        if (box + b.Keeper.Coins < b.GuestGot) return false; long fromBox = Math.Min(box, b.GuestGot); if (h != null) { h.Books.Coins -= fromBox; h.Books.Took = Math.Max(0, h.Books.Took - fromBox); } b.Keeper.Pay(-(b.GuestGot - fromBox));
        long dues = b.GuestPaid - b.GuestGot; if (h != null) { var s = Places[Places[h.Place].Market.Seat]; dues = Math.Min(dues, s.Treasury); s.Treasury -= dues; } else dues = 0;
        guest.Pay(b.GuestGot + dues); guest.Touch(); b.Guest = null; return true;
    }
    /// <summary>
    /// The night of somebody who paid for a let bed. Near it when night comes, or away from the game, they sleep in it: it mends as any bed, and in
    /// winter is warm if its fire can be fed. Elsewhere the bed stood empty and the coin is the keeper's all the same. True if they slept there.
    /// </summary>
    bool SleepsAsGuest(Settler who)
    {
        var b = _berths.Find(b => b.Guest == who); if (b == null) return false; bool tonight = b.GuestOn == Day; b.Guest = null; if (!tonight) return false;
        var h = PlaceAt(b.At) is { } s ? _hostels.Find(x => x.Keeper == b.Keeper && x.Place == s.Id) : null; if (h == null) return false;
        if (!who.Lodges && !(who.Stood is { } at && Map.Distance(at, b.At) < HomeWithin)) return false;
        h.Walked++; who.SleptUnder = h.Id; if (who.Lodges) return true; bool warm = Season != 3 || Fit(h).Beds.Contains(b) || b.Keeper.SleptHomeOn == Day && b.Keeper.Slept == Night.Home && SleepsAt(b.Keeper) is { } own && Map.Distance(own.At, b.At) < LogsWithin;
        if (warm) { who.Slept = Night.Bed; who.NightWord = $"You slept in the bed you paid for. {b.GuestPaid} coins."; if (who.DaysHungry == 0) who.Restore(Math.Min(100, who.Health + BedMends)); }
        else { who.Slept = Night.Cold; who.Weaken((int)Math.Round(ColdBites * (1 - WallsKeepOff * Walled(b.Keeper, b.At))), ColdLeaves); who.NightWord = "You had paid for the bed, but nobody had laid logs by, and the cold got in."; }
        who.Touch(); return true;
    }

    /// <summary>In the morning the beds that are fit and have somebody to open the door stand on offer with every other bed in the village.</summary>
    void GuestBeds(Market m)
    {
        foreach (var h in _hostels)
        {
            if (h.Place != m.Seat) continue; CheerOffer(h); h.Offered = 0; h.Books.Stock[(int)Ware.Lodging] = 0; h.Lodging = 0; if (!Places[h.Place].Living || !DoorKept(h)) continue; var fit = Fit(h).Beds; int n = fit.Count; if (n == 0) continue;
            double nights = 0; bool whole = true; foreach (var b in fit) { double part = Shelters(b); nights += part; if (part < 1) whole = false; } if (whole) nights = n; if (nights < 0.05) continue;
            float put = (float)nights; h.Offered = n; h.Lodging = put; h.Books.Stock[(int)Ware.Lodging] = put; _offers[(int)Ware.Lodging].Add(new Offer { F = h.Books, From = h.Books.Stock, Qty = put, Had = put, Ask = Math.Max(1, h.Asks) });
        }
    }
    /// <summary>The night after: who came, what was burnt for them, and the host's day paid out of the box.</summary>
    void GuestsDay()
    {
        for (int i = _hostels.Count - 1; i >= 0; i--)
        {
            var h = _hostels[i]; int came = Promised(h) + h.Walked; h.Walked = 0;      // a bed taken for part of a night is a guest all the same; one who walked in reads like any other h.Books.Stock[(int)Ware.Lodging] = 0; h.Offered = 0;
            string? bar = CheerDay(h); h.LastNight = came; h.Guests += came; h.TookToday = h.Books.Took; h.Books.Took = 0; int burnt = 0;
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
            if (came > 0 || bar != null)
            {
                string beds = came > 0 ? $"{(came == 1 ? "A traveller" : $"{came} travellers")} slept under your roof.{(burnt > 0 ? $" {(burnt == 1 ? "One log" : $"{burnt} logs")} went on the fire for them." : "")}" : "";
                h.Word = $"{beds}{(beds != "" && bar != null ? " " : "")}{bar}{(h.TookToday > 0 ? $" {h.TookToday} coins came into the box." : "")}"; h.WordOn = Day; h.Keeper.Touch();
            }
            if (h.Host >= 0)
            {
                var p = Souls[h.Host]; var f = Families[p.Family];
                if (!p.Alive || f.Place != h.Place || !Places[h.Place].Living) { h.Host = -1; h.Word = "Whoever kept your house is not there any more."; h.WordOn = Day; h.Keeper.Touch(); }
                else if (h.Books.Coins < h.Wage) { h.Host = -1; h.Word = $"There were not {h.Wage} coins in the box for {p.Name}'s day. They have gone home."; h.WordOn = Day; h.Keeper.Touch(); }
                else { h.Books.Coins -= h.Wage; f.Coins += h.Wage; f.Took += h.Wage; }
            }
            if (h.Host < 0 && h.Books.Coins == 0 && !BedsOf(h).Any() && !BarsOf(h).Any() && !_berths.Exists(b => b.Guest != null && b.Keeper == h.Keeper)) _hostels.RemoveAt(i);
        }
    }
}
