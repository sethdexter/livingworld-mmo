namespace LivingWorld.Sim;

/// <summary>What a room is fitted with, which decides what can be done in it.</summary>
public enum Fitting { Oven, Forge, Infirmary }

/// <summary>The numbers behind premises, all in one place.</summary>
public static class Workrooms
{
    public const int Kinds = 3;
    public static readonly string[] Names = { "bakehouse", "smithy", "infirmary" };
    /// <summary>How much of a day's work gets done at the hearth at home, and how much in a proper room.</summary>
    public const double AtHome = 0.72, InRoom = 1.12;
    public const int PatientsAtHome = 7, PatientsInRoom = 12;
    /// <summary>What it costs a household to fit one out: logs, bought at the market, and a builder's pay. A further place in it costs half.</summary>
    public static readonly int[] Logs = { 8, 10, 6 }, Labour = { 3000, 4500, 2500 };
    public const int Places = 2, MostPlaces = 6;
    /// <summary>Someone builds if they expect it to pay for itself within this many days, and can spare it: they keep this share of their coins.</summary>
    public const int PaysBackIn = 70;
    public const double KeepsBack = 0.4;
    /// <summary>What the town's charter asks of every place in a workroom each day. It is what makes an empty one worth giving up.</summary>
    public const int Rate = 8;
    /// <summary>A room is given up when it has been emptier than this for a while.</summary>
    public const double TooEmpty = 0.2;
    public const int LowestFee = 10, HighestFee = 800, FirstFee = 60;
    public const double FeeStep = 0.05;
    /// <summary>What a metre's walk is worth, in coins, to someone choosing between two rooms.</summary>
    public const double MetreCosts = 0.04;

    public static Fitting? For(Job j) => j switch { Job.Baker => Fitting.Oven, Job.Smith => Fitting.Forge, Job.Healer => Fitting.Infirmary, _ => null };
}

/// <summary>
/// A room with the gear for a trade in it. Whoever fitted it out works there for nothing and lets the other places by
/// the day. It stands in a house, or where a settler built it.
/// </summary>
public sealed class Premise
{
    public int Id { get; init; }
    public Fitting Fitting { get; init; }
    /// <summary>The house it is in, or -1 for one a settler set up on open ground.</summary>
    public int House { get; init; } = -1;
    public Point At { get; init; }
    /// <summary>The household that owns it, or -1: then it is a settler's, or the town's if <see cref="Settler"/> is null too.</summary>
    public int Owner { get; internal set; } = -1;
    public Settler? Settler { get; internal set; }
    public bool TownOwned => Owner < 0 && Settler == null;
    public int Places { get; internal set; }
    /// <summary>What a day in it costs anyone but the owner.</summary>
    public int Fee { get; internal set; }
    public int Used { get; internal set; }
    /// <summary>How many of those in it today pay for their place.</summary>
    public int Let { get; internal set; }
    public long Taken { get; internal set; }
    /// <summary>How full it has been lately, from 0 to 1.</summary>
    public double Busy { get; internal set; } = 0.5;
    /// <summary>False once it has been given up. The record stays, so that numbers keep their meaning.</summary>
    public bool Stands { get; internal set; } = true;
    internal readonly List<Settler> Paid = new();       // settlers who have paid for today
    internal int PaidDay = -1;
}

/// <summary>
/// Where work is done. Anyone can bake at a hearth, but an oven bakes half as much again, so those without one rent
/// a place in somebody's, those with coins to spare fit out their own when rents are high, and a room nobody comes
/// to is given up. How many there are, where, and what they charge is nobody's plan.
/// </summary>
public sealed partial class World
{
    readonly List<Premise> _premises = new();
    readonly List<Premise>[] _rooms = Enumerable.Range(0, Workrooms.Kinds).Select(_ => new List<Premise>()).ToArray();   // those open today
    readonly int[] _without = new int[Workrooms.Kinds];         // how many looked for a place today and found none worth it

    public IReadOnlyList<Premise> Premises => _premises;

