namespace LivingWorld.Sim;

// What is done unseen. Nobody is invisible: whether a deed is noticed is RealmFrames.Notices, by real eyes and ears.
// A thief gets better only by thieving: there is no list to pick the trade from and nobody is told of it.
//
// shortcut: only another player's purse can be lifted this way; a villager's is their household's store, taken at its chest.
// Give villagers a purse of their own when coins are things.

public sealed partial class Settler
{
    /// <summary>Purses they have tried for. Nobody else can see it.</summary>
    public int Liftings { get; internal set; }
    /// <summary>The hour of their last try, counted from one so that nought means never.</summary>
    public int LiftedHour { get; internal set; }
    /// <summary>Locks they have tried to work open quietly.</summary>
    public int Pickings { get; internal set; }
}

public sealed partial class Realm
{
    /// <summary>The most a hand gets out of a purse at one go, and how often in a hundred a first try is felt. Each try after is felt a little less often, never less than the last number.</summary>
    public const double PurseReach = 1.8;
    public const int LiftsAtMost = 40, FumblesAtFirst = 60, FumblesLess = 5, FumblesAtLeast = 10;
    /// <summary>How often in a hundred a first try at a lock fails; each try after fails a little less often, never less than the last number.</summary>
    public const int SlipsAtFirst = 70, SlipsLess = 6, SlipsAtLeast = 10;
    /// <summary>One try at working a lock open. shortcut: every lock is as hard as every other; let a better smith's lock take longer when locks are made things.</summary>
    bool Picks(Settler who) { uint chance = unchecked((uint)(Day * 2654435761u) ^ (uint)(_settlers.IndexOf(who) * 40503) ^ (uint)(who.Pickings * 69069)) % 100; bool slips = chance < Math.Max(SlipsAtLeast, SlipsAtFirst - SlipsLess * who.Pickings); who.Pickings++; who.Touch(); return !slips; }
    /// <summary>A hand in somebody's purse from behind: a few coins, never all of it. A fumble gets nothing and is felt.</summary>
    public (long Coins, bool Fumbled) PickPocket(Settler by, Settler from, int hour = -1)
    {
        if (!_settlers.Contains(by) || !_settlers.Contains(from) || by == from || Child(by) || from.Coins <= 0) return (0, false);
        // Its own reckoning, never the land's dice, so that a theft changes nothing else that happens.
        uint chance = unchecked((uint)(Day * 73856093) ^ (uint)(_settlers.IndexOf(by) * 19349663) ^ (uint)(by.Liftings * 83492791)) % 100; bool fumbled = chance < Math.Max(FumblesAtLeast, FumblesAtFirst - FumblesLess * by.Liftings); by.Liftings++; if (hour >= 0) by.LiftedHour = hour + 1; by.Touch();
        if (fumbled || from.Coins <= 0) return (0, fumbled); long take = Math.Min(from.Coins, Math.Clamp(from.Coins / 10, 3, LiftsAtMost)); from.Pay(-take); by.Pay(take); return (take, false);
    }

    /// <summary>How likely a deed nobody saw leaves something to know the doer by, in a hundred: at first, less for each purse lifted and lock worked before, and at least.</summary>
    public const int ClueAtFirst = 60, ClueLess = 5, ClueAtLeast = 15;
    public static int ClueChance(int practice) => Math.Max(ClueAtLeast, ClueAtFirst - ClueLess * practice);
    /// <summary>How many deeds nobody saw have left a clue that was found.</summary>
    public int CluesFound { get; private set; }
    /// <summary>
    /// The morning after, a place with a guard looks over what was done there unseen. A thread on a nail, a footprint, a dropped button:
    /// with something of the kind the guards are told of somebody dressed as the doer was, just as if one had seen it. Other clothes shed
    /// it like any description. A practised hand leaves less behind.
    /// shortcut: the clue is a description and nothing to pick up, and only the place's own guard reads it; make it a thing others can find when detectives are built.
    /// </summary>
    void Clues()
    {
        for (int n = 0; n < _wrongs.Count; n++)
        {
            var c = _wrongs[n]; if (c.Searched || c.Settled || c.Day >= Day || c.Witnesses.Count > 0 || c.Told.Count > 0 || c.Quiet(c.Place)) continue; c.Searched = true;
            if (Places[c.Place].Market.Hands[(int)Job.Guard] <= 0) continue;
            uint dice = unchecked((uint)(c.Day * 2246822519u) ^ (uint)(_settlers.IndexOf(c.By) * 3266489917u) ^ (uint)((c.Victim + 7) * 668265263)) % 100;
            if (dice < ClueChance(c.By.Liftings + c.By.Pickings)) { c.Clue = true; c.Told.Add(c.Place); CluesFound++; c.By.Touch(); }
        }
    }

