namespace LivingWorld.Sim;

// Whoever plays and is away lies asleep in the land, where they lay down. They can be gone through quietly, woken by it, or struck.
public sealed partial class Settler
{
    /// <summary>Where they lie asleep while whoever plays them is away, or null while they are awake and about.</summary>
    public Point? LiesAt { get; internal set; }
    public double LiesFacing { get; internal set; }
    /// <summary>How high over the ground they lie in a bed of a house or an inn, or nought for anywhere else.</summary>
    public float LiesUp { get; internal set; }
    /// <summary>Asleep under a roof of their own, behind their own door.</summary>
    public bool LiesAtHome { get; internal set; }
    /// <summary>What befell them as they slept, to be told when they wake.</summary>
    public IReadOnlyList<string> WhileAsleep => _whileAsleep;
    internal readonly List<string> _whileAsleep = new();
    /// <summary>The day they last woke with a shout, after which they sleep lightly.</summary>
    internal int StirredOn = -1;
    /// <summary>The day they lay down asleep, or -1 while they are awake.</summary>
    public int SleptSinceDay = -1;
    /// <summary>The hour of the land, counted from its first day, at which they lay down to sleep of their own will. Nought while they are up, or away.</summary>
    public double RestsFrom { get; internal set; }
    /// <summary>What this lying down has mended so far, and what lying down has mended since the last night: a night's worth is all a day gives.</summary>
    internal int RestGave, RestMended;
    /// <summary>The same for the day's work: the share of it this lying down has given back, and all of it since the last night.</summary>
    internal double RestEased, EasedToday;
}

/// <summary>How somebody's sleep is going, for their own eyes: how many hours of it, what it has mended and given back, how they stand now (the day's work left as a share of a day), and what is to be said of it.</summary>
public readonly record struct Slumber(string Where, string Says, float Hours, byte Health, byte Mended, byte Work, byte Eased);

/// <summary>One who died for good and still lies where they fell, for a day of the land.</summary>
public sealed class FallenBody { public byte Figure; public ushort Seed; public Point At; public double Facing, UntilHour; }

public sealed partial class Realm
{
    List<FallenBody>? _fallenBodies;
    /// <summary>Records a body that died for good at the land's present hour, to lie where it fell for twenty-four hours.</summary>
    public void AddFallenBody(byte figure, ushort seed, Point at, double facing, double hour) =>
        (_fallenBodies ??= new()).Add(new FallenBody { Figure = figure, Seed = seed, At = at, Facing = facing, UntilHour = hour + 24.0 });
    /// <summary>Clears bodies that have lain their twenty-four hours.</summary>
    public void PruneFallenBodies(double hour) => _fallenBodies?.RemoveAll(b => hour > b.UntilHour);
    /// <summary>Bodies still lying where they fell at this hour of the land.</summary>
    public IReadOnlyList<FallenBody> ActiveFallenBodies(double hour) { PruneFallenBodies(hour); return (IReadOnlyList<FallenBody>?)_fallenBodies ?? Array.Empty<FallenBody>(); }

