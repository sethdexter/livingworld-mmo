namespace LivingWorld.Sim;

public sealed partial class Coach
{
    /// <summary>The played owner who has the reins at this moment. Nobody else drives it meanwhile.</summary>
    public Settler? Held { get; internal set; }
    /// <summary>The market an owner is driving it to themselves, with whoever and whatever is aboard, and since which day. Null when they have promised nobody anything.</summary>
    public int? Bound { get; internal set; }
    internal int BoundOn;
    /// <summary>The market its owner has told the driver to go to on the next morning, whether it pays or not.</summary>
    public int? Sent { get; internal set; }
    /// <summary>Those of the land who sit in it because its owner took them up, and not for a day's going that was reckoned in the morning.</summary>
    public readonly List<int> TakenUp = new();
    /// <summary>The last hour worked out when they were set down: until a later one is shown they are seen on the benches still.</summary>
    public long DownFrom = long.MaxValue;
    /// <summary>Whether it is finished, and how far it is built. A household's is always finished.</summary>
    public bool Ready => Own?.Ready ?? true;
    public double Built => Own is { Ready: false } o ? o.Built / Callings.Of(Job.Coachman)!.KitDays : 1;
    public double TeamFed => Books?.Fed ?? 1;
}

/// <summary>
/// A wagon company of somebody played: wagons of their own, of the same planks, iron and leather as a household's, with real horses that eat real
/// corn, driven by themselves or by somebody of the land for a day's pay. What such a wagon takes lies in its own till until its owner takes it out.
/// </summary>
public sealed partial class Realm
{
    /// <summary>How far from the edge of a market square a wagon may stand and still be found by whoever would ride or send.</summary>
    const double BySquare = 28;
    /// <summary>The market a wagon at a spot stands by, or null.</summary>
    public Settlement? MarketBy(Point at) => Places.Find(s => s.Living && s.Market.Seat == s.Id && Map.Distance(at, s.Centre) < s.Streets.SquareAt(Math.Atan2(at.Y - s.Centre.Y, at.X - s.Centre.X)) + BySquare);
    public IEnumerable<Coach> CoachesOf(Settler who) => _coaches.Where(c => c.Owner == who);
    bool Stationed(Coach c) => MarketBy(c.Stand)?.Id == c.At;
    /// <summary>Whether its hired driver has it out, today or for longer.</summary>
    public bool DriverOut(Coach c) => c.Driver >= 0 && (c.OnTheRoad || c.At != c.Home || _rode.ContainsKey(c.Driver));

    /// <summary>Why nobody can build one with its horse's place at a spot and its length behind that, or null.</summary>
    public string? WhyNoWagon(Settler who, Point at, double facing)
    {
        if (Child(who)) return "You are too young for that."; if (MarketBy(at) == null) return "Build it by a market square, where people look for a ride.";
        foreach (var (w, n) in Callings.Of(Job.Coachman)!.Kit) if (who.Has(w) < n) return $"It takes {string.Join(", ", Callings.Of(Job.Coachman)!.Kit.Select(k => Counted((int)k.N, k.W)))}. You have not got them all with you.";
        var near = MarketBy(at)!; for (double k = -7; k <= 1; k += 2) { var p = new Point(at.X + k * Math.Cos(facing), at.Y + k * Math.Sin(facing)); if (Land.Wet(p) || !near.Streets.Open(p) || near.Streets.OnPlot(p, 1.4)) return "There is no room for it here. It is seven paces long."; }
        return _coaches.Exists(o => Map.Distance(o.Stand, at) < 7) ? "Another wagon stands here." : null;
    }
    /// <summary>Whether somebody could be set down here: on dry ground, and in nobody's house.</summary>
    public bool Clear(Point p) => !Land.Wet(p) && (Village(p) is not { } s || s.Streets.Open(p) && !s.Streets.OnPlot(p));
    /// <summary>The planks, the iron and the leather go into a wagon that stands where it is begun. It takes some days' work yet.</summary>
    public Coach? BeginWagon(Settler who, Point at, double facing)
    {
        if (WhyNoWagon(who, at, facing) != null) return null; foreach (var (w, n) in Callings.Of(Job.Coachman)!.Kit) who.Spend(w, (int)n); var s = MarketBy(at)!;
        var c = new Coach { Id = _coachesBegun++, Owner = who, Home = s.Id, At = s.Id, Begun = Day, Stand = at, Facing = facing, Books = new Family { Id = -1, Place = s.Id }, Own = new Workshop { Job = Job.Coachman } };
        c.Fare = FirstFare(c); _coaches.Add(c); who.Touch(); return c;
    }
    public string BuildsWagon(Settler who, Coach c)
    {
        if (c.Owner != who || c.Own is not { Ready: false } body) return "It is finished."; double left = who.DayLeft(Day); if (left < 0.01) return "You have done a day's work. Your back will have no more of it until you have slept.";
        double days = Callings.Of(Job.Coachman)!.KitDays; body.Built = Math.Min(days, body.Built + Strength(who, Math.Min(left, days - body.Built), Ware.Hammer)); body.Ready = body.Built >= days - 0.01; who.Touch();
        return body.Ready ? "It is finished. Put a horse to it and corn in the sack, and it can go." : $"It comes along. About {days - body.Built:0.#} days' work are left.";
    }