    /// <summary>The bunches of herbs a dose of poison takes, the nights it works before it brings somebody to the edge of death, and how much it slows them meanwhile.</summary>
    public const int PoisonHerbs = 2, PoisonKills = 3; public const double PoisonSlows = 0.2;
    /// <summary>Steeps herbs down to a dose of poison.
    /// shortcut: a dose is a count on its maker and neither falls with them nor can be found on them; make it a carried thing when searches are built.</summary>
    public Spell BrewPoison(Settler who)
    {
        if (!_settlers.Contains(who) || Child(who)) return new(false, ""); if (who.Has(Ware.Herb) < PoisonHerbs || !who.Spend(Ware.Herb, PoisonHerbs)) return new(false, $"A dose takes {PoisonHerbs} bunches of herbs, steeped strong.");
        who.Doses++; who.Touch(); return new(true, "You steep the herbs down to a dose of poison.");
    }
    /// <summary>Slips a dose into what somebody eats or drinks. They feel nothing until night. Whether anybody saw is for the caller to settle.</summary>
    public bool Poison(Settler by, Settler whom)
    {
        if (!_settlers.Contains(by) || !_settlers.Contains(whom) || by == whom || by.Doses <= 0 || Child(by) || Child(whom)) return false;
        by.Doses--; if (!whom.Poisoned) { whom.Poisoned = true; whom.PoisonedNights = 0; } by.Touch(); return true;
    }
    /// <summary>Each night poison sickens. Left alone it brings them to the edge of death and is then spent; herbs bound in time settle it.</summary>
    void Sicken(Settler who)
    {
        if (!who.Poisoned) return; who.Touch(); if (++who.PoisonedNights >= PoisonKills) { who.Poisoned = false; who.PoisonedNights = 0; Edge(who, "poison"); return; } who.Weaken(15, 10);
    }

    /// <summary>A robbery of this much or more is heard like a killing. What one who knew the face is worth as proof, and one who saw only clothes, or a clue; and how much it takes.</summary>
    public const long BigRobbery = 500; public const double FaceProves = 1, ClothesProve = 0.34, Proven = 1;
    /// <summary>How much there is to prove a deed by: those who knew the face, those who saw only what was worn, a clue, and what the one it was done to saw.</summary>
    public double Proof(Wrong c) => c.Knew.Count * FaceProves + (c.Witnesses.Count - c.Knew.Count) * ClothesProve + (c.Clue ? ClothesProve : 0) + (c.HarmedSawFace ? FaceProves : c.HarmedSaw ? ClothesProve : 0);
    /// <summary>
    /// Small things are settled at once. A killing or a big robbery is heard first: the place weighs what it has, and what is not proven
    /// falls there, the name with it, and is not raised there again. Only what is proven goes on to be paid for.
    /// shortcut: the hearing is held on the spot the day they are brought in, nobody speaks at it and nobody else can be blamed; give it its days, its speakers and death for a certain killing when odyssues says so.
    /// </summary>
    void Hear(Settler who, int place, List<Wrong> mine)
    {
        int fell = 0, stood = 0;
        foreach (var c in mine.ToArray())
        {
            if (c.Kind != CrimeKind.Killing && !(c.Kind == CrimeKind.Robbery && c.Value >= BigRobbery)) continue; if (Proof(c) >= Proven) { stood++; continue; }
            mine.Remove(c); c.Named.Remove(place); c.Told.Remove(place); (c.Hushed ??= new()).Add(place); fell++;
        }
        if (fell + stood > 0) who.Verdict = $"{Places[place].Name} held a hearing. " + (fell == 0 ? "" : fell == 1 ? "One charge was not proven and falls. " : $"{fell} charges were not proven and fall. ") + (stood == 0 ? "" : stood == 1 ? "One was proven." : $"{stood} were proven.");
    }

    /// <summary>Below this much diligence a guard can be bought. It depends on the person, and nobody can tell by looking.</summary>
    public const double TakesCoinBelow = 0.4;
    /// <summary>How many guards have taken coin to forget somebody.</summary>
    public int Bribes { get; private set; }
    List<Wrong> KnownTo(Settler who, int place) => _wrongs.Where(c => c.By == who && !c.Settled && (c.Named.Contains(place) || c.Told.Contains(place))).ToList();
    /// <summary>What a guard would want to forget what their place has on somebody: half the fines, and never nothing. Null when there is nothing to forget or they are no guard.</summary>
    public long? BribeAsked(Settler who, int guard) => guard >= 0 && guard < Souls.Count && Souls[guard] is { Alive: true, Calling: Job.Guard, Family: >= 0 } g && KnownTo(who, Families[g.Family].Place) is { Count: > 0 } mine ? Math.Max(10, mine.Sum(c => c.Fine) / 2) : null;
    /// <summary>
    /// Offers a guard coin to forget. One who can be bought takes it, and their place has never heard of the matter: nobody harmed sees a
    /// coin of it. One who cannot has had a good look at whoever offered, and now the place has a name for every one of those deeds.
    /// </summary>
    public Spell Bribe(Settler who, int guard)
    {
        if (!_settlers.Contains(who) || Child(who) || BribeAsked(who, guard) is not { } asks) return new(false, "They have nothing on you."); var g = Souls[guard]; int place = Families[g.Family].Place; var mine = KnownTo(who, place);
        if (g.Nature.Diligent >= TakesCoinBelow) { foreach (var c in mine) c.Named.Add(place); who.Touch(); return new(false, "They will not be bought, and they have had a good look at you now."); }
        if (who.Coins < asks) return new(false, $"They would forget it for {asks:N0}. You have not got it."); who.Pay(-asks); Families[g.Family].Coins += asks; foreach (var c in mine) { c.Named.Remove(place); c.Told.Remove(place); (c.Hushed ??= new()).Add(place); c.Searched = true; }
        Bribes++; who.Touch(); return new(true, $"They take {asks:N0} and have never heard of you.");
    }
}

public sealed partial class Settler
{
    /// <summary>What the last hearing over them found, until it has been told to them.</summary>
    public string? Verdict { get; set; }
    /// <summary>Doses of poison carried.</summary>
    public int Doses { get; internal set; }
    /// <summary>Whether poison is at work in them, and for how many nights it has been.</summary>
    public bool Poisoned { get; internal set; } public int PoisonedNights { get; internal set; }
}