    int _lastFedAsleepDay;
    const string FedWhileAsleep = "You kept yourself fed while you were away.";
    /// <summary>A sleeper away for a day or more looks after their own supper: from pack, home chest, or a nearby seller for coin.</summary>
    internal void FeedAsleepDay()
    {
        if (_lastFedAsleepDay == Day + 1 || _settlers.Count == 0) return;
        _lastFedAsleepDay = Day + 1;
        foreach (var who in _settlers.ToArray()) FeedAsleep(who);
    }
    internal void FeedAsleep(Settler who)
    {
        if (who.LiesAt is not { } at || who.Health <= 0) return;
        if (who.SleptSinceDay < 0) return;
        int since = who.SleptSinceDay == 0 && who.LeftOn > 0 ? who.LeftOn : who.SleptSinceDay;
        if (Day - since < 1) return;
        bool fed = false; double need = who.Lodges ? 1 : 2;
        void Note() { who.DaysHungry = 0; who.Touch(); if (!who._whileAsleep.Contains(FedWhileAsleep)) who._whileAsleep.Add(FedWhileAsleep); }
        if (who.Lodges && who.Fed >= 0.99) who.Fed -= 1;
        foreach (int w in EatOrder) while (who.Fed < need && w != (int)Ware.Flour && who.Spend((Ware)w, 1)) { who.Fed += Callings.Feeds[w]; fed = true; }
        if (who.Fed < need && who.LiesAtHome)
            foreach (var c in _chests)
            {
                if (who.Fed >= need) break;
                if (c.Keeper != who || c.Locked && !Opens(who, c.Key, who)) continue;
                foreach (int w in EatOrder)
                    while (who.Fed < need && w != (int)Ware.Flour && c.Has((Ware)w) >= 1)
                    { c.Books.Stock[w] = Math.Max(0, c.Books.Stock[w] - 1); who.Fed += Callings.Feeds[w]; fed = true; }
            }
        if (who.Fed < need && who.Coins > 0 && PlaceAt(at, 400) is { } s && !Shuns(s, who))
        {
            while (who.Fed < need && who.Coins > 0)
            {
                (Family? F, Booth? B, int W, int Ask) best = (null, null, -1, int.MaxValue);
                foreach (int i in s.Families)
                {
                    var f = Families[i]; if (f.Gone || Shuns(f, who)) continue;
                    double eats = Eats(f); bool farms = f.Fields.Count > 0;
                    foreach (int w in EatOrder)
                    {
                        if (w == (int)Ware.Flour || (int)(f.Stock[w] - Keep(f, (Ware)w, eats, farms)) < 1 || Short(f, (Ware)w)) continue;
                        int ask = f.Ask[w] > 0 ? f.Ask[w] : Math.Max(1, (int)Math.Ceiling(s.Market.Price[w]));
                        if (ask <= who.Coins && ask < best.Ask) best = (f, null, w, ask);
                    }
                }
                foreach (var b in _booths)
                {
                    if (!b.Manned || b.Place != s.Id || b.Keeper == who) continue;
                    foreach (int w in EatOrder)
                    {
                        if (w == (int)Ware.Flour || b.Has((Ware)w) < 1) continue;
                        int ask = Math.Max(1, b.Books.Ask[w] > 0 ? b.Books.Ask[w] : GoesFor(s.Market, (Ware)w));
                        if (ask <= who.Coins && ask < best.Ask) best = (null, b, w, ask);
                    }
                }
                if (best.W >= 0)
                {
                    var seat = Places[s.Market.Seat]; who.Pay(-best.Ask); long got = Levy(seat, best.Ask);
                    if (best.F is { } f) { Sold(f, (Ware)best.W); f.Coins += got; f.Took += got; f.Stock[best.W] -= 1; Know(who, f.Id); }
                    else if (best.B is { } b) { b.Books.Coins += got; b.Books.Took += got; b.Books.Stock[best.W] -= 1; }
                    seat.Market.SoldToday[best.W] += 1; seat.Market.PaidToday[best.W] += best.Ask;
                    who.Fed += Callings.Feeds[best.W]; fed = true; continue;
                }
                int plain = Math.Max(1, (int)Math.Ceiling(s.Market.Price[(int)Ware.Bread]));
                if (who.Coins < plain) break;
                who.Pay(-plain); Places[s.Market.Seat].Treasury += plain;
                who.Fed += Callings.Feeds[(int)Ware.Bread]; fed = true;
            }
        }
        if (fed || who.Fed >= 0.99 && (who.DaysHungry > 0 || who.Lodges)) Note();
    }
    /// <summary>The chance that fingers at a sleeper's purse wake them, and at their pack, and how much likelier after they have been woken once that day.</summary>
    public const double StirsAtPurse = 0.25, StirsAtPack = 0.4, SleepsLightly = 1.6;
    /// <summary>How far from their own bed somebody will still go to it before lying down, in metres.</summary>
    public const double GoesHomeToSleep = 150;

    bool CanSleepIn(Settler who, Berth b) => Spoken(b) ? b.Guest == who : b.Keeper == who && !b.Let && b.FullOn != Day;

