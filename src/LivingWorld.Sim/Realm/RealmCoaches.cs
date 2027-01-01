namespace LivingWorld.Sim;

/// <summary>Why somebody goes to another market's villages: to see their own people, to buy or sell what is better bought or sold there, or to a healer.</summary>
public enum Reason : byte { Kin, Trade, Healer }

/// <summary>Somebody away from home, or about to be, who has no cart on the road: on foot, or in a coach.</summary>
public sealed class Wayfarer
{
    public int Who, To; public Reason Reason;
    /// <summary>The household they stay with, or -1.</summary>
    public int Host = -1;
    /// <summary>The coach they sit in today, and whether they have asked for a seat and wait for one to go.</summary>
    public int Coach = -1; public bool Waits; public int Since;
    public bool Homeward; public int Stays = -1;
    /// <summary>The most they would give for a seat, one way.</summary>
    public double Gives;
    /// <summary>The road they are on when they walk.</summary>
    public List<Point>? Path; public double Metres, Gone, Before;
    [PerWare] public readonly float[] Bag = new float[Callings.Wares];
    public int BedDay = -1;
    /// <summary>What they last paid for a seat.</summary>
    public long Fare;
    /// <summary>True once they have left their own village.</summary>
    public bool Away => !Waits || Homeward || Coach >= 0;
}

/// <summary>A seat somebody who is played has paid for.</summary>
public sealed class Passage
{
    public required Settler Who { get; init; } public required int Coach { get; init; } public required int From { get; init; } public required int To { get; init; } public required long Paid { get; init; }
    /// <summary>The day the coach leaves with them, or -1 while it still waits, and whether they were there to get in.</summary>
    public int Leaves { get; internal set; } = -1; public bool Aboard { get; set; }
    /// <summary>The day it was paid for. A seat in a wagon that has not gone three days later is paid back.</summary>
    public int Booked { get; init; }
}

/// <summary>
/// A coach and the household that lives by it. It stands where it was last driven to. What it takes, eats and wears out is its keeper's:
/// the horses, the corn and the planks are the same as anybody's, bought at the same market.
/// </summary>
public sealed partial class Coach
{
    public int Id, Driver = -1;
    /// <summary>The household that keeps it, or -1 when somebody who is played does.</summary>
    public int Family = -1; public Settler? Owner;
    /// <summary>What a played owner's coach has of its own: its till, its corn and its horses.</summary>
    internal Family? Books; internal Workshop? Own;
    /// <summary>The market village it is kept in, the one it is in, and the one it is bound for or -1.</summary>
    public int Home, At, To = -1;
    public Point Stand; public double Facing;
    /// <summary>The day it last set out, the hour, and the stretch it did.</summary>
    public int Left = -1, Hour; public List<Point>? Path; public double Metres, Gone, Before; public int Came = -1;
    /// <summary>Who sat in it on the last day it was driven, and what it asks for a seat for each kilometre.</summary>
    public readonly List<int> Aboard = new(); public double Fare;
    /// <summary>What it brought and what it cost lately, by the day, and all it ever has: fares, corn, mending, the driver's pay.</summary>
    public double Brings, Costs; public long Fares, Corn, Mending, Wages; public int Runs, Carried, Begun; public double Driven;
    /// <summary>What a played owner pays the driver for a day.</summary>
    public int Wage;
    internal long TookToday, SpentToday; internal readonly Dictionary<int, double> Back = new();
    public bool OnTheRoad => To >= 0;
    public long Till => Books?.Coins ?? 0; public int TeamOf => Books?.Horses ?? 0; public int CornIn => (int)(Books?.Stock[(int)Ware.Grain] ?? 0); public double Worn => Own?.Worn ?? 0;
}

/// <summary>
/// Coaches. People have reasons to go to another market: kin who married away, clothes nobody makes at home, a healer. Most of them walk.
/// Where enough of them would pay to be driven, somebody with the coin builds a coach, buys horses and lives by the fares; where too few do,
/// nobody does, and whoever has tried it sells up. There is no timetable. A coach goes when those who ask for seats, with what the
/// way back is likely to bring, pay for the corn, the wear and the day.
/// </summary>
public sealed partial class Realm
{
    /// <summary>Whether people travel for their own reasons and may live by driving them. Off unless asked for, so a land that began without goes on as it was.</summary>
    public bool Coaches { get => Options.Coaches; set => Options.Coaches = value; }
    /// <summary>What a coach does in an hour behind a well fed pair, and at most in a day; how far one is driven before it is past mending.</summary>
    public const double CoachPace = 4800, CoachDay = 38_000, CoachLasts = 2_500_000; const double AskedLately = 0.97;
    /// <summary>Kilograms somebody takes with them, and the days they wait for a coach.</summary>
    const double Bundle = 20; const int Patience = 4;

    readonly List<Coach> _coaches = new(); readonly List<Wayfarer> _wayfarers = new(); readonly List<Passage> _passages = new();
    readonly Dictionary<(int, int), double[]> _faresSought = new();       // between two markets: journeys thought of lately, and what a seat is worth to them for a kilometre
    int _coachesBegun;
    public IReadOnlyList<Coach> CoachList => _coaches; public IReadOnlyList<Wayfarer> Wayfarers => _wayfarers; public IReadOnlyList<Passage> Passages => _passages;
    /// <summary>Journeys begun on foot and in a coach, those nobody could make for want of a coach, and coaches that were given up.</summary>
    public int WentOnFoot, WentByCoach, StayedForWant, CoachesGivenUp;

    /// <summary>For whoever measures: between which markets journeys were thought of lately, how many a day, what a seat was worth for a kilometre, how far it is, and what a there and back costs to drive.</summary>
    public IEnumerable<(string A, string B, double ADay, double Gives, double Metres, double RoundCosts, double DaysPay)> CoachTalk()
    { foreach (var (k, x) in _faresSought) { var m = Places[k.Item1].Market; double d = Between(k.Item1, k.Item2); yield return (Places[k.Item1].Name, Places[k.Item2].Name, x[0] * (1 - AskedLately), x[1], d, 2 * (2 * CornAtWork * m.Price[(int)Ware.Grain] + d / CoachLasts * CoachWorth(m)), m.DaysPay); } }
    /// <summary>For whoever measures, as things stand today: households that lack something their market has not and another has, what having it would be worth to them over the price there, the kilograms; and what makers' spare goods would fetch more elsewhere.</summary>
    public (int Lacking, double Worth, double Kg, int Makers, double Fetch, int Kin) LoadsToday()
    {
        int lacking = 0, makers = 0, kin = 0; double worth = 0, kg = 0, fetch = 0;
        foreach (var f in Families)
        {
            if (f.Gone || f.Members.Count == 0) continue; var m = Places[f.Place].Market; double best = 0, bestKg = 0, sells = 0;
            foreach (var (o, d) in Known(Places[m.Seat]))
            {
                double g = 0, k = 0; foreach (var w in Needful) if (Lacks(f, w) is > 0 and var n && o.OnSale[(int)w] >= n) { double each = Math.Max(m.Price[(int)w], m.OnSale[(int)w] < 0.5 ? m.Worth[(int)w] * 1.5 : 0) - o.Price[(int)w] * 1.05; if (each > 0) { g += n * each; k += n * Callings.Weighs[(int)w]; } }
                if (g > best) { best = g; bestKg = k; } sells = Math.Max(sells, Bundles(f, m, o, null));
            }
            if (best > 0) { lacking++; worth += best; kg += bestKg; } if (sells > 0) { makers++; fetch += sells; }
            if (f.Members.Exists(i => Souls[i] is { Alive: true } p && new[] { p.Mother, p.Father }.Any(k => k >= 0 && Souls[k] is { Alive: true, Family: >= 0 } q && Places[Families[q.Family].Place].Market != m))) kin++;
        }
        return (lacking, worth, kg, makers, fetch, kin);
    }
    long CoachCoins => _coaches.Sum(c => c.Books?.Coins ?? 0);
    int CoachHorses => _coaches.Sum(c => c.Books?.Horses ?? 0);
    public Family KeeperOf(Coach c) => c.Books ?? Families[c.Family];
    Workshop? BodyOf(Coach c) => c.Own ?? (c.Family >= 0 ? Families[c.Family].GearFor(Job.Coachman) : null);
    /// <summary>How far gone a coach is, from 0 to 1.</summary>
    public double WearOf(Coach c) => BodyOf(c)?.Worn ?? 1;
    public Coach? CoachOf(Family f) => f.Id < 0 ? null : _coaches.Find(c => c.Family == f.Id);
    public Coach? CoachOf(Settler who) => _coaches.Find(c => c.Owner == who);
    /// <summary>The coach somebody is driving or sits in today.</summary>
    public Wayfarer? Abroad(int soul) => _wayfarers.Count == 0 ? null : _wayfarers.Find(w => w.Who == soul && w.Away);
    /// <summary>Whether a household's horses are out with its coach.</summary>
    bool Harnessed(Family f) => _coaches.Count > 0 && CoachOf(f) is { } c && (c.At != c.Home || c.Left == Day || c.OnTheRoad);
    bool OnTheRoad(int soul) => OnHire(soul) || _coaches.Count + _wayfarers.Count > 0 && (_coaches.Exists(c => c.Driver == soul && (c.At != c.Home || c.OnTheRoad)) || Abroad(soul) != null);
    public static int SeatsOf(int horses) => horses <= 0 ? 0 : horses == 1 ? 3 : 6;
    double PaceOf(Family f) => CoachPace * (0.45 + 0.55 * f.Fed) * (f.Horses > 1 ? 1 : 0.85) * (Season == 3 ? 0.8 : 1);
    /// <summary>Metres between two market villages by road, or nothing if there is no way.</summary>
    double Between(int a, int b) => Over.Way(Places[a].Centre, Places[b].Centre).Metres;

