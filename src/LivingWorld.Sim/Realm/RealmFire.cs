namespace LivingWorld.Sim;

/// <summary>A fire somebody lit on the ground. It burns the wood put into it and nothing else: each log is so many hours, and then it is out.</summary>
public sealed class Campfire
{
    public required int Id { get; init; } public required Point At { get; init; }
    /// <summary>The hour, counted from the land's first day, at which its wood is burnt.</summary>
    public double Until { get; internal set; }
}

public sealed partial class Settler { public int SatByFireOn { get; internal set; } = -1; }

public sealed partial class Realm
{
    readonly List<Campfire> _fires = new(); int _fireIds; public IReadOnlyList<Campfire> Campfires => _fires;
    /// <summary>How long a log burns, how many a fire holds at once, how near one must stand to tend it, and how far off a wolf minds it.</summary>
    public const double HoursALog = 3, FireReach = 3, FireFrightens = 12; public const int FireHolds = 6;
    double Hours(double hour) => Day * 24.0 + hour;
    public bool Burns(Campfire f, double hour) => f.Until > Hours(hour) && !Pours(f.At, Day, hour);
    public double HoursLeft(Campfire f, double hour) => Math.Max(0, f.Until - Hours(hour));
    public Campfire? FireBy(Point at, double within = FireReach) => _fires.Where(f => Map.Distance(f.At, at) < within).OrderBy(f => Map.Distance(f.At, at)).FirstOrDefault();

    public string? WhyNoFire(Settler who, Point at) => who.Has(Ware.Log) < 1 ? "A fire wants a log to burn." : Land.Wet(at) ? "Not in the water." : FireBy(at, 4) != null ? "There is a fire here already. Put your log on that." : null;
    public Campfire? LightFire(Settler who, Point at, double hour)
    {
        if (WhyNoFire(who, at) != null || !who.Spend(Ware.Log, 1)) return null;
        var f = new Campfire { Id = _fireIds++, At = at, Until = Hours(hour) + HoursALog }; _fires.Add(f); who.Touch(); return f;
    }
    public string? WhyNotFeed(Settler who, Campfire f, double hour) => who.Has(Ware.Log) < 1 ? "You have no log to put on." : HoursLeft(f, hour) > (FireHolds - 1) * HoursALog ? "It will take no more yet." : null;
    /// <summary>Puts a log of theirs on it. A fire that had gone out burns again.</summary>
    public bool FeedFire(Settler who, Campfire f, double hour)
    {
        if (WhyNotFeed(who, f, hour) != null || !who.Spend(Ware.Log, 1)) return false; f.Until = Math.Max(f.Until, Hours(hour)) + HoursALog; who.Touch(); return true;
    }
    /// <summary>They sit by a burning fire. Among two or more others it is half an evening's cheer, once a day.</summary>
    public string SitBy(Settler who, Campfire f, int company, double hour)
    {
        if (!Burns(f, hour)) return "The fire is out.";
        if (company < 2 || who.SatByFireOn == Day) return "You sit by the fire and warm yourself.";
        who.SatByFireOn = Day; who.CheerDue = Math.Max(0, who.CheerDue - 0.5); who.Touch(); return "You sit by the fire among people, and the evening goes easier for it.";
    }
    /// <summary>A winter night out of doors: a fire by them that lasts past midnight keeps the cold off. Without one, the logs they carry go into one where they lie.</summary>
    bool NightFire(Settler who)
    {
        // the day's reckoning comes at its end: the night ahead runs from hour 24

        if (who.StoodAt is not { } at) return who.Spend(Ware.Log, FireLogs);
        if (FireBy(at, 6) is { } by && by.Until >= Hours(27)) return true;
        if (!who.Spend(Ware.Log, FireLogs)) return false;
        var f = FireBy(at, 4); if (f == null) _fires.Add(f = new Campfire { Id = _fireIds++, At = at }); f.Until = Math.Max(f.Until, Hours(24)) + FireLogs * HoursALog; return true;
    }
    void FiresDay() => _fires.RemoveAll(f => f.Until < Hours(-24));        // ashes lie a day

    /// <summary>What the keeper of the inn or bar they stand at tells for the price of a drink: what is short, what work there is, who slept here. Null if there is no such place or they cannot pay.</summary>
    public List<string>? AskKeeper(Settler guest, Point at, int hour)
    {
        if (CheerAt(guest, at) is not { } o || DrinkCosts(o) is var price && guest.Coins < price) return null;
        guest.Pay(-price); int slept;
        if (o.Hostel is { } h) { h.Books.Coins += price; h.Books.Took += price; h.Keeper.Touch(); slept = h.LastNight; }
        else { var f = Families[o.Family]; f.Coins += price; f.Took += price; Know(guest, f.Id); slept = (int)Places[Places[f.Place].Market.Seat].Market.SoldToday[(int)Ware.Lodging]; }
        var told = Prospects(guest, at, hour, 6).Select(p => $"{p.What}. {p.Why}".Trim()).ToList();
        told.Add(slept == 0 ? "Nobody from away slept here last night." : slept == 1 ? "One traveller slept here last night." : $"{slept} travellers slept here last night.");
        guest.Touch(); return told;
    }
    public static int DrinkCosts(CheerToHave o) => Math.Max(1, o.Price / 4);
}