    /// <summary>What an hour asleep mends in a bed and on the bare ground, the most a day on the ground mends, and how near a bed has to be to lie down in it.</summary>
    public const double BedMendsAnHour = 6, RoughMendsAnHour = 2, BedWithin = 2.5;
    public const int RoughMendsADay = 8;
    /// <summary>What an hour asleep gives back of a day's work already done, in days' work, by the same rule for whoever plays and for the land's own people; and the most one noon nap of theirs gives back. Whoever plays may sleep it all back, as often as they like.</summary>
    public const double BedEasesAnHour = 2 * Settler.ADay, TentEasesAnHour = BedEasesAnHour * 2 / 3, RoughEasesAnHour = BedEasesAnHour / 3, BedEasesADay = 0.6 * Settler.ADay, TentEasesADay = 0.4 * Settler.ADay, RoughEasesADay = 0.2 * Settler.ADay;

    /// <summary>Where somebody would lie who lay down here, and whether that is a bed: one that is theirs for the night within reach, or the floor under the roof they sleep under. Else the ground where they stand.</summary>
    public (Point At, bool Abed, double? Facing) WouldLie(Settler who, Point at)
    {
        if (_berths.Where(b => CanSleepIn(who, b) && Map.Distance(b.At, at) < BedWithin).OrderBy(b => Map.Distance(b.At, at)).FirstOrDefault() is { } bed) return (bed.Foot, true, bed.Facing);
        // Under a household's roof whose beds are all taken they lie on its floor, and it counts as the bed they have there.
        bool Under(Family f) => !f.Gone && Roofed(f) && f.Home!.Pitch.Covers(at);
        return (at, who.Bed >= 0 && Under(Families[who.Bed]) || KinOf(who) is { } kin && Under(kin), null);
    }

    /// <summary>Somebody lies down to sleep of their own will, while whoever plays them stays: seen by all, and as open to a thief as anybody asleep. Says how they lie.</summary>
    public string Rest(Settler who, Point at, double facing, double hour, Perch? bed = null)
    {
        if (!_settlers.Contains(who) || who.Health <= 0 || who.RestsFrom > 0) return ""; var (lies, abed, along) = bed is { } b ? (b.At, true, b.Facing) : WouldLie(who, at); var tent = abed ? null : TentFor(who, at);
        who._whileAsleep.Clear(); if (who.LiesAt == null) who.SleptSinceDay = Day; who.LiesAt = tent is { } canvas ? BedrollIn(canvas) : lies; who.LiesFacing = tent?.Facing ?? along ?? facing; who.LiesUp = bed?.Up ?? 0; who.LiesAtHome = abed; who.LiesInATent = tent != null; who.RestsFrom = Math.Max(hour, 1e-6); who.RestGave = 0; who.RestEased = 0; who.Done.Add("lain"); who.Touch();
        if (tent != null) return $"You lie down in {(TentOfTheirOwn(who) != null ? "your tent" : "your family's tent")}, and sleep. Fair sleep: it mends and gives back two thirds of what a bed does, and never past {RestedWithoutABed * 100:0} of 100. Z, or a step, gets you up.";
        return abed ? "You lie down in a bed, and sleep. Z, or a step, gets you up." : $"You lie down on the bare ground, and sleep. It is poor sleep: it mends and gives back a third of what a bed does, and never past {RestedWithoutABed * 100:0} of 100. Z, or a step, gets you up.";
    }

