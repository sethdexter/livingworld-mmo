namespace LivingWorld.Sim;

// Whoever leads a place can name a steward: somebody of the place, villager or player, who keeps it for them while they are away. What the
// leader ordered stands. The steward looks to the chest, sees that the tax is gathered and the guards can be paid, and gives the orders in
// the leader's stead. Nothing binds them but what they think of the leader: one who thinks little of them helps themselves to the chest or
// talks the households round. With nobody to keep the place, the households drift away from a leader who is not there.

public sealed partial class Settlement
{
    int _steward, _heldFrom;
    /// <summary>Whom the leader named to keep the place while they are away, or -1.</summary>
    public int Steward { get => _steward - 1; internal set => _steward = value + 1; }
    /// <summary>The day the leader was found to be away, or -1 while they are there, and what the chest held then.</summary>
    internal int HeldFrom { get => _heldFrom - 1; set => _heldFrom = value + 1; } internal long HeldChest;
    /// <summary>How many of those days nobody faithful kept it.</summary>
    internal int Unkept;
}

public sealed partial class Realm
{
    /// <summary>So many days away before a steward turns on a leader, or households with nobody over them begin to drift, and what each day after that costs the leader in their eyes.</summary>
    const int StewardWaits = 5; const double DriftADay = 0.015;

    /// <summary>Whoever plays them is not there: they lie asleep, or the land walks them with their household.</summary>
    bool PlayerAway(Settler who) => who.LiesAt != null && who.RestsFrom <= 0 || LivedOn(who) != null;
    Settler? PlayerOf(int soul) => soul < 0 ? null : _settlers.Find(w => w.Soul == soul);
    bool NotThere(int soul) => PlayerOf(soul) is { } w ? PlayerAway(w) : Souls[soul] is var p && (Away(p) || p.Doing == Doing.Travel || Families[p.Family].Trip?.Who == soul);
    /// <summary>Who keeps a place just now in the stead of a leader who is away, or -1.</summary>
    public int Keeping(Settlement s) => s.Leader >= 0 && s.Steward >= 0 && s.Steward != s.Leader && CanLead(s, Souls[s.Steward]) && NotThere(s.Leader) && !NotThere(s.Steward) ? s.Steward : -1;
    /// <summary>The steward would rather lead the place themselves.</summary>
    bool Turns(Settlement s) => s.HeldFrom >= 0 && Day - s.HeldFrom >= StewardWaits && Keeping(s) is >= 0 and var k && !IsPlayed(k) && Souls[k] is var p && 0.5 * (p.Nature.Restless + 0.5 * Own(p.Seed, 0, 401) - 0.5 * p.Nature.Steady) - FeelingAbout(p, s.Leader) > 0.35;
    /// <summary>What it costs a leader in the eyes of the households that they are not there: nothing while somebody faithful keeps the place.</summary>
    double Missed(Settlement s) => s.HeldFrom < 0 || !IsPlayed(s.Leader) || Keeping(s) >= 0 && !Turns(s) ? 0 : DriftADay * Math.Max(0, s.Unkept - StewardWaits);

    void StewardDay(Settlement s)
    {
        if (s.Leader < 0) { s.Steward = -1; s.HeldFrom = -1; return; }
        if (s.Steward >= 0 && !CanLead(s, Souls[s.Steward])) s.Steward = -1;
        // A villager who leads leaves the place to whoever they think most of.
        if (s.Steward < 0 && !IsPlayed(s.Leader) && (Day + s.Id) % VoteDays == 1 && Able(s).Where(p => p.Id != s.Leader && !p.Played && !IsPlayed(p.Id) && CanLead(s, p) && Agrees(p, s.Leader)).OrderByDescending(p => FeelingAbout(Souls[s.Leader], p.Id)).FirstOrDefault() is { } best) s.Steward = best.Id;
        if (!NotThere(s.Leader)) { s.HeldFrom = -1; return; }
        if (s.HeldFrom < 0) { s.HeldFrom = Day; s.HeldChest = s.Treasury; s.Unkept = 0; if (Keeping(s) >= 0 && IsPlayed(s.Leader)) Tell("rule", $"{Souls[s.Steward].Name} keeps {s.Name} for {Souls[s.Leader].Name}, who is away."); }
        if (Keeping(s) < 0 || Turns(s)) s.Unkept++;
        // They ask for more when the chest would not pay the guards for another week.
        if (Keeping(s) is >= 0 and var k && !IsPlayed(k) && Day % 7 == (MarketDay(s.Market) + 2) % 7 && s.HouseTax < TaxFelt && s.Treasury < GuardDays * GuardsOf(s).Sum(p => p.Pay))
        { s.HouseTax = Math.Round(Math.Min(TaxFelt, s.HouseTax + 0.02), 2); Tell("rule", $"{Souls[k].Name}, who keeps {s.Name}, asks {InAHundred(s.HouseTax)} of each household, to pay its guards."); }
    }
    bool Agrees(Soul p, int leader) => FeelingAbout(p, leader) >= -0.1 && p.Nature.Diligent + 0.5 * FeelingAbout(p, leader) > 0.3;