    // ---- the morning: who goes, and what sets out ----

    /// <summary>Before anybody starts work: coaches are begun and given up, those that pay set out, and whoever is walking to another market walks on. They are taken for the day.</summary>
    void RoadsDay()
    {
        if (!Coaches && _coaches.Count + _wayfarers.Count == 0) return;
        foreach (var x in _faresSought.Values) x[0] *= AskedLately;
        Keepers(); LoadsDay();
        foreach (var c in _coaches) { c.Aboard.Clear(); c.TookToday = c.SpentToday = 0; } _rode.Clear();
        foreach (var p in _passages.ToArray()) if (p.Leaves < 0 && Day - p.Booked > 3 && _coaches.Find(c => c.Id == p.Coach) is { } stood) { var f = KeeperOf(stood); long back = Math.Min(p.Paid, Math.Max(0, f.Coins)); f.Coins -= back; p.Who.Coins += back; p.Who.Touch(); _passages.Remove(p); }
        _passages.RemoveAll(p => _coaches.Find(c => c.Id == p.Coach) is not { } c || p.Leaves >= 0 && p.Leaves < Day && !c.OnTheRoad && c.Bound == null);
        foreach (var w in _wayfarers.ToArray()) Rouses(w); OwnedDay();
        foreach (var c in _coaches.ToArray()) Drives(c);
        _trod.Clear(); foreach (var w in _wayfarers.ToArray()) if (_wayfarers.Contains(w)) Walks(w);
        foreach (var c in _coaches) { c.Brings += 0.04 * (c.TookToday - c.Brings); c.Costs += 0.04 * (c.SpentToday - c.Costs); }
        if (!Coaches) return;
        for (int id = Day % 8; id < Souls.Count; id += 8) Thinks(Souls[id]);
    }

    /// <summary>A household with a coach built, a horse for it and somebody whose trade it is lives by it from today; one without any of these no longer does.</summary>
    /// <summary>A land kept before a calling was added counts hands for fewer callings than there are now.</summary>
    /// <summary>How many wares there were when this land was made or last brought up to date. A land from before this was written down has nought here, and knew 32.</summary>
    int _waresKnown = Callings.Wares;
    internal void Widen()
    {
        if (_waresKnown == 0) { _waresKnown = 32; foreach (var p in _settlers.SelectMany(s => s.Papers).Concat(_chests.SelectMany(c => c.Papers))) if (p.Releases == 32) p.Releases = CoinSlip; }       // a slip for coins went by the first number above the wares
        for (int w = _waresKnown; w < Callings.Wares; w++) foreach (var m in Markets) m.Price[w] = m.Worth[w] = Callings.Remembered[w]; if (_waresKnown <= (int)Ware.Axe) SortTools(); if (_waresKnown <= (int)Ware.Clay) foreach (var f in Families) f.Due[(int)Ware.Pot] = 0; _waresKnown = Callings.Wares;
        int n = Enum.GetValues<Job>().Length; foreach (var m in Markets) if (m.Hands.Length < n) Array.Resize(ref m.Hands, n);
        foreach (var s in _settlers) s.Widen();
    }
    void Keepers()
    {
        for (int i = _coaches.Count - 1; i >= 0; i--)
        {
            var c = _coaches[i]; if (c.Owner != null) continue; var f = Families[c.Family];
            bool away = c.At != c.Home || c.OnTheRoad, drives = !f.Gone && c.Driver >= 0 && Souls[c.Driver] is { Alive: true } d && d.Family == f.Id;
            if (!f.Gone && !drives && f.Members.Where(k => Souls[k].Grown(Day) && (Souls[k].Calling == Job.Coachman || away)).OrderBy(k => Souls[k].Calling == Job.Coachman ? 0 : 1).Select(k => (int?)k).FirstOrDefault() is { } other) { c.Driver = other; drives = true; }
            if (drives && (away || Souls[c.Driver].Calling == Job.Coachman && f.GearFor(Job.Coachman) != null && Places[f.Place].Market.Seat == c.Home)) continue;
            // Whoever sat waiting for it finds another way.
            Refund(c); _coaches.RemoveAt(i); CoachesGivenUp++;
            if (!f.Gone) Tell("coach", $"The {NameOf(f)} family of {Places[f.Place].Name} no longer drive a coach.");
        }
        if (Coaches) foreach (var m in Markets) if (m.Hands[(int)Job.Coachman] > 0) foreach (var s in Places) if (s.Living && s.Market == m) foreach (int i in s.Families)
        {
            var f = Families[i]; if (f.Gone || f.Horses == 0 || f.Trip != null || f.GearFor(Job.Coachman) == null || CoachOf(f) != null || f.Members.Find(k => Souls[k].Calling == Job.Coachman && Souls[k].Grown(Day)) is var who && (!f.Members.Contains(who) || Souls[who].Calling != Job.Coachman)) continue;
            var c = new Coach { Id = _coachesBegun++, Family = i, Driver = who, Home = m.Seat, At = m.Seat, Begun = Day }; c.Fare = FirstFare(c); Parks(c); _coaches.Add(c);
            Tell("coach", $"{Souls[who].Name} of {s.Name} has a coach on the road, at {Seat(c, 10_000):N0} coins a seat for ten kilometres.");
        }
    }
    long Seat(Coach c, double metres) => Math.Max(1, (long)Math.Round(c.Fare * metres / 1000));
    /// <summary>What a seat from one market to another costs in this coach today.</summary>
    public long FareTo(Coach c, int to) => Seat(c, Between(c.At, to));
    /// <summary>What somebody new to it asks: their days, the corn and the wear, spread over a coach half full.</summary>
    double FirstFare(Coach c)
    {
        double least = double.MaxValue; foreach (var (m, d) in Known(Places[c.Home])) least = Math.Min(least, d); if (least > 1e8) least = 10_000; var market = Places[c.Home].Market;
        return Math.Max(1, (2 * market.DaysPay + 2 * RunCosts(c, least, market)) / (2 * least / 1000) / (0.55 * Math.Max(3, SeatsOf(KeeperOf(c).Horses))));
    }
    /// <summary>What it costs to drive so far: a day's corn for the horses above what they eat standing, and what it will take to mend the wear.</summary>
    double RunCosts(Coach c, double metres, Market m) => KeeperOf(c).Horses * CornAtWork * m.Price[(int)Ware.Grain] + metres / CoachLasts * CoachWorth(m) + (c.Owner != null ? c.Wage : 0);
    static double CoachWorth(Market m) => GearCosts(Callings.Of(Job.Coachman)!, m);