    /// <summary>Whether it can be worked in: standing, and the house round it whole. A siege that burns houses takes their workrooms too.</summary>
    public bool Usable(Premise r) => r.Stands && (r.House < 0 || Houses[r.House].Stage == House.Finished);

    /// <summary>The town as it is found: about every third household of a trade has its own room.</summary>
    void FoundPremises()
    {
        int n = 0;
        foreach (var p in People)
            if (p.Side == Side.Town && Workrooms.For(p.Job) is { } f && Households[p.Household].House >= 0 && ++n % 3 == 0 && RoomOf(p.Household, f) == null)
                AddRoom(f, p.Household, Workrooms.Places);
    }

    Premise AddRoom(Fitting f, int household, int places)
    {
        int house = Households[household].House;
        var r = new Premise { Id = _premises.Count, Fitting = f, House = house, At = PlotOf(Houses[house]).At, Owner = household, Places = places, Fee = GoingFee(f) };
        _premises.Add(r);
        return r;
    }

    /// <summary>What a day's place goes for: the middle of what is asked, as anyone who asks around would hear.</summary>
    public int GoingFee(Fitting f)
    {
        var fees = _rooms[(int)f].ConvertAll(r => r.Fee);
        if (fees.Count == 0) return Workrooms.FirstFee;
        fees.Sort();
        return fees[fees.Count / 2];
    }

    Premise? RoomOf(int household, Fitting f)
    {
        foreach (var r in _premises) if (r.Stands && r.Owner == household && r.Fitting == f) return r;
        return null;
    }

    /// <summary>Before dawn, with the market: which rooms are open today.</summary>
    void ListPremises()
    {
        if (_premises.Count == 0 && Day == 0) FoundPremises();
        for (int f = 0; f < Workrooms.Kinds; f++) { _rooms[f].Clear(); _without[f] = 0; }
        foreach (var r in _premises)
        {
            r.Used = r.Let = 0;
            if (Usable(r)) _rooms[(int)r.Fitting].Add(r);
        }
    }

    /// <summary>What a day in a proper room is worth to someone: the difference it makes to what they earn.</summary>
    double RoomWorth(Person p) => Math.Max(150, p.Income) * (Workrooms.InRoom / Workrooms.AtHome - 1) * 0.75;

    /// <summary>In the morning: their own room if they have one, or the best of a few they know of, if it is worth its price and the walk.</summary>
    void FindRoom(Person p, Household purse)
    {
        if (Workrooms.For(p.Job) is not { } f || p.Job != Job.Healer && (p.Inputs <= 0 || p.Stock >= StockLimit(p.Job))) return;
        var rooms = _rooms[(int)f];
        Premise? best = null; double bestCost = RoomWorth(p);
        foreach (var r in rooms)
            if (r.Owner == p.Household && r.Used < r.Places) { best = r; break; }
        if (best == null && rooms.Count > 0)
        {
            var home = HomeOf(p);
            for (int i = 0; i < 8; i++)
            {
                var r = rooms[_rng.Next(rooms.Count)];
                double cost = r.Fee + Map.Distance(home, r.At) * Workrooms.MetreCosts;
                if (r.Used < r.Places && cost < bestCost && purse.Coins >= r.Fee) { best = r; bestCost = cost; }
            }
        }
        p.RoomDay = Day; p.Room = -1;
        if (best == null) { _without[(int)f]++; return; }
        best.Used++;
        if (best.Owner != p.Household)
        {
            purse.Coins -= best.Fee; p.EarnedToday -= best.Fee;
            PayOwner(best, best.Fee);
            best.Let++;
        }
        p.Room = best.Id;
        if (p.Job == Job.Healer) _healerSlots += Workrooms.PatientsInRoom - Workrooms.PatientsAtHome;
        Note(p, best.Owner == p.Household ? $"works in the family's {Workrooms.Names[(int)f]}" : $"takes a place in a {Workrooms.Names[(int)f]} for {best.Fee}");
    }

    double RoomEffort(Person p) => Workrooms.For(p.Job) == null ? 1 : p.RoomDay == Day && p.Room >= 0 ? Workrooms.InRoom : Workrooms.AtHome;

