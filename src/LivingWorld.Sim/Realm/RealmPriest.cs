namespace LivingWorld.Sim;

public sealed partial class Bench
{
    /// <summary>Offerings a played priest holds for the chapel and the poor.</summary>
    public long Alms { get; internal set; }
}

/// <summary>A played priest: a candle table of their own, services at the chapel on set days, and weddings, burials and blessings in person.</summary>
public sealed partial class Realm
{
    public const int ServiceEvery = 7;
    readonly HashSet<(int Day, int Soul)> _blessed = new();
    int _served = -1;
    readonly List<(int Day, int Family, int Soul)> _mourning = new();
    public Bench? TableOf(Settler who) => _benches.Find(x => x.Keeper == who && x.Job == Job.Priest && x.Gear.Ready);
    public Structure? ChapelBy(Point at) => PlaceAt(at, 400)?.Works.FirstOrDefault(w => w.Plan == "chapel" && w.Done && Map.Distance(w.Place.At, at) < 25);

    /// <summary>Whether <paramref name="who"/> stands at a priest's candle table of their own or beside a finished chapel/shrine.</summary>
    public bool AtAltarOrShrine(Settler who, Point at) =>
        TableOf(who) is { } t && Map.Distance(t.At, at) <= AtTheBench + 2 || TableOf(who) != null && ChapelBy(at) != null || ChapelBy(at) != null;

    long Offering(Bench table, Family f, double share)
    {
        long n = Math.Min(f.Coins, Math.Max(1, (long)(Places[f.Place].Market.DaysPay * share))); if (n <= 0) return 0; f.Coins -= n; table.Alms += n; return n;
    }
    void Blessed(Settler who, Bench table) { double skill = who.CraftSkill(Job.Priest); who.Crafts[Job.Priest] = skill + 0.01 * Math.Max(0, 1.4 - skill); who.Touch(); }

    public string? WhyNoService(Settler who, Point at) =>
        TableOf(who) == null ? "You have no candle table." : ChapelBy(at) == null ? "A service is held at a chapel." : Day % ServiceEvery != 0 ? $"The next service day is in {ServiceEvery - Day % ServiceEvery} days." : _served == Day ? "Today's service has been held." : null;

    /// <summary>Holds the day's service. Returns who comes, to be walked there.</summary>
    public (string Say, List<int> Come) Service(Settler who, Point at)
    {
        var come = new List<int>(); if (WhyNoService(who, at) is { } no) return (no, come);
        _served = Day; var table = TableOf(who)!; long given = 0;
        foreach (var f in PlaceAt(at, 400)!.Families.Select(i => Families[i]).Where(f => !f.Gone && f.Members.Count > 0).Take(12))
        {
            if (who.FaithIdPlusOne > 0 && f.FaithIdPlusOne > 0 && f.FaithIdPlusOne != who.FaithIdPlusOne) continue;
            come.AddRange(f.Members.Where(i => Souls[i].Grown(Day))); given += Offering(table, f, 0.1); Serve(f, Ware.Blessing, 1); Know(who, f.Id);
        }
        if (Day % ServiceEvery == 0) CollectFaithTithes();
        who.CheerDue = Math.Max(0, who.CheerDue - 1); Blessed(who, table);
        return ($"You hold the service. {given:N0} is left in offerings.", come);
    }

    public string Bless(Settler who, int soul)
    {
        var p = Souls[soul]; if (TableOf(who) is not { } table || !p.Alive || p.Family < 0) return "You cannot.";
        if (!_blessed.Add((Day, soul))) return "They have been blessed today.";
        var f = Families[p.Family]; long n = Offering(table, f, 0.2); Serve(f, Ware.Blessing, 1); Know(who, f.Id); Blessed(who, table);
        return $"You bless {p.Name}. They give {n:N0}.";
    }

    /// <summary>Whom they would marry today if a priest asked: a friend, both ways, who is a match.</summary>
    public Soul? Betrothed(int soul) { var p = Souls[soul]; return p.Spouse >= 0 ? null : Souls.FirstOrDefault(q => CouldWed(p, q) && Families[q.Family].Place == Families[p.Family].Place && FeelingAbout(p, q.Id) >= 2 * Friend && FeelingAbout(q, p.Id) >= 2 * Friend); }

    public string Marry(Settler who, int soul)
    {
        if (TableOf(who) is not { } table || Betrothed(soul) is not { } q) return "There is nobody to marry them to.";
        var p = Souls[soul]; var f = Families[p.Family]; long n = Offering(table, f, 1); Wed(p, q); Blessed(who, table);
        return $"You marry {p.Name} and {q.Name}. {n:N0} is left in offerings.";
    }

    /// <summary>Somebody of their household who died in the last few days and has had no words said.</summary>
    public Soul? Unburied(int family) => _mourning.FindLast(m => m.Family == family && Day - m.Day <= 3) is { Day: > 0 } d ? Souls[d.Soul] : null;

    public (string Say, List<int> Come) Burial(Settler who, int family)
    {
        if (TableOf(who) is not { } table || Unburied(family) is not { } dead) return ("There is nobody to bury.", new());
        _mourning.RemoveAll(m => m.Soul == dead.Id); var f = Families[family]; long n = Offering(table, f, 0.5); Know(who, family); Blessed(who, table);
        return ($"You say the words over {dead.Name}. {n:N0} is left in offerings.", f.Members.ToList());
    }

    public string GiveAlms(Settler who, bool poor)
    {
        if (TableOf(who) is not { Alms: > 0 } table) return "There is nothing to give.";
        var s = Places[table.Place]; long n = table.Alms;
        if (!poor) s.Treasury += n;
        else if (s.Families.Select(i => Families[i]).Where(f => !f.Gone && f.Members.Count > 0).OrderBy(f => (double)f.Coins / f.Members.Count).FirstOrDefault() is { } f) { f.Coins += n; Know(who, f.Id); }
        else return "There is nobody to give it to.";
        table.Alms = 0; who.Touch(); return poor ? $"You give {n:N0} to the poorest house." : $"You put {n:N0} in the village chest for the chapel.";
    }
}