    /// <summary>It draws up on open ground by the square, on the side it will leave by.</summary>
    void Parks(Coach c, int towards = -1)
    {
        var s = Places[c.At]; double a = towards >= 0 ? Math.Atan2(Places[towards].Centre.Y - s.Centre.Y, Places[towards].Centre.X - s.Centre.X) : 2 * Math.PI * Own(c.Id, c.At, 61);
        for (int i = 0; i < 90; i++)
        {
            double b = a + (i % 2 == 0 ? 1 : -1) * ((i % 18 + 1) / 2) * Math.PI / 9, r = s.Streets.SquareAt(b) + 3 + i / 18 * 5; var q = new Point(s.Centre.X + r * Math.Cos(b), s.Centre.Y + r * Math.Sin(b)); double f = b + Math.PI / 2;
            bool free = true; for (double k = -4; k <= 4 && free; k += 2) { var end = new Point(q.X + k * Math.Cos(f), q.Y + k * Math.Sin(f)); free = s.Streets.Open(end) && !s.Streets.OnPlot(end, 1.4) && !Land.Wet(end); }
            if (!free || _coaches.Exists(o => o != c && o.At == c.At && Map.Distance(o.Stand, q) < 8) || s.Works.Exists(w => Map.Distance(w.Place.At, q) < 6)) continue;
            c.Stand = q; c.Facing = f; return;
        }
        c.Stand = Near(s.Centre, 12, c.Id * 31 + c.At); c.Facing = a;
    }

    /// <summary>Those who would get in for a seat to somewhere, whoever would give most for it first.</summary>
    List<Wayfarer> Asking(Coach c, int to, double metres)
    {
        long seat = Seat(c, metres); var all = new List<Wayfarer>();
        foreach (var w in _wayfarers) if (w.Waits && w.Coach < 0 && BoundFor(w) == to && StandsIn(w) == c.At && w.Gives >= seat && Families[Souls[w.Who].Family].Coins >= seat * (w.Homeward ? 1 : 2) && w.Who != c.Driver) all.Add(w);
        return all.OrderByDescending(w => w.Gives).ThenBy(w => w.Who).ToList();
    }
    int BoundFor(Wayfarer w) => w.Homeward ? Places[Families[Souls[w.Who].Family].Place].Market.Seat : Places[w.To].Market.Seat;
    int StandsIn(Wayfarer w) => w.Homeward ? Places[w.To].Market.Seat : Places[Families[Souls[w.Who].Family].Place].Market.Seat;

    /// <summary>A coach's morning. One that was caught by the dark goes on; one that stands goes where the fares pay for the going, if they do anywhere.</summary>
    void Drives(Coach c)
    {
        var f = KeeperOf(c); if (c.OnTheRoad) { Rolls(c, f); return; }
        if (c.Driver < 0 || !Souls[c.Driver].Alive || Souls[c.Driver].Sick || Souls[c.Driver].Taken == Day || f.Trip != null) return;
        if (c.Owner != null && (c.Held != null || c.Bound != null || !c.Ready || !Stationed(c))) return;       // its owner has it, or left it where nobody comes
        bool home = c.At == c.Home; var m = Places[c.At].Market; if (f.Horses == 0 && home || WearOf(c) >= 1 && home) return;
        if (c.Owner != null && home && f.Coins < c.Wage) return;       // nobody drives for nothing
        int to = -1; double best = 0, far = 0; var most = new List<Wayfarer>(); var freight = new List<(Load? Lies, Family Sends, float[]? Plan, double Kg, long Pays)>(); double day = c.Owner != null ? 0 : m.DaysPay * 0.5;      // what else the driver could do with the day
        int seats = Math.Max(1, SeatsOf(f.Horses));
        foreach (var (o, _) in home ? Known(Places[c.At]) : new[] { (Places[c.Home].Market, 0.0) })
        {
            double d = Between(c.At, o.Seat); if (d > 1e8) continue; double risk = Peril(c.At, o.Seat); if (home && risk > 0.35 + 0.4 * (1 - Souls[c.Driver].Nature.Careful)) continue;
            var played = _passages.Where(p => p.Coach == c.Id && p.Leaves < 0 && p.From == c.At && p.To == o.Seat).ToList(); var asks = Asking(c, o.Seat, d).Take(Math.Max(0, seats - played.Count)).ToList();
            var loads = Freight(c, o.Seat, d, Math.Max(0, seats - played.Count - asks.Count) * SeatKg + 20);
            double now = asks.Count * Seat(c, d) + played.Sum(p => p.Paid) + loads.Sum(l => l.Pays), costs = RunCosts(c, d, m) + day;
            // The way back is likely to bring something too, and costs as much again.
            double gain = home ? now + c.Back.GetValueOrDefault(o.Seat, now * 0.6) - 2 * costs : now - costs; bool sent = home && c.Owner != null && c.Sent == o.Seat; if (sent) gain = double.MaxValue; if (home && now <= 0 && !sent) continue;
            if (played.Sum(p => p.Paid) > 2 * costs) gain = Math.Max(gain, 1);      // paid for there and back by somebody played: it goes, whatever the way home brings
            if (!home) { bool more = Day - c.Came < 3 && _wayfarers.Exists(w => w.Homeward == false && w.Stays is > 0 and < 3 && Places[w.To].Market.Seat == c.At && BackTo(w) == c.Home && w.Fare > 0) && asks.Count < seats; if (more && gain < seats * Seat(c, d) - costs) continue; if (Day - c.Came >= 1 && !more) gain = Math.Max(gain, 1); }
            if (gain > best || to < 0 && gain > 0) { best = gain; to = o.Seat; most = asks; far = d; freight = loads; }
        }
        if (to < 0) { if (c.Owner == null && home && (Day - Math.Max(c.Left, c.Begun)) % 6 == 5) c.Fare = Math.Max(c.Fare * 0.96, LeastFare(c, m)); return; }
        c.Sent = null; SetsOut(c, f, to, most, seats, freight);
    }
    int BackTo(Wayfarer w) => Places[Families[Souls[w.Who].Family].Place].Market.Seat;
    /// <summary>Below this a full coach would not pay for its corn, its wear and its driver.</summary>
    double LeastFare(Coach c, Market m) => (m.DaysPay * 0.5 + RunCosts(c, 10_000, m)) / 10 / Math.Max(3, SeatsOf(KeeperOf(c).Horses));