    /// <summary>The takings go to whoever owns the room, less the town's sixteenth. A room without an owner is the town's.</summary>
    void PayOwner(Premise r, long fee)
    {
        r.Taken += fee;
        long tax = r.TownOwned ? 0 : fee / 16;
        Treasury += r.TownOwned ? fee : tax;
        if (r.Settler != null) r.Settler.Pay(fee - tax);
        else if (r.Owner >= 0) Households[r.Owner].Coins += fee - tax;
    }

    void PremisesEndDay()
    {
        foreach (var r in _premises)
        {
            if (!r.Stands) continue;
            if (r.Owner >= 0 && Households[r.Owner].Members.Count == 0) r.Owner = -1;      // nobody left: it falls to the town
            if (!Usable(r)) continue;
            double full = (double)r.Used / r.Places;
            r.Busy += (full - r.Busy) / 10;
            // Full of paying hands: ask for more. Half empty: ask for less.
            if (full >= 0.99 && r.Let > 0) r.Fee += Math.Max(1, (int)(r.Fee * Workrooms.FeeStep));
            else if (full < 0.5 && (r.Settler == null || r.Let > 0)) r.Fee = (int)(r.Fee * (1 - Workrooms.FeeStep));
            r.Fee = Math.Clamp(r.Fee, Workrooms.LowestFee, Workrooms.HighestFee);
            if (r.Owner >= 0) { long rate = Math.Min(Households[r.Owner].Coins, Workrooms.Rate * r.Places); Households[r.Owner].Coins -= rate; Treasury += rate; }
            if (r.Settler != null || r.Busy > Workrooms.TooEmpty) continue;
            r.Stands = false;
        }
        foreach (var p in People)
            if ((p.Id + Day) % 10 == 0 && p.Alive && p.Side == Side.Town && !p.Sick && p.JailDays == 0 && Workrooms.For(p.Job) is { } f) ThinkOfRoom(p, f);
    }

    /// <summary>Now and then someone in a trade reckons up what a room of their own, or a bigger one, would bring in.</summary>
    void ThinkOfRoom(Person p, Fitting f)
    {
        var home = Households[p.Household];
        if (home.House < 0 || p.RoomDay != Day) return;        // only those who went looking this morning know what it costs
        var own = RoomOf(home.Id, f);
        double spare = home.Coins * (1 - Workrooms.KeepsBack);
        // Others will come if there are more in the trade today than there are places for them.
        bool wanted = _without[(int)f] > 0 && _rooms[(int)f].Sum(r => r.Places - r.Used) < _without[(int)f];
        double rent = wanted ? GoingFee(f) : 0;
        if (own != null)
        {
            if (own.Busy < 0.9 || own.Places >= Workrooms.MostPlaces || !wanted) return;
            double half = Cost(f) * 0.5;
            if (half > spare || half > rent * Workrooms.PaysBackIn) return;
            if (FitOut(p, home, f, 0.5)) { own.Places++; Note(p, $"makes room for one more in the {Workrooms.Names[(int)f]}"); }
            return;
        }
        // An old room of the town's is cheaper than a new one, if there is one to be had.
        foreach (var r in _rooms[(int)f])
        {
            if (!r.TownOwned || Cost(f) * 0.5 > spare) continue;
            long price = (long)(Cost(f) * 0.5);
            home.Coins -= price; Treasury += price; r.Owner = home.Id;
            Note(p, $"buys a {Workrooms.Names[(int)f]} from the town");
            return;
        }
        double saves = p.Room >= 0 ? (_premises[p.Room].Owner == home.Id ? 0 : _premises[p.Room].Fee) : RoomWorth(p);
        if (Cost(f) > spare || Cost(f) > (saves + rent * (Workrooms.Places - 1)) * Workrooms.PaysBackIn) return;
        if (!FitOut(p, home, f, 1)) return;
        AddRoom(f, home.Id, Workrooms.Places);
        Note(p, $"fits out a {Workrooms.Names[(int)f]} at home");
        Log("town", $"{p.Name} opens a {Workrooms.Names[(int)f]}.");
    }

