namespace LivingWorld.Sim;

/// <summary>A named faith or creed founded at an altar or chapel, with its rite, tithe rate, coffer, and any settlements that have banned it.</summary>
public sealed class Faith
{
    public int Id, FounderSettlerPlusOne, FounderSoulPlusOne, Place, BegunDay;
    public string Name = "", Rite = "";
    public int TithePercent = 5;
    public long Coffer;
    public bool Banned;
    public readonly HashSet<int> BannedIn = new();
    public int TithedOn = -1;
}

/// <summary>What came of a formal trial held in a settlement.</summary>
public readonly record struct TrialVerdict(bool Done, bool Convicted, long Paid, long Fine, string Say);

public sealed partial class Family
{
    /// <summary>The faith this household follows, plus one (0 = unaligned).</summary>
    public int FaithIdPlusOne;
}

public sealed partial class Settler
{
    /// <summary>The faith this settler follows, plus one (0 = unaligned), and the last day plus one they preached.</summary>
    public int FaithIdPlusOne;
    public int PreachedDayPlusOne;
}

public sealed partial class Realm
{
    // ---- §15 rival faiths, preaching, shrines & tithes ----

    List<Faith>? _faiths;
    public IReadOnlyList<Faith> Faiths => _faiths ??= new();

    public Faith? FaithById(int id) => _faiths?.Find(f => f.Id == id);

    /// <summary>Clears a villager who was framed by a disguise at a hearing, restoring their reputation and warning the place of an impostor.</summary>
    public Spell ClearFramedAtTrial(Settler actor, int place, int soulId)
    {
        if (!_settlers.Contains(actor) || place < 0 || place >= Places.Count || soulId < 0 || soulId >= Souls.Count)
            return new(false, "There is no such hearing here.");
        var framed = _wrongs.Where(c => !c.FrameCleared && c.FramedSoulPlusOne == soulId + 1 && (c.Place == place || c.Told.Contains(place))).ToList();
        if (framed.Count == 0) return new(false, $"{Souls[soulId].Name} stands under no false accusation here.");
        foreach (var c in framed)
        {
            c.FrameCleared = true;
            c.Told.Add(place);
            foreach (int id in c.Witnesses)
                if (id >= 0 && id < Souls.Count && Souls[id].Family != Souls[soulId].Family)
                    Moves(Souls[id], soulId, 0.25);
        }
        actor.Touch();
        return new(true, $"{Souls[soulId].Name} is cleared by alibi. {Places[place].Name} watches for an impostor.");
    }
    public Faith? FaithOf(Settler who) => who.FaithIdPlusOne > 0 ? FaithById(who.FaithIdPlusOne - 1) : null;
    public Faith? FaithOf(Family f) => f.FaithIdPlusOne > 0 ? FaithById(f.FaithIdPlusOne - 1) : null;
    public bool IsFaithBanned(Faith faith, int place) => faith.Banned || faith.BannedIn.Contains(place);