    void SetsOut(Coach c, Family f, int to, List<Wayfarer> asks, int seats, List<(Load? Lies, Family Sends, float[]? Plan, double Kg, long Pays)> freight)
    {
        var a = Places[c.At]; var b = Places[to]; int from = c.At; var way = Over.Way(a.Centre, b.Centre); if (way.Path == null) return;
        double d = way.Metres; long seat = Seat(c, d); int left = Asking(c, to, d).Count - asks.Count;
        // Out from where it stands by the lanes, over the land, and in to where it will stand.
        var was = c.Stand; c.At = to; Parks(c, from); var mid = TownPlan.Along(way.Path, way.Metres / 2); var path = Way(was, mid, a); path.RemoveAt(path.Count - 1); path.AddRange(Way(mid, c.Stand, b)); c.At = from;
        c.Path = path; c.Metres = TownPlan.Length(path); c.Gone = c.Before = 0; c.To = to; c.Left = Day; c.Runs++; double latest = 0;
        foreach (var w in asks)
        {
            var home = Families[Souls[w.Who].Family]; home.Coins -= seat; w.Fare = seat; Takes(c, f, seat); w.Coach = c.Id; w.Waits = false; c.Aboard.Add(w.Who); c.Carried++; if (!w.Homeward) WentByCoach++;
            latest = Math.Max(latest, Map.Distance(w.Homeward ? Places[w.To].Centre : Places[home.Place].Centre, a.Centre) / Walk);
        }
        Loaded(c, f, to, freight);
        foreach (var p in _passages) if (p.Coach == c.Id && p.Leaves < 0 && p.From == from && p.To == to) { p.Leaves = Day; c.TookToday += p.Paid; c.Fares += p.Paid; c.Carried++; }
        c.Hour = (int)Math.Clamp(Math.Ceiling(7 + latest), 8, 11);
        if (from != c.Home) c.Back[from] = c.Back.TryGetValue(from, out double had) ? had + 0.3 * (c.TookToday - had) : c.TookToday;
        // Whoever is left standing would have paid; whoever drives half empty asked too much.
        if (c.Owner == null) c.Fare = left > 0 ? c.Fare * 1.04 : asks.Count * 2 < seats ? Math.Max(c.Fare * 0.97, LeastFare(c, a.Market)) : c.Fare;
        if (c.Owner != null) { long pay = Math.Min(f.Coins, c.Wage); var own = Families[Souls[c.Driver].Family]; f.Coins -= pay; own.Coins += pay; own.Took += pay; c.Wages += pay; c.SpentToday += pay; }
        Rolls(c, f);
    }
    /// <summary>A day's stretch in a wagon: which one, the seat (0 drives), how far along its way it begins and ends, the hour it starts, and between which markets.</summary>
    public readonly record struct Run(Coach C, int Seat, double From, double To, int Hour, int Left, int Toward, double Pace, int Day)      // Day: the day it is driven. The land reckons a day a little before anybody lives it.
    {
        /// <summary>The hour it is where the day takes it.</summary>
        public double In => Hour + (To - From) / Math.Max(1, Pace);
    }
    readonly Dictionary<int, Run> _rode = new();
    /// <summary>The stretch somebody of the land drives or rides in a wagon today. Null if they do neither.</summary>
    public Run? RodeToday(int soul) => _rode.TryGetValue(soul, out var r) ? r : null;
    /// <summary>The wagon that stands here with nothing to do today, for whoever would go somewhere in it.</summary>
    public Coach? CoachAt(Point at, double within = 5) => _coaches.Find(c => !c.OnTheRoad && !_rode.ContainsKey(c.Driver) && Map.Distance(c.Stand, at) <= within);
    /// <summary>Where a wagon that stands would go, how far it is, what a seat costs and what it costs to have it go for you alone.</summary>
    public IEnumerable<(int To, double Metres, long Seat, long Whole)> CoachGoes(Coach c)
    {
        var m = Places[c.At].Market; double day = c.Owner != null ? 0 : m.DaysPay * 0.5;
        if (c.Driver < 0 || !c.Ready || c.Held != null || c.Bound != null || c.Owner != null && !Stationed(c) || KeeperOf(c).Trip != null || c.At == c.Home && (KeeperOf(c).Horses == 0 || WearOf(c) >= 1)) yield break;      // its people are away trading, no horse, or worn out: it goes nowhere, and nobody is sold a seat in it
        foreach (var (o, _) in c.At == c.Home ? Known(Places[c.At]) : new[] { (Places[c.Home].Market, 0.0) }) { double d = Between(c.At, o.Seat); if (d > 1e8 || c.At == c.Home && c.Driver >= 0 && Peril(c.At, o.Seat) > 0.35 + 0.4 * (1 - Souls[c.Driver].Nature.Careful)) continue; yield return (o.Seat, d, Seat(c, d), (long)Math.Ceiling(2 * (RunCosts(c, d, m) + day)) + 1); }      // no road the driver will not take; the whole wagon pays its way there and back
    }
    /// <summary>Somebody played pays for a seat, or for the whole wagon. It goes on a morning when what has been paid covers the going; nobody sets the day. Null when done, or why not.</summary>
    public string? TakeSeat(Settler who, Coach c, int to, bool whole)
    {
        if (!_coaches.Contains(c) || c.OnTheRoad || c.Driver < 0) return "It does not go.";
        if (_passages.Exists(p => p.Who == who && p.Leaves < 0)) return "You have a seat paid for already.";
        var goes = CoachGoes(c).FirstOrDefault(g => g.To == to); if (goes.To != to || goes.Metres <= 0) return "It does not go there.";
        int seats = Math.Max(1, SeatsOf(KeeperOf(c).Horses)); if (_passages.Count(p => p.Coach == c.Id && p.Leaves < 0 && p.To == to) >= seats) return "Every seat in it is taken.";
        long price = whole ? Math.Max(goes.Whole, goes.Seat) : goes.Seat; if (who.Coins < price) return $"That is {price:N0} coins, and you have not got them.";
        who.Coins -= price; KeeperOf(c).Coins += price; who.Touch(); _passages.Add(new Passage { Who = who, Coach = c.Id, From = c.At, To = to, Paid = price, Booked = Day }); return null;
    }
    /// <summary>A seat in a wagon that goes today and has not left yet, paid on the spot. Null when done, or why not.</summary>
    public string? TakeSeatToday(Settler who, Run run)
    {
        // The day's going was settled in the morning, before anybody was up to see it: the day that is being lived is the one before the count.
        var c = run.C; if (c.Left != Day - 1 || run.From > 0) return "It is on its way already."; if (_passages.Exists(p => p.Who == who && p.Coach == c.Id && p.Leaves == Day - 1)) return null;
        int seats = Math.Max(1, SeatsOf(KeeperOf(c).Horses)); if (c.Aboard.Count + _passages.Count(p => p.Coach == c.Id && p.Leaves == Day - 1) >= seats) return "Every seat in it is taken.";
        long price = SeatToday(run); if (who.Coins < price) return $"A seat is {price:N0} coins, and you have not got them.";
        who.Coins -= price; who.Touch(); Takes(c, KeeperOf(c), price); c.Carried++; _passages.Add(new Passage { Who = who, Coach = c.Id, From = run.Left, To = run.Toward, Paid = price, Booked = Day, Leaves = Day - 1 }); return null;
    }
    /// <summary>What a seat costs in a wagon that goes today.</summary>
    public long SeatToday(Run run) => Seat(run.C, run.C.Metres);
    /// <summary>The seat somebody played has paid for and not yet used up.</summary>
    public Passage? SeatOf(Settler who) => _passages.Find(p => p.Who == who);
    /// <summary>Which bench is theirs, from 0 at the front: those played fill from the back, each their own, and the land's people from the front.</summary>
    public int BenchOf(Passage seat) => 5 - _passages.Where(p => p.Coach == seat.Coach && p.Leaves == seat.Leaves).TakeWhile(p => p != seat).Count() % 6;
    static void Takes(Coach c, Family f, long coins) { f.Coins += coins; f.Took += coins; c.TookToday += coins; c.Fares += coins; }