    /// <summary>The hours go by over somebody who lies asleep of their own will. Sleep mends whoever is fed: in a bed three times as fast as on the ground, and on the ground never quite.</summary>
    public void Resting(Settler who, double hour)
    {
        if (who.RestsFrom <= 0 || who.LiesAt == null) return; bool abed = who.LiesAtHome, tent = who.LiesInATent; double slept = hour - who.RestsFrom;
        if (slept >= QuarterHour && who.Done.Add(abed ? "abed" : tent ? "tented" : "rough")) who.Touch();
        if (who.DaysHungry > 0 || who.Health <= 0) return;
        double eases = Math.Min(slept * (abed ? BedEasesAnHour : tent ? TentEasesAnHour : RoughEasesAnHour) - who.RestEased, who.WorkedOn == Day ? who.Worked : 0);
        if (eases > 0) { who.Worked -= eases; who.RestEased += eases; who.EasedToday += eases; }
        int due = (int)(slept * (abed ? BedMendsAnHour : tent ? TentMendsAnHour : RoughMendsAnHour)) - who.RestGave, gives = Math.Min(due, Math.Min((abed ? BedMends : tent ? TentMendsADay : RoughMendsADay) - who.RestMended, (abed ? 100 : (int)(RestedWithoutABed * 100)) - who.Health));
        if (gives <= 0) return; who.Restore(who.Health + gives); who.RestGave += gives; who.RestMended += gives;
    }
    const double QuarterHour = 0.25;
    /// <summary>What an hour up and about gives back to somebody fed and watered who has not yet learnt to bear it: a fifth of the day's strength. Doubled while the game is being tested.</summary>
    public const double AwakeEasesAnHour = 0.2 * Settler.ADay;
    /// <summary>Exhaustion wears off slowly in whoever is up, without their resting for it: sooner the better they bear it, and half as fast hungry or thirsty, a quarter both.</summary>
    public void Recovers(Settler who, double hours)
    {
        if (who.WorkedOn != Day || who.Worked <= 0 || who.Health <= 0) return;
        hours *= (1 + who.Endurance - Mastery.Least) * (who.DaysHungry > 0 ? 0.5 : 1) * (who.DaysDry > 0 ? 0.5 : 1);
        int was = (int)(who.Worked / Settler.ADay * 100); who.Worked = Math.Max(0, who.Worked - hours * AwakeEasesAnHour); if ((int)(who.Worked / Settler.ADay * 100) != was) who.Touch();
    }

    /// <summary>How the sleep of somebody who lies down of their own will is going. Nothing of it while they are up.</summary>
    public Slumber Sleeping(Settler who, double hour)
    {
        if (who.RestsFrom <= 0) return default; bool abed = who.LiesAtHome, tent = who.LiesInATent; int whole = abed ? 100 : (int)(RestedWithoutABed * 100); double left = who.DayLeft(Day) / Settler.ADay;
        bool mended = who.Health >= whole || who.RestMended >= (abed ? BedMends : tent ? TentMendsADay : RoughMendsADay), eased = left >= 1 - 1e-6;
        string says = who.DaysHungry > 0 ? "You are hungry. Sleep does nothing for you until you eat." : who.Health >= 100 && left >= 1 - 1e-6 ? "You are fully rested." : !mended || !eased ? abed ? "Good sleep." : tent ? "Fair sleep. A bed would do more." : "Poor sleep. A bed would do three times as much."
            : who.Health < 100 && who.Health >= whole ? "Only a bed will mend you further." : "Sleep has done all it can for you today.";
        return new(abed ? "Asleep in a bed" : tent ? "Asleep in a tent" : "Asleep on the bare ground", says, (float)(Math.Floor(Math.Max(0, hour - who.RestsFrom) * 12) / 12), (byte)who.Health, (byte)who.RestGave, (byte)Math.Round(left * 100), (byte)Math.Round(who.RestEased / Settler.ADay * 100));
    }

    /// <summary>They get up. Says how long and how well they slept, and what befell them meanwhile.</summary>
    public string Rise(Settler who, double hour)
    {
        if (who.RestsFrom <= 0) return ""; Resting(who, hour); double slept = Math.Max(0, hour - who.RestsFrom); bool abed = who.LiesAtHome, tent = who.LiesInATent; int gave = who.RestGave, eased = (int)Math.Round(who.RestEased / Settler.ADay * 100); who.RestsFrom = 0; who.RestGave = 0; string told = Wake(who), back = eased > 0 ? $" It took {eased}% off your exhaustion." : ""; who.Touch();
        if (tent) return $"You get up after {(slept < 1 ? $"{Math.Max(1, (int)(slept * 60))} minutes" : slept < 1.5 ? "an hour" : $"{slept:0} hours")} in a tent. {(gave > 0 ? $"Fair sleep: you are the better by {gave}." : eased > 0 ? "Fair sleep." : who.DaysHungry > 0 ? "Sleep mends nobody who is hungry." : who.Health >= (int)(RestedWithoutABed * 100) ? "Fair sleep, but only a bed mends anybody further than you are." : $"Too short to mend anything: a tent mends {TentMendsAnHour:0} an hour, {TentMendsADay} a day.")}{back} {told}".Trim();
        string time = slept < 1 ? $"{Math.Max(1, (int)(slept * 60))} minutes" : slept < 1.5 ? "an hour" : $"{slept:0} hours";
        string how = gave > 0 ? abed ? $"Good sleep: you are the better by {gave}." : $"Poor sleep: you are the better by {gave}, and stiff with it."
            : eased > 0 ? abed ? "Good sleep." : "Poor sleep." : who.DaysHungry > 0 ? "Sleep mends nobody who is hungry." : who.Health >= (abed ? 100 : (int)(RestedWithoutABed * 100)) ? abed ? "You were whole already." : "Poor sleep, and the ground mends nobody further than you are." : abed ? $"Too short to mend anything: a bed mends {BedMendsAnHour:0} an hour, {BedMends} a day." : $"Poor sleep, and too short to mend anything: the ground mends {RoughMendsAnHour:0} an hour where a bed mends {BedMendsAnHour:0}.";
        return $"You get up after {time} {(abed ? "in a bed" : "on the bare ground")}. {how}{back} {told}".Trim();
    }

