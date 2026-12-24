namespace LivingWorld.Sim;

public sealed partial class World
{
    /// <summary>Hours on foot from the camp. The town hears of a march when it sets out.</summary>
    static int March(Site s) => (int)Math.Ceiling(TownPlan.Length(Map.MarchRoute(s)) / Map.WarbandMetresPerHour);
    static string NameOf(Site s) => s switch { Site.EastBridge => "the east bridge", Site.NorthBridge => "the north bridge", Site.Farms => "the farms", _ => "the town" };

    const int TrollFloor = 120, TrollCeiling = 700;
    const double TrollPower = 1.8, GuardPower = 1.3, MilitiaPower = 0.6;

    public bool Held(Site bridge)
    {
        foreach (var b in Bands) if (b.State == BandState.Holding && b.Target == bridge) return true;
        return false;
    }

    void SettleTrolls(int count)
    {
        for (int i = 0; i < count; i++)
        {
            var t = NewPerson(Side.Trolls, 5 + _rng.Next(50));
            t.Job = i % 3 == 0 ? Job.Warrior : Job.Forager;
            t.Place = Place.Camp;
        }
        Camp.Food = count * 15; Camp.Coins = count * 100;
    }

    void StepTrolls()
    {
        if (Hour % 6 == 0) Direct();
        foreach (var b in Bands.ToArray()) StepBand(b);
    }

    // ---- the director: score every option, take the best ----

    void Direct()
    {
        int foragers = 0, home = 0, total = 0;
        foreach (var p in People)
        {
            if (!p.Alive || p.Side != Side.Trolls) continue;
            total++;
            if (p.Job == Job.Forager) foragers++;
            else if (p.Place == Place.Camp && p.Health > 60) home++;
        }
        if (total == 0) return;
        double foodDays = Camp.Food / total;
        double hunger = Math.Clamp(1 - foodDays / 15, 0, 1);
        double rested = Math.Clamp((Day - Camp.LastStrikeDay) / 14.0, 0, 1);
        double siegeReady = Math.Clamp((Day - Camp.LastSiegeDay - 40) / 30.0, 0, 1);    // an army takes a season to gather again
        double townPower = TownPowerSeen();
        bool open = Bands.All(b => b.Goal == BandGoal.HoldBridge);     // one big strike at a time

        double forage = 0.25 + 0.4 * hunger;
        double build = Camp.Tier < 3 && total > 200 * Camp.Tier ? 0.45 : 0;
        double muster = 0.7 * Math.Clamp(1 - (double)(total - foragers) / Math.Max(1, total * 0.55), 0, 1);
        double east = BridgeScore(Site.EastBridge, home, rested);
        double north = BridgeScore(Site.NorthBridge, home, rested) + 0.05;   // tolls are richer here
        double raid = open && home >= 50 ? (0.2 + 0.6 * hunger) * rested - Camp.Caution[(int)Site.Farms] : 0;
        double siege = open && home >= 110 && home * TrollPower > townPower ? 0.85 * siegeReady - Camp.Caution[(int)Site.Town] : 0;

        double best = Math.Max(Math.Max(Math.Max(forage, build), Math.Max(muster, east)), Math.Max(Math.Max(north, raid), siege));
        // Strikes set out so that they land in the early evening, when most people are awake and at home.
        if (best == siege && siege > 0) { Camp.Plan = "siege"; if (LandsInEvening(Site.Town)) SendBand(BandGoal.Siege, Site.Town, home); }
        else if (best == raid && raid > 0) { Camp.Plan = "raid"; if (LandsInEvening(Site.Farms)) SendBand(BandGoal.RaidFarms, Site.Farms, Math.Min(home, 160)); }
        else if (best == north) { Camp.Plan = "bridge"; SendBand(BandGoal.HoldBridge, Site.NorthBridge, Math.Min(home, 60)); }
        else if (best == east) { Camp.Plan = "bridge"; SendBand(BandGoal.HoldBridge, Site.EastBridge, Math.Min(home, 45)); }
        else if (best == build) { Camp.Plan = "build"; Camp.BuildWork += foragers / 4.0; if (Camp.BuildWork > 4000 * Camp.Tier) { Camp.BuildWork = 0; Camp.Tier++; Log("trolls", $"The troll camp grows to tier {Camp.Tier}."); } }
        else if (best == muster) { Camp.Plan = "muster"; Retrain(Job.Forager, Job.Warrior, Math.Max(1, total / 100)); }
        else { Camp.Plan = "forage"; if (hunger > 0.5 && foragers < total * 0.6) Retrain(Job.Warrior, Job.Forager, Math.Max(1, total / 80)); }
    }