    /// <summary>A day on the road, until they are there or it is dark.</summary>
    void Rolls(Coach c, Family f)
    {
        var driver = Souls[c.Driver]; c.Before = c.Gone; double road = Tread.Quickens(c.Path!), pace = PaceOf(f) * road, can = Math.Min(CoachDay * road, pace * (19 - (c.Left == Day ? c.Hour : 7))); c.Gone = Math.Min(c.Metres, c.Gone + can); double did = c.Gone - c.Before; c.Driven += did;
        if (c.Left != Day) foreach (var w in _wayfarers) if (w.Coach == c.Id) c.Aboard.Add(w.Who);
        var run = new Run(c, 0, c.Before, c.Gone, c.Left == Day ? c.Hour : 7, c.At, c.To, pace, Day); _rode[c.Driver] = run; for (int n = 0; n < c.Aboard.Count; n++) _rode[c.Aboard[n]] = run with { Seat = n + 1 };
        if (BodyOf(c) is { } body) { body.Worn += did / CoachLasts; body.UsedOn = Day; }
        long corn = (long)(f.Horses * CornAtWork * Places[c.At].Market.Price[(int)Ware.Grain]); c.Corn += corn; c.SpentToday += corn;
        Busy(driver); Learn(driver, Job.Coachman); foreach (int i in c.Aboard) Busy(Souls[i]);
        Robbed(c, f); Tread.Walk(c.Path!, 0.12f * (float)(did / Math.Max(1, c.Metres)));
        if (c.Gone < c.Metres) { var at = TownPlan.Along(c.Path!, c.Gone); if (c.Owner == null) Benighted(f, at); foreach (int i in c.Aboard) if (Souls[i].Alive && Benighted(Families[Souls[i].Family], at) && Abroad(i) is { } rider) rider.BedDay = Day; driver.At = at; return; }
        int from = c.At; Wade(c.Path!); WordWith(Families[driver.Family], c.Driver, from, c.To); c.At = c.To; c.To = -1; c.Came = Day; driver.At = c.Stand; if (c.Path!.Count > 1) c.Facing = Math.Atan2(c.Path[^1].Y - c.Path[^2].Y, c.Path[^1].X - c.Path[^2].X);      // it stands as it came in
        Unloaded(c, f, from);
        foreach (var w in _wayfarers.ToArray()) if (w.Coach == c.Id) { w.Coach = -1; Arrives(w); }
    }
    void Busy(Soul p) { p.Taken = Day; p.Doing = Doing.Travel; p.Acting = p.Calling == Job.Coachman ? Job.Coachman : Job.None; p.AtHome = false; p.For = -1; }

