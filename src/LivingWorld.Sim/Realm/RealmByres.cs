namespace LivingWorld.Sim;

public sealed partial class Structure
{
    /// <summary>What people call a building of this plan.</summary>
    public static string Called(string plan) => IsByre(plan) ? "cattle shed" : plan == Realm.MintPlan ? "mint" : plan.Replace('_', ' ');
    public static bool IsByre(string plan) => plan.StartsWith("byre", StringComparison.Ordinal);
    /// <summary>How many grown beasts a cattle shed has room for, side by side along the back: two to each two metres.</summary>
    public static int Stalls(string plan) => IsByre(plan) ? Plans[plan].Wide * 2 : 0;
    /// <summary>Where the beast in a stall stands, counted from one end, with its head to the trough at the back.</summary>
    public static (Point At, double Facing) Stall(in Plot shed, string plan, int number)
    {
        double x = -Plans[plan].Wide + 0.5 + number, z = -0.55, cos = Math.Cos(shed.Facing), sin = Math.Sin(shed.Facing);
        return (new(shed.At.X + z * cos - x * sin, shed.At.Y + z * sin + x * cos), shed.Facing + Math.PI);
    }
    /// <summary>The ground before the open side, so many metres from it.</summary>
    public static Point Before(in Plot shed, double metres) => new(shed.At.X + (2 + metres) * Math.Cos(shed.Facing), shed.At.Y + (2 + metres) * Math.Sin(shed.Facing));
}

public sealed partial class Family
{
    /// <summary>The shed their beasts stand in, once they have begun one or taken one over.</summary>
    internal Structure? Shed;
    /// <summary>It, if it is up and still theirs.</summary>
    public Structure? Byre => Shed is { Done: true } b && (b.Owner == Id && Id >= 0 || b.Keeper != null) ? b : null;
    /// <summary>How many stalls it has, and how many of the beasts that eat grass by the house stand in it: oxen and horses first, and then as many others as there is room for.</summary>
    public int Stalls => Byre is { } b ? Structure.Stalls(b.Plan) : 0;
    internal double HousedHerd => Math.Min(Herd, Math.Max(0, Stalls - Oxen - Horses - Foals.Count));
    internal double Housed => HousedHerd + Math.Min(Stalls, Oxen + Horses + Foals.Count);
}

public sealed partial class Croft
{
    /// <summary>How much heart this winter's dung has put into it.</summary>
    public double Dunged { get; internal set; }
}

/// <summary>
/// Cattle sheds. Nobody is given one: a household with beasts reckons what a roof over them would bring it in dung, milk and beasts that live, against
/// what the timber and the days would cost, and raises one beside the house out of its own logs, or buys the planks and the builders if it has the coin.
/// What is mucked out of it goes onto their strips in winter, and that is most of what it pays them.
/// </summary>
// shortcut: a played person raises none this way; theirs comes piece by piece out of the builder's menu, when that part is built.
public sealed partial class Realm
{
    /// <summary>How much of what a beast dies of at grass a dry stall keeps from it, and what a cow in one gives in winter beside a summer's day.</summary>
    const double StallSaves = 0.5, StallMilk = 0.8, YardMilk = 0.4;
    /// <summary>Loads of dung a day from a beast under a roof, over what is picked up behind one in a yard: all of it in winter, and the night's the rest of the year.</summary>
    const double StallDung = 0.17, NightDung = 0.07;
    /// <summary>What a load does spread on a field. Half of it is gone with the winter's rain before anything grows there.</summary>
    const double FieldFeeds = 2;
    /// <summary>What a load of dung brings back in grain, over the two harvests that feel it.</summary>
    static double GrainALoad => 2 * FieldFeeds / Croft.Acre * Croft.Yields * 0.8 * 0.55;
    /// <summary>Loads of dung carried out onto the fields since the beginning.</summary>
    public double DungSpread;
    /// <summary>How far from the house anybody would go to see to their beasts.</summary>
    const double ShedWithin = 70;
    /// <summary>How many cattle sheds have been finished since the beginning.</summary>
    public int ByresRaised;

    static string ByreFor(double beasts) => beasts <= 4 ? "byre_small" : beasts <= 6 ? "byre" : "byre_long";
    /// <summary>The beasts a household would put under a roof if it had one: what works for it, and what it keeps about the house or would if it could.</summary>
    static double WouldHouse(Family f) => f.Oxen + f.Horses + f.Foals.Count + Math.Min(f.Herd, 1.6 * YardAHead * f.Members.Count);