    /// <summary>For looking at one: a finished wagon with a horse, corn and some coins in the till, by the square of a village. Null if there is no room. Only the picture run and tests use this.</summary>
    public Coach? OutfitWagon(Settler who, Settlement s)
    {
        foreach (var (w, n) in Callings.Of(Job.Coachman)!.Kit) while (who.Has(w) < n && who.Take(w, 1) > 0) { }
        for (int i = 0; i < 480; i++)
        {
            double a = i * Math.PI / 24, far = s.Streets.SquareAt(a) - 4 + i / 48 * 3; if (BeginWagon(who, new(s.Centre.X + far * Math.Cos(a), s.Centre.Y + far * Math.Sin(a)), a + Math.PI / 2) is not { } c) continue;
            c.Own!.Built = Callings.Of(Job.Coachman)!.KitDays; c.Own.Ready = true; c.Books!.Horses = 2; c.Books.Stock[(int)Ware.Grain] = 30; c.Fare *= 2; MoveTill(who, c, 1000); return c;
        }
        return null;
    }

    /// <summary>For looking at one with people in it: some of a wagon's own village have made up their minds to go to another market and wait for a ride. Only the picture run uses this.</summary>
    public void OutfitRiders(Coach c, int to, int count)
    {
        double seat = Seat(c, Between(c.At, to)); foreach (var p in Souls.Where(p => CouldGo(p) && Families[p.Family] is var f && Places[f.Place].Id == c.At && f.Coins > 3 * seat && !_wayfarers.Exists(w => w.Who == p.Id)).Take(count).ToList()) _wayfarers.Add(new Wayfarer { Who = p.Id, To = to, Reason = Reason.Trade, Gives = seat, Since = Day, Waits = true });
    }

    // ---- what it runs on ----