    /// <summary>Trolls who watch the road stop a coach as they stop a cart. A full one is harder to stop: the more there are in it, the less they get.</summary>
    void Robbed(Coach c, Family f)
    {
        double carries = 0.1 * Math.Max(0, f.Coins); foreach (int i in c.Aboard) carries += 0.1 * Math.Max(0, Families[Souls[i].Family].Coins); foreach (var l in _loads) if (l.Coach == c.Id) carries += 0.45 * WorthOf(l.Bag, Places[c.At].Market); Passed(c.At, c.To, carries);
        foreach (var clan in Clans)
        {
            if (clan.Lurk is not { } lair || lair.Members.Count == 0) continue; bool met = false; double hit = 0; for (double at = c.Before; at <= c.Gone && !met; at += 120) { met = Map.Distance(TownPlan.Along(c.Path!, at), lair.At) < 260; if (met) hit = at; } if (!met) continue; if (clan.Folk) { if (CoachStopped(clan, c, f, hit)) return; continue; }
            double part = 0.2 / (1 + 0.25 * c.Aboard.Count); long toll = 0; var them = c.Aboard.Append(c.Driver).Where(i => Souls[i].Alive).ToList();
            foreach (int i in them) { var home = i == c.Driver ? f : Families[Souls[i].Family]; long n = (long)(Math.Max(0, home.Coins) * part * 0.5); home.Coins -= n; toll += n; }
            long goods = LoadsRobbed(c, clan, part * 2.5); lair.Took += goods / 40.0;
            clan.Coins += toll; lair.Took += toll / 40.0 + 10; int to = c.To; var (a, b) = (Math.Min(c.At, to), Math.Max(c.At, to)); _peril[(a, b)] = Math.Min(0.95, _peril.GetValueOrDefault((a, b)) + 0.35); Alarm(Places[c.At], 0.05); Alarm(Places[to], 0.05);
            Tell("robbery", $"Trolls stop the coach from {Places[c.At].Name} to {Places[to].Name} and take {toll:N0} coins from those in it{(goods > 0 ? $", and {goods:N0} coins' worth of what it carried" : "")}."); return;
        }
    }

    // ---- those who travel ----

    /// <summary>Whoever is away sees how they stand this morning: whether they still live, whether it is time to go home, and whether they have waited long enough.</summary>
    void Rouses(Wayfarer w)
    {
        var p = Souls[w.Who]; if (!p.Alive) { _wayfarers.Remove(w); return; }
        if (w.Coach >= 0 && !_coaches.Exists(c => c.Id == w.Coach)) { w.Coach = -1; Home(w); return; }
        if (w.Coach >= 0) return; var f = Families[p.Family];
        if (w.Waits)
        {
            if (!w.Homeward && (f.Trip?.Who == w.Who || p.Sick && w.Reason != Reason.Healer || !Places[w.To].Living)) { _wayfarers.Remove(w); return; }
            if (Day - w.Since < (w.Homeward || w.Reason == Reason.Healer ? Patience : w.Reason == Reason.Kin ? 5 * Patience : 3 * Patience)) { if (w.Homeward) Lies(w); return; }
            // No coach goes, or none they can pay for. They walk if they can, and those who cannot stay at home.
            if (!w.Homeward && !Hale(p)) { StayedForWant++; _wayfarers.Remove(w); return; }
            w.Waits = false; if (!w.Homeward) { if (Places[w.To].Living && FootPays(w, f)) WentOnFoot++; else { StayedForWant++; _wayfarers.Remove(w); } }
            return;
        }
        if (w.Path != null || w.Stays < 0) return;
        if (w.Stays-- > 0) { Lies(w); return; }
        Home(w); if (w.Waits) Lies(w);
    }
    /// <summary>They are where they are going, and spend the day there.</summary>
    void Lies(Wayfarer w) { var p = Souls[w.Who]; Busy(p); p.At = w.Host >= 0 && !Families[w.Host].Gone ? HomeOf(Families[w.Host]) : Near(Places[w.To].Centre, 14, p.Seed + Day); }
    /// <summary>They turn for home: by coach if one that stands here goes there and they would pay what it asks, or else on foot.</summary>
    void Home(Wayfarer w)
    {
        w.Homeward = true; w.Stays = -1; w.Path = null; w.Since = Day; int here = StandsIn(w), home = BoundFor(w); double d = Between(here, home);
        w.Waits = here != home && _coaches.Exists(c => (c.At == here || c.To == here) && c.Home == home && Seat(c, d) <= Math.Min(w.Gives, Families[Souls[w.Who].Family].Coins));
    }
    bool Hale(Soul p) => p.Years(Day) is >= 14 and <= 65 && !p.Sick && p.Health > 0.5;

    /// <summary>A day's walk for whoever walks. Most are there by evening.</summary>
    readonly Dictionary<int, (List<Point> Path, double From, double To, int Toward)> _trod = new();
    /// <summary>The stretch of road somebody walks today for reasons of their own, and the place it leads to. Null if they are not on the road.</summary>
    public (List<Point> Path, double From, double To, int Toward)? TrodToday(int soul) => _trod.TryGetValue(soul, out var t) ? t : null;
    /// <summary>
    /// Whether somebody is out on a horse of their household's today: whoever goes a long way by themselves takes it first, then whoever minds the
    /// beasts. Both get more done for it already (Walks, Minding); a horse carries one.
    /// </summary>
    public bool Rides(Soul p)
    {
        if (p.Family < 0 || p.Clan >= 0) return false; var f = Families[p.Family]; if (f.Horses == 0 || f.Trip != null || Harnessed(f) || !Sits(p)) return false; int before = 0;
        foreach (int i in f.Members) if (i != p.Id && Sits(Souls[i]) && (Far(Souls[i]) ? 1 : 0, -i).CompareTo((Far(p) ? 1 : 0, -p.Id)) > 0) before++;
        return before < f.Horses;
        bool Far(Soul q) => _trod.ContainsKey(q.Id); bool Sits(Soul q) => q.Alive && !q.Played && q.Grown(Day) && (Far(q) || q.Acting == Job.Herder && q.Doing == Doing.Work);
    }
    void Walks(Wayfarer w)
    {
        if (w.Waits || w.Coach >= 0 || w.Stays >= 0) return; var p = Souls[w.Who]; if (p.Taken == Day) return; var f = Families[p.Family]; var (a, b) = w.Homeward ? (Places[w.To], Places[f.Place]) : (Places[f.Place], Places[w.To]);
        // Nobody sets a day for it. Whoever fears the road, by what is told of it and by their own nature, waits a day or two for somebody
        // else bound the same way and goes with them; the bold, and whoever goes for a healer, go at once and alone.
        if (w.Path == null && !w.Homeward && w.Reason != Reason.Healer)
        {
            int from = StandsIn(w), to = BoundFor(w); double fears = 2 * _peril.GetValueOrDefault((Math.Min(from, to), Math.Max(from, to))) + 0.5 * p.Nature.Careful + 0.3 * p.Nature.Sociable - 0.4 * p.Nature.Restless;
            bool company = _wayfarers.Exists(o => o != w && !o.Homeward && o.To == w.To && o.Stays < 0 && o.Coach < 0 && Families[Souls[o.Who].Family].Place == f.Place && (o.Path == null || o.Gone <= 0 || o.Before <= 0));
            if (!company && Day - w.Since < Math.Round(3 * Math.Clamp(fears, 0, 1))) return;
        }
        if (w.Path == null) { var way = Road(a, b); if (way.Path == null) { Home_(w); return; } w.Path = way.Path; w.Metres = way.Metres; w.Gone = 0; }
        w.Before = w.Gone; _trod[w.Who] = (w.Path, w.Before, Math.Min(w.Metres, w.Gone + Walk * 9 * Tread.Quickens(w.Path) * (f.Horses > 0 && f.Trip == null ? 1.8 : 1)), w.Homeward ? f.Place : w.To); w.Gone = Math.Min(w.Metres, w.Gone + Walk * 9 * Tread.Quickens(w.Path) * (f.Horses > 0 && f.Trip == null ? 1.8 : 1) * (p.Sick ? 0.5 : 1) * (Season == 3 ? 0.8 : 1)); Busy(p); p.At = TownPlan.Along(w.Path, w.Gone); OnFootRobbed(w, f);
        if (!p.Alive) return; if (w.Gone < w.Metres) { if (Benighted(f, p.At)) w.BedDay = Day; return; }
        Tread.Walk(w.Path, 0.03f); Wade(w.Path); Arrives(w);
    }
    void OnFootRobbed(Wayfarer w, Family f)
    {
        Passed(StandsIn(w), BoundFor(w), 0.5 * (0.1 * Math.Max(0, f.Coins) + 0.6 * WorthOf(w.Bag, Places[f.Place].Market)));
        foreach (var clan in Clans)
        {
            if (clan.Lurk is not { } lair || lair.Members.Count == 0) continue; bool met = false; double hit = 0; for (double at = w.Before; at <= w.Gone && !met; at += 120) { met = Map.Distance(TownPlan.Along(w.Path!, at), lair.At) < 260; if (met) hit = at; } if (!met) continue;
            // Somebody alone goes round, or hides till they have passed, more often than a cart can.
            int beside = _wayfarers.Count(o => o != w && o.Path != null && o.Homeward == w.Homeward && o.To == w.To && Math.Abs(o.Gone - w.Gone) < 400);        // a company is let be more often
            if (_rng.Chance(1 - 0.5 / (1 + beside))) continue; if (clan.Folk) { if (WalkerStopped(clan, w, f, hit)) return; continue; } var p = Souls[w.Who]; long toll = (long)(Math.Max(0, f.Coins) * 0.12); f.Coins -= toll; clan.Coins += toll; lair.Took += toll / 40.0 + 4; p.Health = Math.Min(p.Health, 0.6);
            int from = StandsIn(w), to = BoundFor(w); var key = (Math.Min(from, to), Math.Max(from, to)); _peril[key] = Math.Min(0.95, _peril.GetValueOrDefault(key) + 0.2); Tell("robbery", $"{p.Name} of {Places[f.Place].Name} is robbed by trolls on the road."); return;
        }
    }
    void Arrives(Wayfarer w)
    {
        var p = Souls[w.Who]; var f = Families[p.Family]; w.Path = null; w.Gone = w.Before = w.Metres = 0;
        if (w.Homeward) { Home_(w); WordWith(f, w.Who, w.To, f.Place); return; }
        w.Stays = w.Reason == Reason.Kin ? 2 : 1; p.At = w.Host >= 0 && !Families[w.Host].Gone ? HomeOf(Families[w.Host]) : Near(Places[w.To].Centre, 14, p.Seed + Day); if (w.Reason == Reason.Kin) p.Called = Day; WordWith(f, w.Who, f.Place, w.To);
    }
    /// <summary>They are home, and unpack.</summary>
    void Home_(Wayfarer w) { var p = Souls[w.Who]; Unpacks(w); _wayfarers.Remove(w); p.At = HomeOf(Families[p.Family]); }
    void Unpacks(Wayfarer w) { var f = Families[Souls[w.Who].Family]; for (int i = 0; i < Callings.Wares; i++) if (w.Bag[i] > 0) { f.Stock[i] += w.Bag[i]; w.Bag[i] = 0; } }

    /// <summary>Whether somebody has a reason to go to another market that is worth the days, the shoe leather or the fare. They turn it over every week or so.</summary>
    void Thinks(Soul p)
    {
        if (!p.Alive || p.Clan >= 0 || p.Family < 0 || p.Years(Day) is < 16 or > 75 || p.Calling is Job.Guard or Job.Merchant or Job.Coachman or Job.Innkeeper || p.Taken == Day || KeepsFor(p.Id) || Marches(p.Id)) return;
        var f = Families[p.Family]; if (f.Gone || f.Trip != null || f.Hunger > 0.1 || _wayfarers.Exists(w => Souls[w.Who].Family == f.Id)) return;
        if (f.Fields.Count > 0 && Season is 0 or 2 && p.Calling == Job.Farmer) return;       // not at sowing or harvest
        if (Adults(f) < 2 && f.Members.Count > 1) return;        // nobody to leave the children with
        var s = Places[f.Place]; var m = s.Market; if (!Places[m.Seat].Living || f.Coins < m.DaysPay) return;
        double hour = m.DaysPay / WorkHours * (p.Calling == Job.None || Season == 3 ? 0.5 : 1), out_ = Map.Distance(s.Centre, Places[m.Seat].Centre);
        Wayfarer? best = null; double most = 0; bool rides = false; (int A, int B, double Gives) heard = default;
        foreach (var (o, metres) in Known(Places[m.Seat]))
        {
            var (worth, why, to, host) = Reasons(p, f, m, o); if (worth <= 0) continue; double beyond = Map.Distance(Places[to].Centre, Places[o.Seat].Centre), peril = Peril(m.Seat, o.Seat), stay = why == Reason.Kin ? 2 : 1;
            double bed = host < 0 ? Math.Min(o.Price[(int)Ware.Lodging], o.Worth[(int)Ware.Lodging] * 2) * stay : 0, days = stay * hour * WorkHours * (why == Reason.Kin ? 0.4 : 0.8) + bed, legs = 2 * (out_ + beyond) / Walk * hour;
            bool able = Hale(p); double risk = peril * (0.1 * f.Coins + m.DaysPay), hours = 2 * metres / Walk; double foot = able ? days + legs + hours * hour * (Season == 3 ? 1.8 : 1.35) + risk : double.MaxValue;
            double sits = days + legs + 2 * metres / CoachPace * hour + 0.4 * risk;
            // The most a seat there and back could be worth: what the journey is worth beyond the rest of it, or what it saves them over walking.
            double gives = (Math.Min(worth, foot) - sits) / 2; gives = Math.Min(gives, f.Coins * 0.2); if (gives > 0 && gives / metres * 1000 > heard.Gives) heard = (Math.Min(m.Seat, o.Seat), Math.Max(m.Seat, o.Seat), gives / metres * 1000);
            double asks = double.MaxValue; foreach (var c in _coaches) if ((c.Home == m.Seat || c.Home == o.Seat) && Day - Math.Max(c.Left, c.Begun) < 40) asks = Math.Min(asks, Seat(c, metres));
            bool rides_ = gives >= asks; double cost = rides_ ? sits + 2 * asks : foot, gain = worth - cost; if (gain <= most) continue;
            most = gain; rides = rides_; best = new Wayfarer { Who = p.Id, To = to, Reason = why, Host = host, Gives = gives, Since = Day, Waits = rides_ };
        }
        if (heard.Gives > 0) { var key = (heard.A, heard.B); if (!_faresSought.TryGetValue(key, out var x)) _faresSought[key] = x = new double[2]; x[1] = (x[1] * x[0] + heard.Gives) / (x[0] + 1); x[0]++; if (best == null) StayedForWant++; }
        if (best == null) return; if (!rides) WentOnFoot++; if (best.Reason == Reason.Trade) TakesAlong(best, f, m, Places[best.To].Market); _wayfarers.Add(best);
    }
    /// <summary>What it is worth to somebody to go to another market once: for whom they would see, for what they would bring back and sell, or for a healer.</summary>
    (double Worth, Reason Why, int To, int Host) Reasons(Soul p, Family f, Market m, Market o)
    {
        double kin = 0; int to = o.Seat, host = -1; double since = Math.Clamp((Day - Math.Max(p.Called, p.BornDay)) / (0.6 * World.DaysPerYear), 0, 1.6);
        if (since > 0.25)
        {
            void See(int id, double near) { if (id < 0 || id == p.Id || Souls[id] is not { Alive: true, Family: >= 0 } q || q.Family == p.Family || Places[Families[q.Family].Place].Market != o) return; double w = near * (0.4 + 1.2 * p.Nature.Sociable) * since * m.DaysPay; if (w > kin) { kin = w; to = Families[q.Family].Place; host = q.Family; } }
            See(p.Mother, 2.6); See(p.Father, 2.4);
            if (_children.TryGetValue(p.Id, out var own)) foreach (int i in own) See(i, 2.8);
            foreach (int parent in new[] { p.Mother, p.Father }) if (parent >= 0 && _children.TryGetValue(parent, out var kids)) foreach (int i in kids) See(i, 1.5);
        }
        double trade = 0; foreach (var w in Needful) if (Lacks(f, w) is > 0 and var n && o.OnSale[(int)w] >= n) trade += n * Math.Max(0, Math.Max(m.Price[(int)w], m.OnSale[(int)w] < 0.5 ? m.Worth[(int)w] * 1.5 : 0) - o.Price[(int)w] * 1.05);
        if (trade > 0 || f.Coins < 40 * m.DaysPay) trade += Bundles(f, m, o, null);
        double heals = 0; if (p.Sick && m.OnSale[(int)Ware.Healing] < 0.5 && o.OnSale[(int)Ware.Healing] >= 1) heals = Math.Min(f.Coins * 0.4, 5 * m.DaysPay * (1.2 - p.Health));
        return heals >= Math.Max(kin, trade) ? (heals, Reason.Healer, o.Seat, -1) : kin >= trade ? (kin + 0.5 * trade, Reason.Kin, to, host) : (trade, Reason.Trade, o.Seat, -1);
    }
    static readonly Ware[] Needful = { Ware.Clothes, Ware.Shoes, Ware.Pot, Ware.Axe, Ware.Pan, Ware.Candle, Ware.Furniture };
    static double Lacks(Family f, Ware w) => w is Ware.Axe or Ware.Pan or Ware.Pot ? f.Stock[(int)w] < RunsLow ? 1 : 0 : Math.Max(0, Math.Floor(f.Due[(int)w]) - Math.Floor(f.Stock[(int)w]));
    /// <summary>What a bundle of their own making would fetch there beyond what it does here. With somewhere to put it, it is taken out of the house.</summary>
    double Bundles(Family f, Market m, Market o, float[]? into)
    {
        double room = Bundle, gain = 0, eats = Eats(f);
        foreach (int i in f.Members)
        {
            if (Callings.Of(Souls[i].Calling) is not { Raises: false, Makes.Length: > 0 } c) continue; var w = c.Makes[0].W; if (Callings.Service(w) || Callings.Weighs[(int)w] > 6) continue;
            double n = Math.Min(Math.Min(f.Stock[(int)w] - Keep(f, w, eats, false) - (into?[(int)w] ?? 0), room / Callings.Weighs[(int)w]), (o.Sold[(int)w] + o.Unmet[(int)w]) * 3), each = o.Price[(int)w] * 0.9 - m.Price[(int)w]; if (n < 0.5 || each <= 0) continue;
            gain += n * each; room -= n * Callings.Weighs[(int)w]; if (into != null) { into[(int)w] += (float)n; f.Stock[(int)w] -= (float)n; }
        }
        return gain;
    }
    void TakesAlong(Wayfarer w, Family f, Market m, Market o) => Bundles(f, m, o, w.Bag);
    bool FootPays(Wayfarer w, Family f) => w.Reason == Reason.Healer || f.Coins > 0;
    readonly Dictionary<int, List<int>> _children = new();
    void KnowsKin() { if (!Coaches || Day % 10 != 0 && _children.Count > 0) return; _children.Clear(); foreach (var p in Souls) if (p.Alive && p.Clan < 0) foreach (int k in new[] { p.Mother, p.Father }) if (k >= 0) { if (!_children.TryGetValue(k, out var l)) _children[k] = l = new(); l.Add(p.Id); } }

    // ---- at the market ----

    /// <summary>What those who have come from another market have brought is on offer with the rest.</summary>
    void BundlesOnOffer(Market m, Action<Family, float[], int, double, bool> put)
    {
        LoadsOnOffer(m, put);
        foreach (var w in _wayfarers) if (w is { Stays: >= 0, Homeward: false } && w.To == m.Seat) foreach (int i in Callings.Goods) if (w.Bag[i] > 0.1) put(Families[Souls[w.Who].Family], w.Bag, i, w.Bag[i], false);
    }
    /// <summary>They buy what they came for, and a bed for the night. So does the driver of a coach that stands here, and each coach is seen to where it is kept.</summary>
    void StrangersBuy(Market m)
    {
        OrdersBought(m);
        foreach (var w in _wayfarers)
        {
            if (w.Waits && !w.Homeward || w.Coach >= 0 || w.Path != null || Places[w.To].Market != m || w.Stays < 0 && !(w.Homeward && w.Waits)) continue; var p = Souls[w.Who]; var f = Families[p.Family];
            if (w.Host >= 0 && !Families[w.Host].Gone) w.BedDay = Day; else Bed(f, w);
            if (w.To != m.Seat || w.Homeward) continue; var home = Places[f.Place].Market;
            foreach (var x in Needful) if (Lacks(f, x) - w.Bag[(int)x] is > 0 and var n) { double before = m.UnmetToday[(int)x]; Buy(f, null, m, x, n, Math.Max(home.Price[(int)x], home.Worth[(int)x] * 1.5), into: w.Bag); m.UnmetToday[(int)x] = Math.Min(m.UnmetToday[(int)x], before + n * 0.1); }
            if (p.Sick && Buy(f, null, m, Ware.Healing, 1, Math.Max(m.Worth[(int)Ware.Healing] * 3, f.Coins * 0.3)) >= 0.9) { if (_rng.Chance(0.45)) p.Sick = false; p.Health = Math.Min(1, p.Health + 0.1); }
        }
        foreach (var c in _coaches)
        {
            if (c.OnTheRoad) continue; var f = KeeperOf(c);
            if (c.At == m.Seat && c.At != c.Home) Bed(c.Owner != null ? Families[Souls[c.Driver].Family] : f, null);
            if (c.Home == m.Seat && c.At == c.Home) Mends(c, f, m);
        }
        void Bed(Family f, Wayfarer? w) { if (Buy(f, null, m, Ware.Lodging, 1, m.Worth[(int)Ware.Lodging] * 2) >= 0.5) { if (w != null) w.BedDay = Day; if (Souls[w?.Who ?? 0].Nature.Sociable > 0.5 && w != null) Buy(f, null, m, Ware.Cheer, 1, m.Worth[(int)Ware.Cheer] * 1.2); } }
    }
    /// <summary>A coach that has been knocked about gets new boards, iron and leather. A played owner's buys its horses' corn out of the till as well.</summary>
    void Mends(Coach c, Family f, Market m)
    {
        long before = f.Coins; if (BodyOf(c) is { Worn: > 0.08 } body && f.Coins > 2 * m.DaysPay)
        {
            double part = Math.Min(body.Worn, 0.12), done = 1; var kit = Callings.Of(Job.Coachman)!.Kit;
            foreach (var (w, n) in kit) { double lack = n * part - f.Stock[(int)w]; if (lack > 0.02) { double asked = m.UnmetToday[(int)w]; Buy(f, null, m, w, lack, m.Worth[(int)w] * 1.8); m.UnmetToday[(int)w] = Math.Min(m.UnmetToday[(int)w], asked + n * 0.02); } done = Math.Min(done, f.Stock[(int)w] / (n * part)); }
            if (done > 0.15) { foreach (var (w, n) in kit) f.Stock[(int)w] -= (float)(n * part * done); body.Worn -= part * done; }
        }
        long mended = before - f.Coins; c.Mending += mended; c.Costs += 0.04 * mended;
        if (c.Books is not { } own) return; double wants = own.Horses * (CornAtWork * 4) - own.Stock[(int)Ware.Grain]; if (own.Horses > 0 && wants > 0.5) Buy(own, null, m, Ware.Grain, wants, m.Worth[(int)Ware.Grain] * 2);
    }
    /// <summary>A played owner's horses eat out of the coach's own sack.</summary>
    void CoachHorsesEat()
    {
        foreach (var c in _coaches) if (c.Books is { Horses: > 0 } f)
        {
            double wants = f.Horses * (c.Left == Day || c.OnTheRoad ? CornAtWork : Season == 3 ? CornInWinter : 0), has = Math.Min(wants, f.Stock[(int)Ware.Grain]); f.Stock[(int)Ware.Grain] -= (float)has; f.Fed += 0.08 * ((wants > 0 ? has / wants : 1) - f.Fed);
            for (int n = f.Horses; n > 0; n--) if (_rng.Chance(1 / (HorseYears * World.DaysPerYear) + (f.Fed < 0.3 ? 0.04 * (0.3 - f.Fed) : 0))) { f.Horses--; HorsesDied++; }
        }
    }

    /// <summary>Whoever paid for a seat in a coach that no longer goes has their coins back, from its keeper as far as they have them.</summary>
    void Refund(Coach c)
    {
        foreach (var p in _passages) if (p.Coach == c.Id && p.Leaves < 0) { var f = KeeperOf(c); long back = Math.Min(p.Paid, Math.Max(0, f.Coins)); f.Coins -= back; p.Who.Coins += back; }
        _passages.RemoveAll(p => p.Coach == c.Id && p.Leaves < 0);
    }

    // ---- as a living ----

    /// <summary>What there is to be had by driving people and carrying things from a market, in coins a day, as far as anybody can tell: from how many have wanted to go lately and what they would give, and what has been asked for carrying, less corn and wear, shared with those who drive already.</summary>
    public double Coaching(Settlement s, int besides = 0) => Coaching(s, besides, out _);
    /// <summary>The same, with the share of their days it would take. Where few ask, a coach goes seldom and with one horse, with whoever has gathered meanwhile.</summary>
    double Coaching(Settlement s, int besides, out double busy)
    {
        busy = 0; if (!Coaches || s.Market.Seat != s.Id) return 0; var m = s.Market; double all = 0;
        // One coach serves every market round about, each as often as it pays.
        foreach (var (o, d) in Known(s))
        {
            double best = 0, takes = 0;
            _faresSought.TryGetValue((Math.Min(s.Id, o.Seat), Math.Max(s.Id, o.Seat)), out var x); int others = _coaches.Count(c => c.Home == s.Id || c.Home == o.Seat) - besides; double share = 1.0 / (1 + Math.Max(0, others));
            double riders = (x?[0] ?? 0) * (1 - AskedLately) * share, seat = (x?[1] ?? 0) * 0.75 * d / 1000, loads = CarryingADay(s.Id, o.Seat) * share * 0.75; if (riders <= 0 && loads <= 0) continue;
            foreach (int every in new[] { 2, 4, 8, 16 }) for (int h = 1; h <= 2; h++)
            {
                double brings = Math.Min(SeatsOf(h), riders * Math.Min(every, 12)) * 2 * seat + loads * every, costs = 2 * (h * CornAtWork * m.Price[(int)Ware.Grain] + d / CoachLasts * CoachWorth(m));
                if ((brings - costs) / every > best) { best = (brings - costs) / every; takes = 2.0 / every; }
            }
            if (busy + takes <= 1) { all += best; busy += takes; }
        }
        return all;
    }
    /// <summary>What a coachman's trade would bring somebody, or does, and how much of their days it takes. One who has driven for a while goes by the till.</summary>
    double CoachProspect(Soul p, Family f, Settlement s, out double busy)
    {
        var m = s.Market; busy = 0;
        if (CoachOf(f) is { } c && c.Driver == p.Id) { double tells = Math.Clamp((Day - c.Begun) / 60.0, 0, 1), heard = Coaching(Places[c.Home], 1, out double would); busy = Math.Clamp(tells * c.Runs / Math.Max(20.0, Day - c.Begun) + (1 - tells) * would, 0, 1); return Math.Max(0, tells * (c.Brings - c.Costs) + (1 - tells) * heard); }
        if (s.Id != m.Seat || CoachOf(f) != null) return 0; double brings = Coaching(s, 0, out busy); if (brings <= 0) return 0;
        if (f.Horses == 0) { double horse = m.HorseWent > 0 ? m.HorseWent : 3 * Carcass(m); if (!Places.Exists(o => o.Living && o.Market == m && o.Families.Exists(i => Families[i].Horses > 0)) || p.Calling != Job.Coachman && f.Coins < 1.1 * (horse + GearFor(f, Callings.Of(Job.Coachman)!, m))) return 0; brings -= horse / GearAhead; }
        if (p.Calling == Job.Coachman && Day - p.SinceDay > 90) return 0;       // they never got it on the road
        return brings - GearFor(f, Callings.Of(Job.Coachman)!, m) / GearAhead;      // and on the days it stands they do what else they can
    }
    /// <summary>What one more horse before the coach is worth to a household that lives by one, by the year.</summary>
    double PullsCoach(Family f, int nth)
    {
        if (!Coaches || nth > 2 || !f.Members.Exists(i => Souls[i].Calling == Job.Coachman)) return 0; var s = Places[f.Place]; double brings = CoachOf(f) is { } c && Day - c.Begun > 60 ? Math.Max(0, c.Brings - c.Costs) : Coaching(Places[s.Market.Seat], CoachOf(f) != null ? 1 : 0);
        return brings * World.DaysPerYear * (nth == 1 ? 0.7 : 0.25);
    }
}