    /// <summary>What a shed for so many beasts would bring a household in a year, in coins.</summary>
    double ByreBrings(Family f, Market m, double beasts)
    {
        var s = Places[f.Place]; double land = f.Fields.Sum(x => x.Size), herd = Math.Min(f.Herd, beasts), days = World.DaysPerYear;
        // No more dung than their own ground can use.
        double loads = Math.Min(beasts * (StallDung * days / 4 + NightDung * days * 3 / 4), (land * Croft.Acre * 0.2 + (f.Garden?.Size ?? 0) * 0.15) / FieldFeeds);
        double milk = herd * Milk(s) / Minds * 0.5 * (StallMilk - YardMilk) * days / 4, saved = beasts * 0.04 * StallSaves;
        return loads * GrainALoad * m.Price[(int)Ware.Grain] + milk * m.Price[(int)Ware.Cheese] + saved * m.Price[(int)Ware.Beast];
    }
    /// <summary>What it would cost them, whichever is cheaper: off the market, or by their own hands, whose winter days are worth less than others.</summary>
    static double ByreCosts(string plan, Market m)
    {
        var p = Structure.Plans[plan]; double days = p.Planks / Labour.PlanksPerLog * (1.0 / 6 + 1.0 / 25) + p.Days; return Math.Min(CostOf(plan, m), days * m.DaysPay * 0.6);
    }

    /// <summary>Once a month each household with beasts thinks about a roof for them.</summary>
    void ByresDay()
    {
        foreach (var f in Families)
        {
            if (f.Gone) continue; if (f.Shed is { } had && had.Owner != f.Id) f.Shed = null;
            if (f.Shed != null || (Day + f.Id * 11) % 30 != 0 || f.Home is not { Complete: true } home || f.Trip != null || f.Hunger >= 0.1 || SeedOwedBy(f) > 0 || WouldHouse(f) is var beasts && beasts < 2) continue;
            var s = Places[f.Place]; var m = s.Market; var at = home.Pitch.Middle; double ahead = 1.5 + 3 * (1 - Head(f)!.Nature.Careful), brings = ByreBrings(f, m, Math.Min(8, WouldHouse(f)));
            // One that somebody left behind stands nearer than any that is not built yet.
            if (s.Works.Where(w => w.Owner < 0 && w.Keeper == null && Structure.IsByre(w.Plan) && Map.Distance(w.Place.At, at) < ShedWithin).OrderBy(w => Map.Distance(w.Place.At, at)).FirstOrDefault() is { } old)
            {
                long pay = (long)Math.Min(f.Coins * 0.2, ByreCosts(old.Plan, m) * old.Share * 0.3); if (brings * ahead < pay) continue;
                f.Coins -= pay; s.Treasury += pay; old.Owner = f.Id; f.Shed = old; continue;
            }
            string plan = ByreFor(WouldHouse(f)); if (brings * ahead > ByreCosts(plan, m)) Shelter(f, s, plan, at);
        }
    }
    /// <summary>Finds ground for a shed near a house, and starts it.</summary>
    bool Shelter(Family f, Settlement s, string plan, Point home)
    {
        var (wide, deep, _, _, _, _) = Structure.Plans[plan]; var known = f.Home is { } h ? new[] { h.Pitch.Place.At } : Array.Empty<Point>();
        if (s.Streets.Look(ref _rng, Nature.Middling, known, null, wide, deep, false, p => 2.5 * Map.Distance(p, home)) is not { } pitch || Map.Distance(pitch.Middle, home) > ShedWithin || !GetsLeave(f, s)) return false;
        TakeGround(pitch, s); f.Shed = Start(s, plan, f.Id, new Plot(pitch.Middle, pitch.Place.Facing, 0)); return true;
    }

    /// <summary>A day spent on the family's own cattle shed: felling for it, hewing on the spot, or putting it up. False if there is nothing to do for it.</summary>
    bool RaiseByre(Soul p, Family f, Settlement s)
    {
        if (f.Shed is not { Done: false } w || w.Owner != f.Id) return false;
        double rate = Settler.ADay * Math.Max(0.45, p.SkillAt(Job.Builder)) * Math.Clamp(p.Health, 0.3, 1), most = w.NeedPlanks - w.Planks, sawn = Math.Min(most, f.Stock[(int)Ware.Plank]);
        if (sawn >= 1) { f.Stock[(int)Ware.Plank] -= (float)sawn; w.Planks += sawn; most -= sawn; }
        double ready = w.Planks / w.NeedPlanks * w.NeedDays - w.Days; int logs = (int)Math.Min(12 * Settler.ADay, Math.Min(Math.Ceiling(most / Labour.PlanksPerLog), f.Stock[(int)Ware.Log] - (Season >= 2 ? 3 : 1)));
        if (ready > 0.4 || ready > 0.01 && most <= 0) w.Days = Math.Min(w.NeedDays, w.Days + Math.Min(rate, ready));
        else if (logs >= 1) { f.Stock[(int)Ware.Log] -= logs; w.Planks = Math.Min(w.NeedPlanks, w.Planks + logs * Labour.PlanksPerLog); }
        else return Fell(p, f, s, 8);
        w.Version++; WearTool(f, Job.Builder); Learn(p, Job.Builder); p.Doing = Doing.Build; p.Acting = Job.Builder; p.AtHome = false; p.At = Structure.Before(w.Place, 0.8 + Own(p.Id, Day, 4)); Raised(w, s); return true;
    }
    // ---- dung ----