    /// <summary>What became of the place somebody led while they were away. Empty if they led none, or were gone less than a day.</summary>
    string KeptFor(Settler who)
    {
        if (Places.Find(s => s.Leader == who.Soul && who.Soul >= 0) is not { HeldFrom: >= 0 } s) return ""; int from = s.HeldFrom, days = Day - from; s.HeldFrom = -1; if (days < 1) return "";
        string gone = $"{days} {(days == 1 ? "day" : "days")}", chest = $"The chest held {s.HeldChest:N0} when you left and holds {s.Treasury:N0} now."; if (s.Steward < 0) return $"Nobody kept {s.Name} for you in {gone}. {chest}";
        long took = s.Takings.Where(t => t.Who == s.Steward && t.Day >= from && t.Known.Count > 0).Sum(t => t.Coins);
        return $"{Souls[s.Steward].Name} was to keep {s.Name} for you, {gone}. {chest}{(took > 0 ? $" People say they took {took:N0} of it for themselves." : "")}";
    }

    // ---- what a played person can do about it, face to face ----

    /// <summary>The place they lead themselves, not one they keep for somebody.</summary>
    Settlement? Leads(Settler who) => who.Soul >= 0 ? Places.Find(s => s.Leader == who.Soul) : null;
    /// <summary>The place somebody was named steward of, whether or not its leader is there just now.</summary>
    public Settlement? StewardOf(int soul) => soul < 0 ? null : Places.Find(s => s.Leader >= 0 && s.Steward == soul);
    /// <summary>Whether they lead the place this person lives in and could name them its steward.</summary>
    public bool CanName(Settler who, int soul) => Leads(who) is { } s && soul >= 0 && soul < Souls.Count && soul != who.Soul && s.Steward != soul && CanLead(s, Souls[soul]);
    public string NameSteward(Settler who, int soul)
    {
        if (!CanName(who, soul)) return "They cannot keep it for you."; var s = Leads(who)!; var p = Souls[soul];
        if (!IsPlayed(soul) && !Agrees(p, who.Soul)) return $"{p.Name}: \u201c{(FeelingAbout(p, who.Soul) < -0.1 ? "Find somebody who likes you." : "Not me. I have enough to see to.")}\u201d";
        s.Steward = soul; return $"{p.Name} keeps {s.Name} for you whenever you are away.";
    }
    /// <summary>The leader puts them out of it, or they give it up themselves.</summary>
    public string EndSteward(Settler who, int soul)
    {
        if (StewardOf(soul) is not { } s || s.Leader != who.Soul && soul != who.Soul) return "They keep nothing for you."; s.Steward = -1; return $"{(soul == who.Soul ? "You keep" : Souls[soul].Name + " keeps")} {s.Name} no longer.";
    }
    /// <summary>What somebody is to the place as its steward, as anybody could say it. Null if they are not.</summary>
    public string? StewardInWords(int soul) => StewardOf(soul) is not { } s ? null : Keeping(s) == soul ? $"Keeps {s.Name} for {Souls[s.Leader].Name}, who is away" : $"Steward of {s.Name}: keeps it when {Souls[s.Leader].Name} is away";
}