    /// <summary>A band forms up for this long in sight of the place it has come to strike: the place has that long to turn out.</summary>
    public const int FormsUpHours = 2;

    /// <summary>
    /// Whether a band that set out now would strike between three in the afternoon and nine at night. It marches the
    /// first hour of its road in the hour it sets out, so it comes in sight an hour sooner than the road is long.
    /// </summary>
    bool LandsInEvening(Site s) => (Hour + March(s) - 1 + FormsUpHours) % 24 is >= 15 and <= 21;

    double BridgeScore(Site s, int home, double rested) =>
        home < 40 || Bands.Any(b => b.Target == s) || Bands.Count > 1 ? 0 : 0.35 + 0.35 * rested - Camp.Caution[(int)s];

    double TownPowerSeen()
    {
        int guards = 0;
        foreach (var p in People) if (p.Alive && p.Side == Side.Town && p.Job == Job.Guard && p.Health > 50) guards++;
        double real = Math.Max(guards * GuardPower + 80, Camp.TownPowerFelt * 0.95) * WallBonus;
        return real * Camp.ScoutError;
    }
    double WallBonus => 1 + 0.1 * WallTier;

    void Retrain(Job from, Job to, int count)
    {
        foreach (var p in People)
            if (count > 0 && p.Alive && p.Side == Side.Trolls && p.Job == from && p.Place == Place.Camp && p.IsAdult(Day)) { p.Job = to; count--; }
    }

    void SendBand(BandGoal goal, Site target, int size)
    {
        var band = new Warband { Goal = goal, Target = target, State = BandState.Marching, HoursLeft = March(target) };
        foreach (var p in People)
        {
            if (band.Members.Count >= size) break;
            if (p.Alive && p.Side == Side.Trolls && p.Job == Job.Warrior && p.Place == Place.Camp && p.Health > 60) { p.Place = Place.Warband; band.Members.Add(p.Id); }
        }
        if (band.Members.Count == 0) return;
        Bands.Add(band);
        Camp.LastStrikeDay = Day;
        if (goal == BandGoal.Siege) Camp.LastSiegeDay = Day;
        Log("march", $"Drums in the hills: about {(band.Members.Count + 5) / 10 * 10} trolls set out for {NameOf(target)}, {band.HoursLeft} hours away.");
    }

    void StepBand(Warband b)
    {
        if (b.State == BandState.Holding)
        {
            if (Hour == 0) b.HeldDays++;
            if (b.HeldDays > 9) { Camp.Caution[(int)b.Target] = 0.45; GoHome(b, "grow bored and leave"); }   // traders have learned to stay away
            return;
        }
        if (--b.HoursLeft > 0) return;
        if (b.State == BandState.Returning)
        {
            foreach (int id in b.Members) People[id].Place = Place.Camp;
            Camp.Food += b.Loot;
            Bands.Remove(b);
            return;
        }
        if (b.Goal == BandGoal.HoldBridge) { b.State = BandState.Holding; Log("bridge", $"{b.Members.Count} trolls take {NameOf(b.Target)} and start asking for tolls."); return; }
        if (b.State == BandState.Marching)
        {
            // They do not charge off the march. They come up in sight of the place and stand in line before it, and
            // it has until they move to turn out. How many came is settled now: whoever joins the defence only helps.
            b.State = BandState.Forming; b.HoursLeft = FormsUpHours;
            Log("march", $"{b.Members.Count} trolls come in sight of {NameOf(b.Target)} and form up. The bell rings: everyone who can is called to arms.");
            return;
        }
        bool siege = b.Goal == BandGoal.Siege;
        var defenders = Defenders(siege ? 1.0 : 0.6, siege ? 0.05 : 0.03);
        if (siege) Camp.TownPowerFelt = defenders.Sum(p => p.Job == Job.Guard ? GuardPower : MilitiaPower);
        int before = b.Members.Count;
        bool won = Fight(b, b.Target, defenders, siege ? WallBonus : 1);
        if (won) Plunder(b, siege);
        else Camp.Caution[(int)b.Target] = 0.6;
        Log(siege ? "siege" : "raid", $"{before} trolls attack {NameOf(b.Target)}. {defenders.Count} defend. {(won ? "The trolls break through." : "They are driven off.")} {before - b.Members.Count} trolls fall.");
        GoHome(b, null);
    }