    /// <summary>Somebody who plays goes away: they go to their own bed if it is near, or lie down where they are, and stay in the land.</summary>
    public Point LieDown(Settler who, Point at, double facing)
    {
        if (who is { RestsFrom: > 0, LiesUp: > 0, LiesAt: { } abed }) { who.RestsFrom = 0; who.LeftOn = Day; if (who.SleptSinceDay < 0) who.SleptSinceDay = Day; Stands(who, abed); return abed; }      // already in a bed of the house they are in: they sleep on in it
        who.LiesUp = 0; who.RestsFrom = 0; who._whileAsleep.Clear(); who.LiesAtHome = false; who.LiesInATent = false; if (who.LiesAt == null) { who.LeftOn = Day; who.SleptSinceDay = Day; }
        if (_berths.Where(b => CanSleepIn(who, b)).OrderBy(b => Map.Distance(b.At, at)).FirstOrDefault() is { } bed && Map.Distance(bed.At, at) < GoesHomeToSleep) { at = bed.Foot; facing = bed.Facing; who.LiesAtHome = true; }
        else if (KinOf(who) is { } kin && Roofed(kin) && Map.Distance(HomeOf(kin), at) < GoesHomeToSleep) { at = HomeOf(kin); who.LiesAtHome = true; }      // a son or daughter goes home to sleep
        else if (TentOf(who) is { } tent && Map.Distance(tent.At, at) < GoesHomeToSleep) { at = BedrollIn(tent); facing = tent.Facing; who.LiesInATent = true; }
        who.LiesAt = at; who.LiesFacing = facing; Stands(who, at); return at;
    }

    /// <summary>They wake: whoever plays them is back. Says what befell them meanwhile.</summary>
    public string Wake(Settler who)
    {
        string told = who._whileAsleep.Count == 0 ? "" : "While you slept: " + string.Join(" ", who._whileAsleep); if (who.RestsFrom <= 0 && KeptFor(who) is { Length: > 0 } kept) told = $"{told} {kept}".Trim(); who._whileAsleep.Clear(); who.LiesAt = null; who.SleptSinceDay = -1; who.LiesUp = 0; who.LiesAtHome = false; who.LiesInATent = false; return told;
    }

