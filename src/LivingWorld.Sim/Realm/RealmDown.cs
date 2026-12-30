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
    /// <summary>No longer used: a will is a paper now (<see cref="Realm.HeirOf"/>). Kept so that lands saved before still load.</summary>
    public Settler? Heir { get; internal set; }
    /// <summary>How many lives they have ended. A will is for the life it was written in.</summary>
    public int Lives { get; internal set; }
    /// <summary>Where their next life begins and what they are told of it, until whoever shows them the world has put them there.</summary>
    public Point? Reborn { get; set; }
    /// <summary>The player they have asked to marry them, until that one asks them too.</summary>
    public Settler? Asked { get; internal set; }
    public string DeathWord { get; internal set; } = "";
    internal void Afresh() { Poisoned = false; PoisonedNights = 0; PassesFor = 0; DressedAs = Job.None; Crafts.Clear(); Arms.Clear(); WoundedUntil = 0; WoundCare = 0; Sore = LivingWorld.Sim.Wound.None; LostLimbs = 0; BledNights = 0; Armour = Armour.None; ArmourLeft = 0; Arrows = 0; Bleeds = Splinted = false; DaysHungry = 0; Fed = 2; ComeRound(); Mends(100); }
}

public sealed partial class Realm
{
    /// <summary>Days a wound lasts with rest alone, and how many of them herbs can take off, a bundle a day.</summary>
    public const int WoundDays = 5, CareSaves = 3;
    /// <summary>Finishing blows given, and times somebody went down again while wounded: the deaths there would have been.</summary>
    public int Finishings, NearDeaths;
    /// <summary>Days without food after which somebody would starve.</summary>
    public const int StarvesIn = 8;
    /// <summary>How much slower somebody walks with a wound on them, and the age from which the years can take one who is played, as they take anybody.</summary>
    public const double WoundSlows = 0.25; public const int OldFrom = 55;
    List<string>? _wouldHaveDied;
    /// <summary>Every death there would have been if death were for good: the day, who, and of what. Kept so that it can be looked at before it is switched on.</summary>
    public IReadOnlyList<string> WouldHaveDied => _wouldHaveDied ??= new();
    /// <summary>Somebody played has come to where a villager would have died of this.</summary>
    /// <summary>Whether death is for good. Off until the count of deaths that would have been has been looked at.</summary>
    public bool DeathIsFinal;
    internal void Edge(Settler who, string of) { if (DeathIsFinal && PersonOf(who) != null) { Dies(who, of); return; } who.NearDeaths++; NearDeaths++; (_wouldHaveDied ??= new()).Add($"Year {Day / World.DaysPerYear + 1}, day {Day % World.DaysPerYear + 1}: {PersonOf(who)?.Name ?? "somebody"}, of {of}"); who.Touch(); }