    double Cost(Fitting f) => Workrooms.Logs[(int)f] * AveragePrice[(int)Good.Wood] + Workrooms.Labour[(int)f];

    /// <summary>Buys the timber and pays a builder. False if there is no timber or no builder to be had.</summary>
    bool FitOut(Person p, Household home, Fitting f, double share)
    {
        Person? builder = null;
        for (int i = 0; i < 60 && builder == null; i++)
            if (People[_rng.Next(People.Count)] is { Alive: true, Job: Job.Builder, Side: Side.Town, Household: >= 0 } b) builder = b;
        if (builder == null) return false;
        int logs = (int)Math.Ceiling(Workrooms.Logs[(int)f] * share);
        int got = Buy(p, home, Good.Wood, logs, (int)(AveragePrice[(int)Good.Wood] * 1.5));
        long pay = (long)(Workrooms.Labour[(int)f] * share);
        if (got < logs || home.Coins < pay) { home.Wood += got; return false; }
        home.Coins -= pay; PayWithTax(builder, pay);
        return true;
    }

    // ---- settlers ----

    /// <summary>A settler opens a room where they have built the gear for it. Townsfolk of the trade may come and rent a place.</summary>
    public Premise? OpenRoom(Settler who, Fitting f, Point at, int places = Workrooms.Places)
    {
        if (!_settlers.Contains(who) || !Enum.IsDefined(f)) return null;
        foreach (var r in _premises) if (r.Stands && r.Settler == who && Map.Distance(r.At, at) < 3) return null;
        var room = new Premise { Id = _premises.Count, Fitting = f, At = at, Settler = who, Places = Math.Clamp(places, 1, Workrooms.MostPlaces), Fee = GoingFee(f) };
        _premises.Add(room);
        who.Touch();
        return room;
    }

    /// <summary>Closes a settler's own room, as when its gear is taken down.</summary>
    public bool CloseRoom(Settler who, Premise r)
    {
        if (r.Settler != who || !r.Stands || !_premises.Contains(r)) return false;
        r.Stands = false; who.Touch();
        return true;
    }

    /// <summary>Sets what a settler asks for a day in their room. It drifts from there with how full the room is, as everyone's does.</summary>
    public bool SetFee(Settler who, Premise r, int fee)
    {
        if (r.Settler != who || !r.Stands) return false;
        r.Fee = Math.Clamp(fee, Workrooms.LowestFee, Workrooms.HighestFee); who.Touch();
        return true;
    }

    /// <summary>The room of a kind someone is standing at, or null.</summary>
    public Premise? RoomAt(Fitting f, Point at)
    {
        Premise? best = null; double near = HireBoard.Near;
        foreach (var r in _premises)
            if (r.Fitting == f && Usable(r) && Map.Distance(r.At, at) is var d && d <= near) { best = r; near = d; }
        return best;
    }

    /// <summary>Whether a settler may work in a room today: it is theirs, or they have paid.</summary>
    public bool MayUse(Settler who, Premise r) => Usable(r) && (r.Settler == who || r.PaidDay == Day && r.Paid.Contains(who));

    /// <summary>Pays for a place in somebody's room for the rest of today. False if it is full, shut, or more than they have.</summary>
    public bool RentRoom(Settler who, Premise r)
    {
        if (!_settlers.Contains(who) || !_premises.Contains(r) || !Usable(r) || MayUse(who, r) || r.Used >= r.Places || who.Coins < r.Fee || r.TownOwned && Wanted(who) || r.Owner >= 0 && Households[r.Owner].Members.Any(id => Shuns(id, who))) return false;
        if (r.PaidDay != Day) { r.Paid.Clear(); r.PaidDay = Day; }
        who.Pay(-r.Fee); PayOwner(r, r.Fee);
        r.Used++; r.Let++; r.Paid.Add(who);
        Dealt(who, r.Owner);
        return true;
    }
}