    public string HorseIn(Settler who, Coach c)
    {
        if (c.Owner != who || !who.HasHorse || who.Hitched || who.Riding) return "You have no horse free to put to it."; var f = c.Books!; if (f.Horses >= 2) return "Two are as many as it takes."; if (DriverOut(c)) return "It is out.";
        if (who.Weight > who.Limit - who.BySaddle) return "You carry too much without its saddlebags."; f.Fed = (f.Fed * f.Horses + who.HorseFed) / (f.Horses + 1); f.Horses++; who.HasHorse = false; who.Touch(); return "It stands to the wagon now, and eats from the wagon's sack.";
    }
    public string HorseOut(Settler who, Coach c, Point at)
    {
        if (c.Owner != who || c.Books!.Horses < 1 || who.HasHorse || c.Held != null || DriverOut(c)) return "Not now."; c.Books.Horses--; who.HasHorse = true; who.Wear(Slings.Saddlebags, true); who.Riding = false; who.HorseFed = c.Books.Fed; who.HorseWord = ""; who.HorseDry = 0; who.HorseDrank = true; who.HorseAt = at; who.Touch(); return "You take it by the halter.";
    }
    /// <summary>Corn into the wagon's sack, or, with less than nothing, out of it.</summary>
    public void MoveCorn(Settler who, Coach c, int n)
    {
        if (c.Owner != who) return; var stock = c.Books!.Stock; if (n > 0) { n = Math.Min(n, who.Has(Ware.Grain)); if (n > 0 && who.Spend(Ware.Grain, n)) stock[(int)Ware.Grain] += n; }
        else stock[(int)Ware.Grain] -= who.Take(Ware.Grain, Math.Min(-n, (int)stock[(int)Ware.Grain])); who.Touch();
    }
    /// <summary>Coins into the till, or, with less than nothing, out of it. The till goes where the wagon goes.</summary>
    public void MoveTill(Settler who, Coach c, long n) { if (c.Owner != who) return; n = n > 0 ? Math.Min(n, who.Coins) : -Math.Min(-n, Math.Max(0, c.Books!.Coins)); who.Pay(-n); c.Books!.Coins += n; who.Touch(); }
    /// <summary>What is asked for a kilometre. A full wagon must pay for its going, or none would send it.</summary>
    public void AskFare(Settler who, Coach c, double fare) { if (c.Owner == who) c.Fare = Math.Clamp(fare, 0.1, 10_000); }

    // ---- who drives ----

    /// <summary>A day's pay is for the whole day; between two markets is a few hours, and the rest is their own. So is the reckoning of a household that drives its own (<see cref="Drives"/>).</summary>
    const double DriversPart = 0.5;
    /// <summary>What somebody of a village would want for a day on the box of a wagon that stands by their market, or why they would not. They are people of the land, and go home when it does.</summary>
    public (long Asks, string? No) DriverAsks(Coach c, int id)
    {
        var p = Souls[id]; if (c.Owner == null || !c.Ready || c.Driver >= 0 || c.Held != null || !CouldGo(p, true) || _coaches.Exists(o => o.Driver == id)) return (0, "It is not work for them.");
        var f = Families[p.Family]; if (Places[f.Place].Market.Seat != c.At) return (0, "They live too far from it."); if (Shuns(f, c.Owner)) return (0, "They want nothing to do with you."); return ((long)Math.Ceiling(Asks(p) * DriversPart * (0.9 + 0.3 * p.Nature.Careful)), null);
    }
    public string HiresDriver(Settler who, Coach c, int id)
    {
        if (c.Owner != who) return "It is not yours."; var (asks, no) = DriverAsks(c, id); if (no != null) return no; c.Driver = id; c.Wage = (int)asks; c.Home = c.At; who.Touch();
        return $"{Souls[id].Name} will drive it for {asks:N0} coins a day on the road, out of the till. They go on a morning when what is to be carried pays for it, or when you send them.";
    }
    public string Sends(Settler who, Coach c, int to)
    {
        if (c.Owner != who || c.Driver < 0 || DriverOut(c)) return "They have it out."; if (c.Sent == to) { c.Sent = null; return "They stay, unless it pays."; } if (c.Till < c.Wage) return $"There is not a day's pay of {c.Wage:N0} coins in the till."; if (!CoachGoes(c).Any(g => g.To == to)) return "They will not take that road, or cannot.";
        c.Sent = to; who.Touch(); return $"They will go to {Places[to].Name} in the morning with whatever there is, and come home after.";
    }
    public string LetsDriverGo(Settler who, Coach c) { if (c.Owner != who || c.Driver < 0) return ""; if (DriverOut(c)) return "They have it out. Wait until they are home with it."; string name = Souls[c.Driver].Name; c.Driver = -1; c.Sent = null; Refund(c); who.Touch(); return $"{name} gives you back the reins."; }

