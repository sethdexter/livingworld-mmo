namespace LivingWorld.Sim;

// Struck down is not dead. Whoever goes down carries a wound for some days, and going down again with the wound still on them is how a life
// would end without anybody choosing it. Death is not for good yet: what would have been one is counted, so that it can be looked at first.

public sealed partial class Settler
{
    /// <summary>The day their wound is healed, how often they have been given the finishing blow, and how often they went down with a wound still on them.</summary>
    public int WoundedUntil { get; internal set; }
    public int Finished { get; internal set; }
    public int NearDeaths { get; internal set; }
    internal int WoundCare;
    /// <summary>Whom their will names: whoever gets what they own when they die. Nobody, and it goes to their children, then their kin.</summary>
    public Settler? Heir { get; internal set; }
}

public sealed partial class Realm
{
    /// <summary>Days a wound lasts with rest alone, and how many of them herbs can take off, a bundle a day.</summary>
    public const int WoundDays = 5, CareSaves = 3;
    /// <summary>Finishing blows given, and times somebody went down again while wounded: the deaths there would have been.</summary>
    public int Finishings, NearDeaths;
    /// <summary>Days without food after which somebody would starve.</summary>
    public const int StarvesIn = 8;
    List<string>? _wouldHaveDied;
    /// <summary>Every death there would have been if death were for good: the day, who, and of what. Kept so that it can be looked at before it is switched on.</summary>
    public IReadOnlyList<string> WouldHaveDied => _wouldHaveDied ??= new();
    /// <summary>Somebody played has come to where a villager would have died of this.</summary>
    internal void Edge(Settler who, string of) { who.NearDeaths++; NearDeaths++; (_wouldHaveDied ??= new()).Add($"Year {Day / World.DaysPerYear + 1}, day {Day % World.DaysPerYear + 1}: {PersonOf(who)?.Name ?? "somebody"}, of {of}"); who.Touch(); }

    public int WoundLeft(Settler who) => Math.Max(0, who.WoundedUntil - Day);
    /// <summary>They are struck down, by whatever it was. True if a wound was still on them.</summary>
    public bool GoesDown(Settler who, string by) { bool again = WoundLeft(who) > 0; if (again) Edge(who, $"{by}, with a wound still on them"); who.WoundedUntil = Day + WoundDays; who.WoundCare = 0; who.Touch(); return again; }
    /// <summary>The finishing blow, counted.</summary>
    public void Finish(Settler who) { who.Finished++; Finishings++; Edge(who, "a finishing blow"); who.NearDeaths--; NearDeaths--; }
    /// <summary>Herbs bound on a wound take a day off it, up to <see cref="CareSaves"/> days.</summary>
    // shortcut: a will is a name kept with whoever made it, and names another player; make it a paper that can be stolen, burned or forged once papers exist, and let it name a villager or a guild once those can keep such things.
    /// <summary>They name somebody in their will, or nobody.</summary>
    public void Wills(Settler who, Settler? to) { if (to == who || to != null && !_settlers.Contains(to)) return; who.Heir = to; who.Touch(); }
    /// <summary>All that one of them keeps goes to another: workshops, stalls, houses and beds, chests, land and beasts, and what was built. What they carry is no part of it.</summary>
    public int PassOn(Settler from, Settler to)
    {
        if (from == to || !_settlers.Contains(to)) return 0; int n = 0;
        foreach (var x in _benches) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _booths) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _berths) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _hearths) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _chests) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _holdings) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _steads) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _bars) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _hostels) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in Works) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (int k in from.Keys.ToArray()) if (from.DropKey(k)) to.TakeKey(k);
        from.Heir = null; from.Touch(); to.Touch(); return n;
    }
    /// <summary>Whom they would live on as if they died today: their eldest living son or daughter of eight or more. Nobody, and they would begin again as a child in somebody's household.</summary>
    public Soul? LivesOnAs(Settler who) => PersonOf(who) is { } p ? Souls.Where(c => c.Alive && (c.Mother == p.Id || c.Father == p.Id) && c.Years(Day) >= 8 && !_settlers.Exists(s => s != who && s.Soul == c.Id)).OrderBy(c => c.BornDay).FirstOrDefault() : null;
    void Tend(Settler who) { if (WoundLeft(who) > 1 && who.WoundCare < CareSaves) { who.WoundCare++; who.WoundedUntil--; } }
}