    public int WoundLeft(Settler who) => Math.Max(0, who.WoundedUntil - Day);
    /// <summary>They are struck down, by whatever it was. True if a wound was still on them.</summary>
    public bool GoesDown(Settler who, string by, Wound kind = Wound.None) { bool again = WoundLeft(who) > 0; if (again) Edge(who, $"{by}, with a wound still on them"); if (again && DeathIsFinal) return true; who.WoundedUntil = Day + WoundDays; who.WoundCare = 0; Wounds(who, kind); who.Touch(); return again; }
    /// <summary>The finishing blow, counted.</summary>
    public void Finish(Settler who) { who.Finished++; Finishings++; Edge(who, "a finishing blow"); who.NearDeaths--; NearDeaths--; }
    /// <summary>Herbs bound on a wound take a day off it, up to <see cref="CareSaves"/> days.</summary>
    // shortcut: a will is a name kept with whoever made it, and names another player; make it a paper that can be stolen, burned or forged once papers exist, and let it name a villager or a guild once those can keep such things.
    /// <summary>They name somebody in their will, or nobody.</summary>
    /// <summary>
    /// A will is a paper in the testator's hand that names who is to have what they own. Whoever carries it presents it: the testator, the
    /// heir or anybody else. The newest one found on a living person counts. Stolen and torn up it is gone; and one written in their hand
    /// by somebody else counts too, if it is done well enough to get past the place's clerk.
    /// </summary>
    public Spell Wills(Settler who, Settler? to, Paper? copying = null)
    {
        if (!_settlers.Contains(who) || to == who && copying == null || to != null && !_settlers.Contains(to)) return new(false, ""); int me = _settlers.IndexOf(who);
        if (to == null) { int torn = 0; foreach (var p in who.Papers.ToArray()) if (p.Wills >= 0 && p.Hand == me && !p.Forged && who.DropPaper(p)) torn++; who.Touch(); return new(torn > 0, torn > 0 ? "You tear your will up." : "You carry no will of your own."); }
        int hand = copying?.Hand ?? me; if (hand < 0 || hand >= _settlers.Count || hand == _settlers.IndexOf(to) && copying == null) return new(false, "");
        var wrote = Write(who, $"I, {Called(hand)}, leave all that I own to {Called(_settlers.IndexOf(to))} when I die.", copying); if (!wrote.Done) return wrote;
        var will = who.Papers[^1]; will.Wills = _settlers.IndexOf(to); will.HeirLife = to.Lives; return new(true, hand == me ? "You write your will. It is a paper: keep it safe, or give it to them to keep." : wrote.Say);
    }
    /// <summary>How good a copied hand must be to pass a clerk.</summary>
    public const double ClerkSees = 0.5;
    /// <summary>The will that would be honoured if they died now: the newest in their hand, for this life, carried by somebody, and true or well enough copied.</summary>
    public Paper? WillOf(Settler who)
    {
        int me = _settlers.IndexOf(who); Paper? best = null;
        void Weigh(Paper p) { if (p.Wills >= 0 && p.Wills < _settlers.Count && p.Wills != me && p.Hand == me && p.Life == who.Lives && _settlers[p.Wills].Lives == p.HeirLife && (!p.Forged || p.Skill > ClerkSees) && (best == null || p.Day > best.Day || p.Day == best.Day && p.Id > best.Id)) best = p; }
        foreach (var s in _settlers) foreach (var p in s.Papers) Weigh(p);
        // One kept in their own chest is found there when they die.
        foreach (var c in _chests) if (c.Keeper == who) foreach (var p in c.Papers) Weigh(p);
        return best;
    }
    public Settler? HeirOf(Settler who) => WillOf(who) is { } w ? _settlers[w.Wills] : null;
    /// <summary>All that one of them keeps goes to another: workshops, stalls, houses and beds, chests, land and beasts, and what was built. What they carry is no part of it.</summary>
    public int PassOn(Settler from, Settler to)
    {
        if (from == to || !_settlers.Contains(to)) return 0; int n = 0;
        foreach (var x in _benches) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _booths) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _berths) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _hearths) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _chests) if (x.Keeper == from && (x.Kind != Vessel.Cart || !to.HasCart)) { x.Keeper = to; if (x.Kind == Vessel.Cart) (from.HasCart, to.HasCart) = (false, true); n++; }
        foreach (var x in _holdings) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _coaches) if (x.Owner == from) { x.Owner = to; n++; }
        foreach (var x in _steads) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _bars) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in _hostels) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (var x in OwnTents) if (x.Keeper == from && TentOfTheirOwn(to) == null) { x.Keeper = to; n++; }
        foreach (var x in Works) if (x.Keeper == from) { x.Keeper = to; n++; }
        foreach (int k in from.Keys.ToArray()) if (from.DropKey(k)) to.TakeKey(k); foreach (var p in from.Papers.ToArray()) if (from.DropPaper(p)) to.TakePaper(p);
        from.Heir = null; from.Touch(); to.Touch(); return n;
    }
    /// <summary>
    /// One who is played dies for good. What they carried lies where they fell; what they kept goes to whoever their will names; the person
    /// they were is dead like anybody. They live on as their son or daughter, with that child's own name, age and friends and none of their
    /// skills, or begin again as a grown son in a household that can take one.
    /// </summary>
    // shortcut: with no will and no child, what they kept stands empty under nobody's name, to be broken into like any forsaken thing; give it to spouse and kin, and the land back to the village, once households can keep such things.
    public void Dies(Settler who, string of)
    {
        if (PersonOf(who) is not { } p) return; var at = who.Stood ?? HomeOf(Families[p.Family]); var child = LivesOnAs(who); var heir = HeirOf(who);
        Fall(who, at, Falls.Everything, false); (_wouldHaveDied ??= new()).Add($"Year {Day / World.DaysPerYear + 1}, day {Day % World.DaysPerYear + 1}: {p.Name} died of {of}");
        who.Soul = -1; p.Played = false; Die(p, "of " + of); bool willed = heir != null; if (heir == null && child == null) { heir = new Settler(); _settlers.Add(heir); } if (heir != null) PassOn(who, heir); who.Heir = null; who.Lives++; who.Afresh();
        var next = child ?? BornInto(); if (next == null) { who.Reborn = at; who.DeathWord = $"{p.Name} is dead, of {of}. No household can take you in now, so you walk on as a stranger."; return; }
        next.Played = true; who.Soul = next.Id; who.Reborn = HomeOf(Families[next.Family]); Stands(who, who.Reborn.Value);
        who.DeathWord = $"{p.Name} is dead, of {of}. " + (child != null ? $"You live on as {next.Name}, {(next.Woman ? "her" : "his")} {(next.Woman ? "daughter" : "son")}, who is {next.Years(Day)}." : $"You begin again as {next.Name}, a man of {next.Years(Day)} in {Places[Families[next.Family].Place].Name}, with nothing.") + (willed ? " What you kept went to whoever your will named." : child == null ? " What you kept stands empty." : " What you kept is theirs.");
        who.Touch();
    }
    /// <summary>Whom they would live on as if they died today: their eldest living son or daughter of eight or more. Nobody, and they would begin again in somebody's household.</summary>
    public Soul? LivesOnAs(Settler who) => PersonOf(who) is { } p ? Souls.Where(c => c.Alive && (c.Mother == p.Id || c.Father == p.Id) && c.Years(Day) >= 8 && !_settlers.Exists(s => s != who && s.Soul == c.Id)).OrderBy(c => c.BornDay).FirstOrDefault() : null;
    void Tend(Settler who)
    {
        who.Bleeds = false; who.BledNights = 0; who.Poisoned = false; who.PoisonedNights = 0; if (who.Sore == Wound.Break && !who.Splinted && WoundLeft(who) > 0 && who.Spend(Ware.Plank, 1)) { who.Splinted = true; who.WoundedUntil = Math.Max(Day + 1, who.WoundedUntil - SplintSaves); }
        if (WoundLeft(who) > 1 && who.WoundCare < CareSaves) { who.WoundCare++; who.WoundedUntil--; }
    }
}