    public string? WhyNoReins(Settler who, Coach c) =>
        c.Owner != who ? "It is not yours to drive." : !c.Ready ? "It is not finished." : c.Driver >= 0 ? $"{Souls[c.Driver].Name} drives it. Let them go first." : c.Held != null ? "You have the reins." : c.Books!.Horses < 1 ? "It has no horse." : c.Books.Fed < 0.15 ? "The horse is too weak. It wants corn." : WearOf(c) >= 1 ? "It is past driving. It wants planks and iron from the till at a market." : who.Riding || who.Hitched ? "Not with what you have in hand." : null;
    /// <summary>The owner takes the reins, and it goes where they turn it until they let them go.</summary>
    public string TakesReins(Settler who, Coach c) { if (WhyNoReins(who, c) is { } no) return no; c.Held = who; c.Left = Day; who.Touch(); return "You climb onto the box and take the reins."; }
    public void LetsReins(Coach c) { c.Held?.Touch(); c.Held = null; }
    /// <summary>How fast a wagon goes behind its horses, as a part of a ridden horse's pace.</summary>
    public double DrivesAt(Coach c) => 0.85 * PaceOf(c.Books!) / CoachPace;

    /// <summary>What there is to be taken from here to each other market this moment: who would ride, what it weighs, and what it all pays down.</summary>
    public IEnumerable<(int To, double Metres, long Seat, List<int> Riders, int Loads, double Kg, long Pays)> Offers(Coach c)
    {
        if (c.Bound != null || !c.Ready || !Stationed(c)) yield break; int seats = Math.Max(1, SeatsOf(KeeperOf(c).Horses));
        foreach (var (o, _) in Known(Places[c.At]))
        {
            double d = Between(c.At, o.Seat); if (d > 1e8) continue; var asks = Asking(c, o.Seat, d).Take(seats).ToList(); var loads = Freight(c, o.Seat, d, (seats - asks.Count) * SeatKg + 20);
            yield return (o.Seat, d, Seat(c, d), asks.Select(w => w.Who).ToList(), loads.Count, loads.Sum(l => l.Kg), loads.Sum(l => l.Pays));
        }
    }
    /// <summary>The owner sets off for a market: whoever would go there and has come to the wagon gets in and pays, and what is to be carried is loaded.</summary>
    public string SetsOffFor(Settler who, Coach c, int to, Func<int, bool> here)
    {
        if (c.Held != who) return "You have not got the reins."; if (c.Bound != null) return "You are bound somewhere already."; if (!Stationed(c)) return "There is nobody here to take."; double d = Between(c.At, to); if (to == c.At || d > 1e8) return "There is no road there.";
        var f = c.Books!; long had = f.Coins; int seats = Math.Max(1, SeatsOf(f.Horses)); var asks = Asking(c, to, d).Where(w => here(w.Who)).Take(seats).ToList(); var loads = Freight(c, to, d, (seats - asks.Count) * SeatKg + 20); c.TakenUp.Clear();
        foreach (var w in asks) { long seat = Seat(c, d); Families[Souls[w.Who].Family].Coins -= seat; w.Fare = seat; Takes(c, f, seat); w.Coach = c.Id; w.Waits = false; c.TakenUp.Add(w.Who); c.Carried++; if (!w.Homeward) WentByCoach++; }
        Loaded(c, f, to, loads); foreach (var p in _passages) if (p.Coach == c.Id && p.Leaves < 0 && p.To == to) p.Leaves = Day; c.Bound = to; c.BoundOn = Day; c.DownFrom = long.MaxValue; c.Runs++; who.Touch();
        return $"You are bound for {Places[to].Name}, with {(asks.Count == 0 ? "nobody" : asks.Count == 1 ? "one" : asks.Count.ToString())} aboard and {loads.Sum(l => l.Kg):0} kg to carry. {f.Coins - had:N0} coins are in the till for it.";
    }
    /// <summary>Another player gets in for where the owner is bound. Null when done, or why not.</summary>
    public string? RidesAlong(Settler who, Coach c)
    {
        if (c.Bound is not { } to || c.Owner == who) return "It does not go."; if (_passages.Exists(p => p.Who == who && p.Coach == c.Id)) return null; if (_passages.Exists(p => p.Who == who && p.Leaves < 0)) return "You have a seat paid for already."; if (c.TakenUp.Count + _passages.Count(p => p.Coach == c.Id) >= Math.Max(1, SeatsOf(c.TeamOf))) return "Every seat in it is taken.";
        long price = Seat(c, Between(c.At, to)); if (who.Coins < price) return $"A seat is {price:N0} coins, and you have not got them."; who.Pay(-price); Takes(c, c.Books!, price); c.Carried++; _passages.RemoveAll(p => p.Who == who); _passages.Add(new Passage { Who = who, Coach = c.Id, From = c.At, To = to, Paid = price, Booked = Day, Leaves = Day }); return null;
    }