    void GoHome(Warband b, string? why)
    {
        b.State = BandState.Returning; b.HoursLeft = March(b.Target);
        if (why != null) Log("bridge", $"The trolls at {NameOf(b.Target)} {why}.");
        if (b.Members.Count == 0) Bands.Remove(b);
    }

    /// <summary>Guards, plus neighbours who hate the trolls enough, or are brave enough, to turn out.</summary>
    List<Person> Defenders(double guardShare, double militiaShare)
    {
        var list = new List<Person>();
        foreach (var p in People)
        {
            if (!p.Alive || p.Side != Side.Town || !p.IsAdult(Day) || p.AgeYears(Day) > 55 || p.Sick || p.Health < 60 || p.JailDays > 0 || p.TripDays > 0) continue;
            double chance = p.Job == Job.Guard ? guardShare : militiaShare * (1 - FeelingAbout(p, Memory.Trolls) / 50.0);
            if (_rng.Chance(chance)) list.Add(p);
        }
        return list;
    }

    /// <summary>Rounds of fighting until one side has lost a third of its people. Returns true if the trolls win.</summary>
    bool Fight(Warband band, Site site, List<Person> town, double townBonus)
    {
        var trolls = band.Members.Select(id => People[id]).ToList();
        var everyone = town.Concat(trolls).ToList();
        var townIds = town.Select(p => p.Id).ToList(); var trollIds = band.Members.ToList();
        double luck = 0.75 + 0.5 * _rng.Unit();     // weather, ground and nerve, for the whole fight
        int trollBreak = trolls.Count * 2 / 3, townBreak = town.Count * 2 / 3;
        for (int round = 0; round < 40 && trolls.Count > trollBreak && town.Count > townBreak; round++)
        {
            double a = trolls.Count * TrollPower * luck * (0.8 + 0.4 * _rng.Unit());
            double d = town.Sum(p => p.Job == Job.Guard ? GuardPower : MilitiaPower) * townBonus * (0.8 + 0.4 * _rng.Unit());
            Strike(town, Round(a * 0.06));
            Strike(trolls, Round(d * 0.045));     // trolls are harder to bring down
        }
        band.Members.RemoveAll(id => !People[id].Alive);
        bool trollsWon = trolls.Count > trollBreak;
        Battles.Add(new Battle(Day, Hour, site, trollIds, townIds, everyone.Where(p => !p.Alive).Select(p => p.Id).ToList(), trollsWon));
        return trollsWon;
    }

    void Strike(List<Person> side, int hits)
    {
        for (; hits > 0 && side.Count > 0; hits--)
        {
            int i = _rng.Next(side.Count);
            var p = side[i];
            side.RemoveAt(i);
            if (_rng.Chance(0.35)) { Today.Killed++; Die(p, "is killed in the fighting"); }
            else { p.Health = 30; Note(p, "is wounded in the fighting"); }
            if (p.Side == Side.Town && p.Household >= 0)
                foreach (int id in Households[p.Household].Members) Remember(People[id], Memory.Trolls, -40, MemoryKind.TrollHarm);
        }
    }

    void Plunder(Warband b, bool siege)
    {
        int carry = b.Members.Count * 40;
        foreach (var p in _stalls[(int)Good.Grain])
        {
            if (carry <= 0) break;
            if (!_rng.Chance(0.3)) continue;
            int n = Math.Min(carry, p.Stock); p.Stock -= n; carry -= n; b.Loot += n;
            Remember(p, Memory.Trolls, -20, MemoryKind.TrollHarm);
        }
        if (!siege) { _farmsBurntDays = 10; return; }
        DamageHouses(b.Members.Count / 3);
        for (int i = 0; i < b.Members.Count * 2; i++)
        {
            var h = Households[_rng.Next(Households.Count)];
            long take = h.Coins / 4; h.Coins -= take; Camp.Coins += take;
        }
    }

    // ---- the town's answer ----