    /// <summary>
    /// Goes through a sleeper: the purse, or the best of the pack that the thief can carry. It may wake them. It is theft whether
    /// or not it does, for whoever sees it; a sleeper who wakes has seen it.
    /// </summary>
    public (string What, long Value, bool Woke) Rifle(Settler thief, Settler sleeper, bool purse)
    {
        if (sleeper.LiesAt is not { } at || !_settlers.Contains(thief) || thief == sleeper || Child(thief) || Child(sleeper)) return ("", 0, false);
        bool woke = _rng.Chance(Math.Min(0.95, (purse ? StirsAtPurse : StirsAtPack) * (sleeper.StirredOn == Day ? SleepsLightly : 1)));
        if (woke) { sleeper.StirredOn = Day; sleeper._whileAsleep.Add("You woke with a hand in your " + (purse ? "purse" : "pack") + " and cried out."); return ("", 0, true); }
        var (what, value) = Strip(thief, sleeper, purse, at, sleeper._whileAsleep.Add); return (what, value, false);
    }
    /// <summary>Takes the purse, or the best of the pack and the keys, off somebody who cannot stop it: asleep, or struck down.</summary>
    public (string What, long Value) Strip(Settler by, Settler from, bool purse, Point at, Action<string> note)
    {
        if (!_settlers.Contains(by) || !_settlers.Contains(from) || by == from || Child(by) || Child(from)) return ("", 0);
        var price = Nearest(at).Market.Price; long value = 0; string what = "";
        if (purse) { value = from.Coins; if (value > 0) { Passes(from, by, value); what = $"{value:N0} coins"; note($"Your purse was emptied of {value:N0} coins."); } }
        else
        {
            int best = -1; double worth = 0;
            for (int w = 0; w < Callings.Wares; w++) if ((Ware)w != Ware.Beast && from.Has((Ware)w) is > 0 and var n && by.RoomFor((Ware)w) > 0 && n * price[w] > worth) { worth = n * price[w]; best = w; }
            if (best >= 0) { int n = Math.Min(from.Has((Ware)best), by.RoomFor((Ware)best)); if (from.Spend((Ware)best, n)) { n = by.Take((Ware)best, n); value = (long)(n * price[best]); what = $"{n} {Named((Ware)best)}"; note($"{n} {Named((Ware)best)} went from your pack."); } }
        }
        // The keys on them go with whatever else leaves the pack.
        if (!purse && from.Keys.Count > 0) { int n = 0; foreach (int k in from.Keys.ToArray()) if (from.DropKey(k)) { by.TakeKey(k); n++; } what += (what == "" ? "" : " and ") + (n == 1 ? "a key" : $"{n} keys"); note(n == 1 ? "A key went from your pack." : $"{n} keys went from your pack."); }
        if (!purse && from.Papers.Count > 0) { int n = 0; foreach (var p in from.Papers.ToArray()) if (by.Papers.Count < PapersAtMost && from.DropPaper(p)) { by.TakePaper(p); n++; } if (n > 0) { what += (what == "" ? "" : " and ") + (n == 1 ? "a paper" : $"{n} papers"); note(n == 1 ? "A paper went from your pack." : $"{n} papers went from your pack."); } }
        return (what, value);
    }

    /// <summary>Something more for a sleeper to be told on waking.</summary>
    public void TellAsleep(Settler sleeper, string what) { if (sleeper.LiesAt != null) sleeper._whileAsleep.Add(what); }

    /// <summary>What a sleeper has on them that fingers could find: coins, and how many kinds of goods.</summary>
    public (long Coins, int Kinds) OnASleeper(Settler sleeper) { int kinds = 0; for (int w = 0; w < Callings.Wares; w++) if ((Ware)w != Ware.Beast && sleeper.Has((Ware)w) > 0) kinds++; return (sleeper.Coins, kinds); }

    /// <summary>A sleeper is struck. They are hurt, and know of it when they wake. True if it has struck them down.</summary>
    public bool StrikeAsleep(Settler by, Settler sleeper, int harm)
    {
        if (sleeper.LiesAt == null) return false; sleeper.Wound(harm); sleeper.StirredOn = Day;
        if (sleeper.Health > 0) { sleeper._whileAsleep.Add("Somebody struck you as you slept."); return false; }
        sleeper._whileAsleep.Add("You were struck down in your sleep, and what you carried lay there for the taking."); return true;
    }

    /// <summary>A woken sleeper with nowhere safe gets up and beds down again somewhere else near by.</summary>
    public Point MovesOff(Settler sleeper, Point from)
    {
        if (sleeper.LiesAt is not { } at || sleeper.LiesAtHome) return sleeper.LiesAt ?? from;
        for (int i = 0; i < 24; i++) { var to = Map.About(at, 18 + i, (int)(sleeper.Coins % 9973) + Day * 31 + i * 7919); if (!Land.Wet(to) && Map.Distance(to, from) > 12 && Nearest(to).Streets.Open(to)) { sleeper.LiesAt = to; Stands(sleeper, to); sleeper._whileAsleep.Add("You got up and bedded down again somewhere quieter."); return to; } }
        return at;
    }
}