    /// <summary>What is mucked out in a day.</summary>
    double Mucks(Family f) => f.Housed * (Season == 3 ? StallDung : NightDung);
    /// <summary>The most a household has lying in a heap: what nobody carries out washes away.</summary>
    static double HeapHolds(Family f) => 60 + 12 * f.Stalls;
    /// <summary>
    /// A winter's day with the dung cart: out to the strips that have least heart left in them. What an ox draws in one load would take three trips with a barrow.
    /// Returns the strip they were on last, or null if there was nothing to carry or no ground that wants it.
    /// </summary>
    Croft? Spread(Family f, Settlement s, ref double left)
    {
        Croft? last = null;
        while (left > 0.05 && f.Dung >= 1)
        {
            Croft? on = null; foreach (var x in f.Fields) if (x.Rough <= 0 && x.Dunged < 0.2 && x.Heart < 1.08 && (on == null || x.Heart < on.Heart)) on = x; if (on == null) break;
            double pace = LoadsADay * (f.HasCart && Strong(f) > 0 ? 1.8 : 0.8) * Tired(Map.Distance(on.At, s.Centre), 2), loads = Math.Min(Math.Min(f.Dung, left * pace), Math.Min(0.2 - on.Dunged, 1.1 - on.Heart) * on.Size * Croft.Acre / FieldFeeds);
            if (loads <= 1e-6) break; if (f.HasCart && Strong(f) > 0) f.CartUsed = Day; double by = loads * FieldFeeds / (on.Size * Croft.Acre); on.Heart += by; on.Dunged += by + 1e-6; f.Dung -= loads; DungSpread += loads; left -= loads / pace; last = on;
        }
        return last;
    }
    /// <summary>The shed a played person has, or is raising, by their land here.</summary>
    public Structure? ShedOf(Settler who) => HoldingOf(who)?.Books.Shed;
    /// <summary>A played person puts the planks they carry into a shed of their own by their land, marking it out first if they have none. Says what came of it.</summary>
    // shortcut: the planks are the whole of it and the work of putting them up is not reckoned; ask a day's work for it when building by hand is built.
    public string ShedPlanks(Settler who, Point at)
    {
        if (!InVillage(who, at, out var h)) return "Your land is not here."; var s = Places[h.Place]; var f = h.Books;
        if (f.Shed is { Done: true }) return "Your shed stands."; int has = who.Has(Ware.Plank); if (has < 1) return "You carry no planks.";
        if (f.Shed == null)
        {
            var (wide, deep, _, _, _, _) = Structure.Plans["byre_small"]; var by = h.At;
            if (s.Streets.Look(ref _rng, Nature.Middling, Array.Empty<Point>(), null, wide, deep, false, p => 2.5 * Map.Distance(p, by)) is not { } pitch || Map.Distance(pitch.Middle, by) > ShedWithin) return "There is no room for a shed by your land.";
            TakeGround(pitch, s); f.Shed = Start(s, "byre_small", -1, new Plot(pitch.Middle, pitch.Place.Facing, 0)); f.Shed.Keeper = who;
        }
        var w = f.Shed; int n = (int)Math.Min(has, Math.Ceiling(w.NeedPlanks - w.Planks)); who.Spend(Ware.Plank, n); w.Planks = Math.Min(w.NeedPlanks, w.Planks + n); w.Days = w.Planks / w.NeedPlanks * w.NeedDays; w.Version++; who.Touch();
        if (w.Done) { Raised(w, s); return $"Your shed stands. It has {Structure.Stalls(w.Plan)} stalls: beasts under it come through hard weather twice as well."; }
        return $"You put up {n} planks. It wants {Math.Ceiling(w.NeedPlanks - w.Planks):0} more.";
    }
    void Raised(Structure w, Settlement s) { if (!w.Done || !Structure.IsByre(w.Plan)) return; ByresRaised++; if (w.Owner >= 0) Tell("building", $"The {NameOf(Families[w.Owner])} family of {s.Name} have a new shed for their cattle."); }
}