    /// <summary>Each morning the town decides whether it can clear a held bridge. Clearing it is a paid job.</summary>
    void TownCouncil()
    {
        foreach (var b in Bands.ToArray())
        {
            if (b.State != BandState.Holding || b.HeldDays < 1) continue;
            long bounty = 300L * b.Members.Count;
            if (Treasury < bounty * 2) continue;
            var party = Defenders(0.3, 0.012);      // most guards stay on the walls
            double power = party.Sum(p => p.Job == Job.Guard ? GuardPower : MilitiaPower);
            if (power < b.Members.Count * TrollPower * 1.1) continue;
            int before = b.Members.Count, sent = party.Count;
            bool lost = Fight(b, b.Target, party, 1);
            Log("bridge", $"The town pays {sent} guards and mercenaries to clear {NameOf(b.Target)}. {(lost ? "They are beaten back." : "The bridge is open again.")} {before - b.Members.Count} trolls fall.");
            if (lost) continue;
            foreach (var p in party)
            {
                long share = bounty / party.Count;
                Treasury -= share; Households[p.Household].Coins += share; p.EarnedToday += share;
            }
            Camp.Caution[(int)b.Target] = 0.5;
            GoHome(b, null);
        }
    }

    void TrollsEndDay()
    {
        int total = 0, foragers = 0;
        foreach (var p in People)
        {
            if (!p.Alive || p.Side != Side.Trolls) continue;
            total++;
            if (p.Job == Job.Forager && p.Place == Place.Camp) foragers++;
        }
        // The hills feed only so many: each extra forager finds a little less.
        Camp.Food += foragers * 2.6 / (1 + foragers / 900.0) * (Season == 3 ? 0.7 : 1);
        Camp.Food -= total;
        Camp.TownPowerFelt *= 0.99;                  // old defeats are slowly forgotten
        // One scouting report stands for ten days. A fresh guess each time would mean attacking on the luckiest of them.
        if (Day % 10 == 0) Camp.ScoutError = 0.8 + 0.4 * _rng.Unit();
        bool starving = Camp.Food < 0;
        if (starving) Camp.Food = 0;
        for (int i = 0; i < 4; i++) Camp.Caution[i] = Math.Max(0, Camp.Caution[i] - 0.02);

        double births = starving || Camp.Food < total * 5 || total >= TrollCeiling ? 0 : 0.005 * (1 + 0.3 * Camp.Tier);
        for (int i = 0, n = People.Count; i < n; i++)
        {
            var p = People[i];
            if (!p.Alive || p.Side != Side.Trolls) continue;
            if (p.Health < 100) p.Health = Math.Min(100, p.Health + 5);
            if (_rng.Chance((p.AgeYears(Day) > 60 ? 0.15 : 0.01) / DaysPerYear) || (starving && _rng.Chance(0.02)))
            {
                foreach (var b in Bands) b.Members.Remove(p.Id);
                Die(p, "dies in the hills"); continue;
            }
            if (_rng.Chance(births)) { var c = NewPerson(Side.Trolls, 14); c.Job = Job.Forager; c.Place = Place.Camp; }
        }
        // A beaten clan is never wiped out: kin drift in from further off.
        for (int i = total; i < TrollFloor && i < total + 2; i++) { var c = NewPerson(Side.Trolls, 20); c.Job = Job.Forager; c.Place = Place.Camp; }
        Bands.RemoveAll(b => b.Members.Count == 0);

        SpendTrollCoins();
    }

    /// <summary>Tolls and loot flow back: trolls buy grain when they are short, and fine cloth when they are not.</summary>
    void SpendTrollCoins()
    {
        if (Camp.Coins < 1000) return;
        long budget = Math.Max(1000, Camp.Coins / 20);
        int clan = People.Count(p => p.Alive && p.Side == Side.Trolls);
        var good = Camp.Food < clan * 20 ? Good.Grain : Good.Cloth;
        var stalls = _stalls[(int)good];
        for (int i = 0; i < 40 && budget > 0 && stalls.Count > 0; i++)
        {
            var s = stalls[_rng.Next(stalls.Count)];
            if (!s.Alive || s.Sells != good || FeelingAbout(s, Memory.Trolls) < -20) continue;
            int n = (int)Math.Min(s.Stock, budget / Math.Max(1, s.Price));
            if (n <= 0) continue;
            long cost = (long)n * s.Price;
            s.Stock -= n; s.SoldToday += n; Camp.Coins -= cost; budget -= cost;
            if (good == Good.Grain) Camp.Food += n;
            Households[s.Household].Coins += cost; s.EarnedToday += cost;
        }
    }
}