    /// <summary>It has rolled on under its owner's hands. By a market it is theirs from then on, and where it was bound everybody gets down and the loads are handed over. Says what came of it, or null.</summary>
    public string? Rolled(Coach c, Point at, double facing)
    {
        double did = Map.Distance(c.Stand, at); c.Stand = at; c.Facing = facing; c.Left = Day; if (did < 60) { c.Driven += did; if (c.Own is { } body) { body.Worn += did / CoachLasts; body.UsedOn = Day; } }
        if (MarketBy(at) is not { } s || s.Id == c.At || c.Bound is { } to && to != s.Id) return null; int from = c.At; c.At = c.Home = s.Id; c.Came = Day; if (c.Bound == null) return $"You are in {s.Name}.";
        var f = c.Books!; long had = f.Coins; int loads = _loads.Count(l => l.Coach == c.Id); c.Bound = null; Unloaded(c, f, from); foreach (var w in _wayfarers.ToArray()) if (w.Coach == c.Id) { w.Coach = -1; Arrives(w); } _passages.RemoveAll(p => p.Coach == c.Id && p.Leaves >= 0);
        return $"You are in {s.Name}. {(c.TakenUp.Count > 0 ? "Whoever rode gets down. " : "")}{(loads > 0 ? "What you carried is handed over. " : "")}{(f.Coins > had ? $"{f.Coins - had:N0} coins more are in the till." : "")}".TrimEnd();
    }
    /// <summary>Everybody who was taken up is down from it, and about the village.</summary>
    public void AllDown(Coach c) { if (c.Bound == null) c.TakenUp.Clear(); }

    /// <summary>The morning of played owners' wagons: a driver who is dead, gone or taken drives no more, and whoever has sat two days in a wagon that does not get on walks.</summary>
    void OwnedDay()
    {
        foreach (var c in _coaches)
        {
            if (c.Owner == null) continue;
            if (c.Driver >= 0 && Souls[c.Driver] is var p && (!p.Alive || p.Played || p.Family < 0 || p.Clan >= 0 || p.Jail >= 0 || Families[p.Family].Gone || c.At == c.Home && !c.OnTheRoad && Places[Families[p.Family].Place].Market.Seat != c.Home))
            {
                Refund(c); c.Driver = -1; if (c.OnTheRoad) { c.Stand = TownPlan.Along(c.Path!, c.Gone); c.Bound = c.To; c.BoundOn = Day - 2; c.TakenUp.Clear(); c.TakenUp.AddRange(_wayfarers.Where(w => w.Coach == c.Id).Select(w => w.Who)); c.To = -1; }      // it stands on the road where they left it
                c.Owner.Touch();
            }
            if (c.Bound == null) { c.TakenUp.Clear(); continue; }
            foreach (int i in c.TakenUp) Busy(Souls[i]); if (Day - c.BoundOn < 2) continue;
            foreach (var w in _wayfarers) if (w.Coach == c.Id)
            {
                long back = Math.Min(w.Fare, Math.Max(0, c.Books!.Coins)); c.Books.Coins -= back; Families[Souls[w.Who].Family].Coins += back; w.Coach = -1; w.Fare = 0;
                var way = Over.Way(c.Stand, Places[w.Homeward ? Families[Souls[w.Who].Family].Place : w.To].Centre); if (way.Path != null) { w.Path = way.Path; w.Metres = way.Metres; w.Gone = w.Before = 0; Souls[w.Who].Taken = -1; } else Home_LaterFrom(w);
            }
            c.TakenUp.Clear();
        }
        void Home_LaterFrom(Wayfarer w) { w.Homeward = true; Arrives(w); }
    }
}