    /// <summary>Founds a distinct named faith/creed when standing at the founder's priest candle table or a finished chapel/shrine.</summary>
    public (Faith? Made, string Say) FoundFaith(Settler founder, Point at, string name, string rite, int tithePercent = 5)
    {
        if (!_settlers.Contains(founder)) return (null, "");
        if (!AtAltarOrShrine(founder, at))
            return (null, "Stand at your priest's candle table or a chapel to found a faith.");
        name = name.Replace('[', '(').Replace(']', ')').Trim();
        rite = rite.Replace('[', '(').Replace(']', ')').Trim();
        if (name.Length == 0) return (null, "Give your creed a name.");
        if (name.Length > 48) name = name[..48];
        if (rite.Length == 0) rite = "the keeping of the light";
        if (rite.Length > 120) rite = rite[..120];
        var list = _faiths ??= new();
        if (list.Exists(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)))
            return (null, "That creed is already spoken of in the land.");
        int place = (PlaceAt(at, 400) ?? Nearest(at)).Id;
        int me = _settlers.IndexOf(founder);
        var faith = new Faith
        {
            Id = list.Count,
            FounderSettlerPlusOne = me + 1,
            FounderSoulPlusOne = founder.Soul >= 0 ? founder.Soul + 1 : 0,
            Place = place,
            BegunDay = Day,
            Name = name,
            Rite = rite,
            TithePercent = Math.Clamp(tithePercent, 0, 50)
        };
        list.Add(faith);
        founder.FaithIdPlusOne = faith.Id + 1;
        founder.Touch();
        Tell("faith", $"A new creed, {faith.Name}, is proclaimed at {Places[place].Name}.");
        return (faith, $"You proclaim {faith.Name} ({faith.Rite}), asking a tithe of {faith.TithePercent}%.");
    }

    /// <summary>Preaches the settler's faith once per day in a living settlement, gathering nearby villagers and converting receptive households.</summary>
    public (bool Done, int Converted, List<int> Gathered, string Say) Preach(Settler preacher, Point at)
    {
        var gathered = new List<int>();
        if (!_settlers.Contains(preacher)) return (false, 0, gathered, "");
        if (FaithOf(preacher) is not { } faith) return (false, 0, gathered, "You follow no proclaimed faith to preach.");
        if (PlaceAt(at, 400) is not { Living: true } s) return (false, 0, gathered, "There is no living village here to preach to.");
        if (preacher.PreachedDayPlusOne == Day + 1) return (false, 0, gathered, "You have preached today already.");
        if (preacher.DayLeft(Day) < 0.25 - 1e-6) return (false, 0, gathered, "You are too exhausted to preach today.");

        if (IsFaithBanned(faith, s.Id))
        {
            Strength(preacher, 0.25);
            preacher.PreachedDayPlusOne = Day + 1;
            int witness = s.Leader >= 0 && Souls[s.Leader].Alive ? s.Leader : GuardOf(s.Id) is >= 0 and var gd ? gd : s.Families.SelectMany(f => Families[f].Members).FirstOrDefault(m => Souls[m].Alive, -1);
            if (witness >= 0)
            {
                var c = new Wrong { Kind = CrimeKind.Rule, By = preacher, Victim = witness, Family = Souls[witness].Family, Day = Day, Place = s.Id, Look = preacher.Look, Value = 25, Witnesses = new[] { witness } };
                c.Knew.Add(witness); c.Told.Add(s.Id); c.Named.Add(s.Id); _wrongs.Add(c);
            }
            preacher.Touch();
            return (false, 0, gathered, $"{faith.Name} is forbidden in {s.Name}; preaching it openly is held against you.");
        }

        if (Strength(preacher, 0.25) <= 0) return (false, 0, gathered, "You are too exhausted to preach today.");
        preacher.PreachedDayPlusOne = Day + 1;

        double skill = preacher.CraftSkill(Job.Priest);
        var houses = s.Families.Select(i => Families[i]).Where(f => !f.Gone && f.Members.Count > 0 && !Shuns(f, preacher)).Take(12).ToList();
        int converted = 0;
        foreach (var f in houses)
        {
            gathered.AddRange(f.Members.Where(i => Souls[i].Alive && Souls[i].Grown(Day)));
            Know(preacher, f.Id);
            if (f.FaithIdPlusOne == faith.Id + 1) continue;

            var rival = FaithOf(f);
            int rivalTithe = rival != null && !IsFaithBanned(rival, s.Id) ? rival.TithePercent : 12;
            double titheEdge = (rivalTithe - faith.TithePercent) * 0.03;
            double familiarity = Math.Min(0.35, preacher.DealingsWith(f.Id) * 0.06);
            double receptiveness = 0.25 + 0.35 * skill + familiarity + titheEdge - (rival != null ? 0.18 : 0);
            double roll = Own(f.Id, Day + faith.Id * 17, 613);
            if (receptiveness > roll)
            {
                f.FaithIdPlusOne = faith.Id + 1;
                converted++;
            }
        }
        preacher.Crafts[Job.Priest] = skill + 0.02 * Math.Max(0, 1.4 - skill);
        preacher.Touch();
        if (converted > 0) Tell("faith", $"{converted} {(converted == 1 ? "household" : "households")} of {s.Name} turn to {faith.Name}.");
        return (true, converted, gathered, $"You preach {faith.Name} in {s.Name}: {gathered.Count} listen, and {converted} {(converted == 1 ? "household turns" : "households turn")} to your rite.");
    }

    Settler? HolderOfCoffer(Faith faith) =>
        faith.FounderSettlerPlusOne > 0 && faith.FounderSettlerPlusOne <= _settlers.Count
            ? _settlers[faith.FounderSettlerPlusOne - 1]
            : _settlers.FirstOrDefault(s => s.FaithIdPlusOne == faith.Id + 1);

    /// <summary>Collects the weekly 7-day tithes from unbanned follower households of a faith (or all faiths on every 7th day), conserving total coins.</summary>
    public (bool Done, long Gathered, int Houses, string Say) CollectTithes(Settler founder, Point at)
    {
        if (!_settlers.Contains(founder) || FaithOf(founder) is not { } faith)
            return (false, 0, 0, "You lead no faith to gather tithes for.");
        if (faith.FounderSettlerPlusOne != _settlers.IndexOf(founder) + 1)
            return (false, 0, 0, $"Only the founder of {faith.Name} gathers its tithes.");
        if (faith.TithedOn >= 0 && Day - faith.TithedOn < ServiceEvery)
            return (false, 0, 0, $"Tithes for {faith.Name} were gathered {Day - faith.TithedOn} days ago; wait {ServiceEvery - (Day - faith.TithedOn)} more.");
        var (sum, houses) = GatherFaithTithe(faith, PlaceAt(at, 400)?.Id);
        return (true, sum, houses, houses == 0 ? $"No unbanned household had tithes to give {faith.Name} today." : $"{houses} {(houses == 1 ? "household gives" : "households give")} {sum:N0} coins in tithes to {faith.Name}.");
    }

    /// <summary>Runs weekly tithe collection across all faiths when <c>Day % 7 == 0</c>.</summary>
    public long CollectFaithTithes()
    {
        if (_faiths == null || Day % ServiceEvery != 0) return 0;
        long total = 0;
        foreach (var faith in _faiths)
        {
            if (faith.TithedOn == Day) continue;
            total += GatherFaithTithe(faith, null).Sum;
        }
        return total;
    }

    /// <summary>Autonomous 7-day tithe collection during <see cref="StepDay"/> for faiths whose 7-day cycle has elapsed.</summary>
    internal void FaithsDay()
    {
        if (_faiths == null || _faiths.Count == 0) return;
        foreach (var faith in _faiths)
        {
            int since = faith.TithedOn >= 0 ? faith.TithedOn : faith.BegunDay;
            if (Day - since >= ServiceEvery) GatherFaithTithe(faith, null);
        }
    }

    (long Sum, int Houses) GatherFaithTithe(Faith faith, int? onlyPlace)
    {
        faith.TithedOn = Day;
        if (faith.TithePercent <= 0) return (0, 0);
        var holder = HolderOfCoffer(faith);
        long sum = 0;
        int houses = 0;
        foreach (var f in Families)
        {
            if (f.Gone || f.FaithIdPlusOne != faith.Id + 1 || onlyPlace is { } op && f.Place != op || IsFaithBanned(faith, f.Place)) continue;
            var s = Places[f.Place];
            if (!s.Living) continue;
            long spare = Math.Max(0, f.Coins - (long)Math.Ceiling(Eats(f) * s.Market.Plain * 2));
            long ask = Math.Max(1, (long)Math.Round(s.Market.DaysPay * faith.TithePercent / 100.0));
            long give = Math.Min(spare, ask);
            if (give <= 0) continue;
            f.Coins -= give;
            // Keep coins inside tracked simulation purses/treasury so CountCoins() == CoinsBrought is strictly invariant!
            if (holder != null) holder.Pay(give);
            else s.Treasury += give;
            faith.Coffer += give;
            sum += give;
            houses++;
        }
        holder?.Touch();
        return (sum, houses);
    }

    /// <summary>Distributes up to <paramref name="amount"/> of recorded tithe coffer from the founder to the poorest household or chapel chest in <paramref name="place"/>.</summary>
    public Spell DistributeTithes(Settler founder, int place, long amount, bool toPoor = true)
    {
        if (!_settlers.Contains(founder) || FaithOf(founder) is not { } faith || faith.FounderSettlerPlusOne != _settlers.IndexOf(founder) + 1)
            return new(false, "Only a faith's founder distributes its coffer.");
        if (place < 0 || place >= Places.Count || Places[place] is not { Living: true } s) return new(false, "There is no village here.");
        long give = Math.Min(Math.Min(Math.Max(0, amount), faith.Coffer), founder.Coins);
        if (give <= 0) return new(false, "There are no tithes in hand to distribute.");
        founder.Pay(-give);
        faith.Coffer -= give;
        if (toPoor && s.Families.Select(i => Families[i]).Where(f => !f.Gone && f.Members.Count > 0).OrderBy(f => (double)f.Coins / f.Members.Count).FirstOrDefault() is { } poor)
        {
            poor.Coins += give;
            Know(founder, poor.Id);
            founder.Touch();
            return new(true, $"You distribute {give:N0} coins of {faith.Name}'s tithes to the {NameOf(poor)} household.");
        }
        s.Treasury += give;
        founder.Touch();
        return new(true, $"You place {give:N0} coins of {faith.Name}'s tithes into the chest of {s.Name}.");
    }

    /// <summary>Bans/persecutes a faith in a settlement: by its village leader, or by a rival majority faith when a high-tithe cult (>= 15%) stirs unrest.</summary>
    public Spell BanFaith(Settler actor, int faithId, int place)
    {
        if (!_settlers.Contains(actor) || place < 0 || place >= Places.Count || Places[place] is not { Living: true } s)
            return new(false, "There is no village here.");
        if (FaithById(faithId) is not { } target) return new(false, "No such creed is known.");
        if (target.BannedIn.Contains(place)) return new(false, $"{target.Name} is banned in {s.Name} already.");

        bool isLeader = LedBy(actor) == s;
        var actorFaith = FaithOf(actor);
        int houses = s.Families.Count(i => !Families[i].Gone);
        int rivalFollowers = actorFaith != null && actorFaith != target ? s.Families.Count(i => !Families[i].Gone && Families[i].FaithIdPlusOne == actorFaith.Id + 1) : 0;
        bool majorityUnrest = actorFaith != null && actorFaith != target && rivalFollowers * 2 > Math.Max(1, houses) && target.TithePercent >= 15;

        if (!isLeader && !majorityUnrest)
            return new(false, $"Only who leads {s.Name} (or a majority faith against an exacting cult) may ban a creed here.");

        target.BannedIn.Add(place);
        actor.Touch();
        Tell("faith", $"{s.Name} bans the rites and tithes of {target.Name}.");
        return new(true, $"{s.Name} forbids {target.Name}: its preaching and tithes are halted here.");
    }

    // ---- §12 arson & formal court trials ----

    public const double ArsonReach = 8, ArsonBlazeHours = 4 * HoursALog;

    /// <summary>Sets fire to a nearby wooden structure, stead, stall, or house with a lit torch (or existing blaze), damaging it, lighting a visible 3D Campfire, and recording <see cref="CrimeKind.Arson"/>.</summary>
    public Deed SetArson(Settler who, Point at, List<int> witnesses)
    {
        if (!_settlers.Contains(who) || Child(who)) return new(false, "You cannot do that.", 0, 0, 0, 0);
        if (!who.TorchLit && FireBy(at, FireReach) == null)
            return new(false, "You need a lit torch in hand to set a building alight.", 0, 0, 0, 0);
        if (Land.Wet(at)) return new(false, "Nothing catches in the water.", 0, 0, 0, 0);

        var place = PlaceAt(at, 400) ?? Nearest(at);
        var m = place.Market;

        // Find nearest wooden target within ArsonReach: player stead, player stall, village structure, or villager house.
        var stead = _steads.FirstOrDefault(st => st.Keeper != who && st.Cells.Any(c => Map.Distance(c, at) <= ArsonReach));
        var booth = stead == null ? _booths.FirstOrDefault(b => b.Stands && b.Keeper != who && b.Plot is { } p && Map.Distance(p, at) <= ArsonReach) : null;
        var work = stead == null && booth == null ? Works.Where(w => w.Done && w.Planks > 0 && Map.Distance(w.Place.At, at) <= ArsonReach + 4).OrderBy(w => Map.Distance(w.Place.At, at)).FirstOrDefault() : null;
        Family? houseFam = null;
        if (stead == null && booth == null && work == null)
            houseFam = place.Families.Select(i => Families[i]).Where(f => !f.Gone && f.Home is { Timber: > 0 } h && h.Pitch.Covers(at, ArsonReach)).OrderBy(f => Map.Distance(f.Home!.Pitch.Middle, at)).FirstOrDefault();

        if (stead == null && booth == null && work == null && houseFam == null)
            return new(false, "There is no wooden building or stall within reach to set alight.", 0, 0, 0, 0);

        Point blazeAt = at;
        long damageValue;
        Deed deed;

        if (stead != null)
        {
            blazeAt = stead.Cells.OrderBy(c => Map.Distance(c, at)).First();
            if (stead.Timber <= 0) stead.Timber = Math.Max(12, stead.Cells.Count * 4);
            double scorched = Math.Max(4, stead.Timber * 0.18);
            stead.Worn = Math.Min(stead.Timber, stead.Worn + scorched);
            damageValue = Math.Max(100, (long)Math.Ceiling(scorched * m.Price[(int)Ware.Plank]));
            TellAsleep(stead.Keeper, "Smoke and flame scorched your walls in the night.");
            stead.Keeper.Touch();
            LightBlaze(blazeAt);
            deed = Wronged(CrimeKind.Arson, who, stead.Keeper, blazeAt, damageValue, witnesses);
        }
        else if (booth != null)
        {
            blazeAt = booth.Plot ?? at;
            damageValue = Math.Max(100, (long)Math.Ceiling(StallPlanks * m.Price[(int)Ware.Plank]));
            CloseBooth(booth);
            LightBlaze(blazeAt);
            deed = Wronged(CrimeKind.Arson, who, booth.Keeper, blazeAt, damageValue, witnesses);
        }
        else if (work != null)
        {
            blazeAt = work.Place.At;
            double scorchedPlanks = Math.Max(2, work.NeedPlanks * 0.2);
            double crackedStone = work.NeedStone > 0 ? Math.Max(1, work.NeedStone * 0.1) : 0;
            work.Rotten += scorchedPlanks;
            work.Cracked += crackedStone;
            work.Version++;
            damageValue = Math.Max(120, (long)Math.Ceiling(scorchedPlanks * m.Price[(int)Ware.Plank] + crackedStone * m.Price[(int)Ware.Stone]));
            LightBlaze(blazeAt);
            int victim = work.Owner >= 0 && !Families[work.Owner].Gone && Families[work.Owner].Members.Count > 0
                ? Families[work.Owner].Members[0]
                : place.Leader >= 0 && Souls[place.Leader].Alive ? place.Leader
                : place.Families.SelectMany(f => Families[f].Members).First(id => Souls[id].Alive);
            deed = Wronged(CrimeKind.Arson, who, victim, damageValue, 0, 0, witnesses);
        }
        else
        {
            var h = houseFam!.Home!;
            blazeAt = h.Pitch.Door;
            double scorched = Math.Max(3, h.Timber * 0.2);
            houseFam.Worn = Math.Min(h.Timber * 0.9, houseFam.Worn + scorched);
            damageValue = Math.Max(120, (long)Math.Ceiling(scorched * m.Price[(int)Ware.Plank]));
            LightBlaze(blazeAt);
            int victim = Head(houseFam)?.Id ?? houseFam.Members.First(id => Souls[id].Alive);
            deed = Wronged(CrimeKind.Arson, who, victim, damageValue, 0, 0, witnesses);
        }

        Tell("crime", $"Fire was set to timber at {place.Name}!");
        return deed with { Say = $"Flames catch on the timber! {deed.Say}".Trim() };

        void LightBlaze(Point where)
        {
            var fire = FireBy(where, 2.5);
            if (fire == null) _fires.Add(fire = new Campfire { Id = _fireIds++, At = where });
            fire.Until = Math.Max(fire.Until, Hours(12) + ArsonBlazeHours);
        }
    }

    /// <summary>
    /// Convenes a formal trial in <paramref name="place"/> examining witness/clue records and any presented <paramref name="evidence"/> paper
    /// (handwriting skill vs local clerk/scribe eye, and wax seal authenticity). Convicts with coin-conserving restitution or acquits.
    /// </summary>
    public TrialVerdict HoldTrial(Settler prosecutor, Settler accused, int place, Paper? evidence = null)
    {
        if (!_settlers.Contains(prosecutor) || !_settlers.Contains(accused) || prosecutor == accused)
            return new(false, false, 0, 0, "Name another settler to bring to trial.");
        if (place < 0 || place >= Places.Count || Places[place] is not { Living: true } s)
            return new(false, false, 0, 0, "There is no living village here to hear a trial.");
        if (FineOn(prosecutor, place) > 0)
            return new(false, false, 0, 0, $"Nobody at {s.Name} will hear a charge from you while you are wanted here yourself.");
        if (evidence != null && !prosecutor.Papers.Contains(evidence))
            return new(false, false, 0, 0, "You must hold the paper you lay before the hearing.");

        int accusedIdx = _settlers.IndexOf(accused);
        double eye = ClerkSees;
        if (s.Clerk >= 0 && s.Clerk < _settlers.Count)
            eye = Math.Max(eye, HandOf(_settlers[s.Clerk].Penned));
        eye = Math.Max(eye, HandOf(prosecutor.Penned) * 0.85);

        // 1. Examine unanswered Wrong records against accused in or near this settlement.
        var charges = _wrongs.Where(c => c.By == accused && !c.Settled && !c.Quiet(place) && (c.Place == place || c.Named.Contains(place) || c.Told.Contains(place) || c.Harmed == prosecutor)).ToList();
        var provenWrongs = charges.Where(c => Proof(c) >= Proven || c.Witnesses.Count >= 2 || c.Clue && (c.Witnesses.Count >= 1 || c.HarmedSaw)).ToList();

        // 2. Examine presented physical Paper evidence (handwriting + wax seal).
        bool paperForgeryExposed = false;
        bool sealMismatchExposed = false;
        string paperNote = "";
        if (evidence != null)
        {
            bool tiedToAccused = evidence.Writer == accusedIdx || charges.Count > 0;
            if (tiedToAccused && evidence.Seal >= 0 && evidence.Seal != evidence.Hand)
            {
                sealMismatchExposed = true;
                paperNote = "The wax seal on the paper does not match the hand it claims.";
            }
            else if (tiedToAccused && (evidence.Wills >= 0 || evidence.WritKind is WritKind.SafeConduct or WritKind.Warrant or WritKind.BountySlip or WritKind.Deed) && evidence.Seal < 0 && evidence.Forged)
            {
                sealMismatchExposed = true;
                paperNote = "The paper lacks the claimed writer's wax seal.";
            }
            if (tiedToAccused && evidence.StubNumber > 0 && prosecutor.Papers.FirstOrDefault(st => st.IsStub && st.StubNumber == evidence.StubNumber) is { } heldStub && !MatchesStub(evidence, heldStub))
            {
                paperForgeryExposed = true;
                paperNote = $"The paper fails to fit torn counterfoil stub #{evidence.StubNumber}.";
            }
            if (tiedToAccused && !evidence.Forged && evidence.WritKind == WritKind.Contract && !evidence.Redeemed && IsWritExpired(evidence) && evidence.Hand == accusedIdx && WritAppliesTo(evidence, prosecutor))
            {
                long worth = WritWorth(evidence, s);
                int wit = s.Leader >= 0 && Souls[s.Leader].Alive ? s.Leader : GuardOf(place) is >= 0 and var gd ? gd : s.Families.SelectMany(f => Families[f].Members).First(id => Souls[id].Alive);
                var breach = new Wrong
                {
                    Kind = CrimeKind.Rule, By = accused, Victim = -1, Family = -1, Harmed = prosecutor,
                    HarmedSaw = true, HarmedSawFace = true, Day = Day, Place = place, Look = accused.Look,
                    Value = Math.Max(25, worth), Witnesses = new[] { wit },
                };
                breach.Knew.Add(wit); breach.Told.Add(place); breach.Named.Add(place);
                _wrongs.Add(breach); provenWrongs.Add(breach);
                evidence.Redeemed = true;
                paperNote = "The overdue signed contract stands unpaid past its term.";
            }
            if (tiedToAccused && evidence.Forged && (evidence.Skill <= eye || sealMismatchExposed))
            {
                paperForgeryExposed = true;
                if (paperNote.Length == 0) paperNote = "The clerk lays the writing to the light and exposes a forged hand.";
            }
            if (evidence.PactGuildPlusOne > 0 && _guilds.FirstOrDefault(g => g.Id == evidence.PactGuildPlusOne - 1 && g.Underhand) is { } pactGuild
                && (pactGuild.Fellows.Any(fl => fl.Who == accused) || evidence.Writer == accusedIdx || evidence.Hand == accusedIdx))
            {
                long fine = Permit * 2;
                int wit = s.Leader >= 0 && Souls[s.Leader].Alive ? s.Leader : GuardOf(place) is >= 0 and var gd ? gd : s.Families.SelectMany(f => Families[f].Members).First(id => Souls[id].Alive);
                var conspiracy = new Wrong
                {
                    Kind = CrimeKind.Rule, By = accused, Victim = -1, Family = -1, Harmed = prosecutor,
                    HarmedSaw = true, HarmedSawFace = true, Day = Day, Place = place, Look = accused.Look,
                    Value = Math.Max(25, fine), Witnesses = new[] { wit },
                };
                conspiracy.Knew.Add(wit); conspiracy.Told.Add(place); conspiracy.Named.Add(place);
                _wrongs.Add(conspiracy); provenWrongs.Add(conspiracy);
                paperNote = "The secret pact ledger exposes an unregistered underhand fellowship.";
            }
        }

        if (provenWrongs.Count == 0 && !paperForgeryExposed && !sealMismatchExposed)
        {
            foreach (var c in charges.Where(c => c.Harmed != prosecutor))
            {
                c.Named.Remove(place);
                c.Told.Remove(place);
                (c.Hushed ??= new()).Add(place);
            }
            accused.Verdict = $"Acquitted at {s.Name}.";
            return new(true, false, 0, 0, $"{s.Name} hears the witnesses and examines {(evidence != null ? "the paper" : "what is known")}: nothing is proven against them, and they are acquitted.");
        }

        // Convicted! Ensure forgery/seal fraud creates a concrete Wrong if not already in provenWrongs.
        if ((paperForgeryExposed || sealMismatchExposed) && provenWrongs.Count == 0)
        {
            long fraudValue = evidence!.WritKind != WritKind.None ? WritWorth(evidence, s)
                : evidence.Releases == CoinSlip ? evidence.Count
                : evidence.Releases >= 0 && evidence.Releases < Callings.Wares ? (long)Math.Ceiling(evidence.Count * s.Market.Price[evidence.Releases])
                : Permit;
            int witness = s.Leader >= 0 && Souls[s.Leader].Alive ? s.Leader : GuardOf(place) is >= 0 and var gd ? gd : s.Families.SelectMany(f => Families[f].Members).First(id => Souls[id].Alive);
            var fraud = new Wrong
            {
                Kind = CrimeKind.Theft, By = accused,
                Victim = evidence.Hand >= 0 && evidence.Hand < _settlers.Count ? -1 : witness,
                Family = evidence.Hand >= 0 && evidence.Hand < _settlers.Count ? -1 : Souls[witness].Family,
                Harmed = evidence.Hand >= 0 && evidence.Hand < _settlers.Count ? _settlers[evidence.Hand] : prosecutor,
                HarmedSaw = true, HarmedSawFace = true,
                Day = Day, Place = place, Look = accused.Look, Value = Math.Max(50, fraudValue),
                Witnesses = new[] { witness }
            };
            fraud.Knew.Add(witness); fraud.Told.Add(place); fraud.Named.Add(place);
            _wrongs.Add(fraud);
            provenWrongs.Add(fraud);
        }

        foreach (var c in provenWrongs) { c.Told.Add(place); c.Named.Add(place); }
        long totalFine = provenWrongs.Sum(c => c.Fine);
        long paid = Math.Min(totalFine, accused.Coins);

        if (paid >= totalFine)
        {
            accused.Pay(-paid);
            s.Treasury += Settle(provenWrongs, paid);
            _wrongs.RemoveAll(c => c.Settled);
        }
        else if (paid > 0)
        {
            // Partial immediate restitution goes to victims first, then village chest; unpaid remainder stays named on record.
            accused.Pay(-paid);
            long rem = paid;
            foreach (var c in provenWrongs)
            {
                if (!c.Forgiven && (c.Harmed != null || c.Family >= 0 && !Families[c.Family].Gone))
                {
                    long back = Math.Min(rem, c.Value);
                    if (c.Harmed is { } h) h.Pay(back);
                    else Families[c.Family].Coins += back;
                    rem -= back;
                    c.Forgiven = back >= c.Value;
                }
            }
            s.Treasury += rem;
        }

        prosecutor.Touch();
        accused.Touch();
        accused.Verdict = $"Convicted at {s.Name} ({totalFine:N0} fine).";
        Tell("crime", $"{s.Name} convicts an accused wrongdoer at a public hearing ({totalFine:N0} coins fined).");
        string reason = paperNote.Length > 0 ? paperNote + " " : "Witnesses and proof stand against them. ";
        return new(true, true, paid, totalFine, $"{s.Name} convicts them! {reason}Fine of {totalFine:N0} coins imposed ({paid:N0} paid at once).");
    }
}
