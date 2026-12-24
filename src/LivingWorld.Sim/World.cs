namespace LivingWorld.Sim;

public sealed class WorldOptions
{
    public ulong Seed = 1;
    public int People = 10_000;
    public int Trolls = 300;
}

/// <summary>
/// One town, its farms, two bridges and a troll clan, stepped one hour at a time.
/// Has no dependency on a game engine, a clock or a network.
/// </summary>
public sealed partial class World
{
    public const int DaysPerYear = 120;
    public const int Goods = 6;

    public readonly List<Person> People = new();
    public readonly List<Household> Households = new();
    public readonly List<House> Houses = new();
    public readonly List<Warband> Bands = new();
    public readonly List<WorldEvent> Events = new();
    public readonly List<Battle> Battles = new();
    public readonly List<DayStats> History = new();
    public readonly TrollCamp Camp = new();

    public long Treasury;
    public long OutsideCoins;           // the rest of the world's purse, reached over the north bridge
    public int Day, Hour;
    public DayStats Today = new();

    readonly long _outsideStart;
    readonly long _coinsAtStart;
    readonly bool _trollsEnabled;
    Rng _rng;

    public Action<Person, string>? Watcher;   // called with what a person just did, for following someone
    void Note(Person p, string what) => Watcher?.Invoke(p, what);
    void Log(string kind, string text) => Events.Add(new WorldEvent(Day, Hour, kind, text));

    public World(WorldOptions? options = null)
    {
        var o = options ?? new WorldOptions();
        _rng = new Rng(o.Seed);
        _trollsEnabled = o.Trolls > 0;
        Treasury = 150L * o.People;
        OutsideCoins = _outsideStart = 6000L * o.People;
        SettleTown(o.People);
        SettleTrolls(o.Trolls);
        _coinsAtStart = CountCoins();
        BeginDay();
    }

    /// <summary>Coins are only ever moved, never made or lost. This must equal <see cref="CoinsAtStart"/> forever.</summary>
    public long CountCoins() => Treasury + OutsideCoins + Camp.Coins + Households.Sum(h => h.Coins) + Settlers.Sum(s => s.Coins) + HeldCoins + TillCoins;
    public long CoinsAtStart => _coinsAtStart;

    public void RunDays(int days) { for (int i = 0; i < days * 24; i++) StepHour(); }

    public void StepHour()
    {
        if (Hour == 5) OpenMarket();
        if (Hour == 8) MorningRounds();
        for (int i = 0, n = People.Count; i < n; i++)
        {
            var p = People[(i + _order) % n];   // a different person goes first each day
            if (!p.Alive) continue;
            p.LastPlace = p.Place;
            if (p.Side == Side.Town) Live(p);
        }
        if (_trollsEnabled) StepTrolls();
        if (++Hour == 24)
        {
            EndDay();
            Hour = 0; Day++;
            BeginDay();
        }
        StepContracts();
    }

    int _order;
    void BeginDay()
    {
        Today = new DayStats { Day = Day };
        _order = _rng.Next(Math.Max(1, People.Count));
    }

    /// <summary>One hour of one townsperson's life.</summary>
    void Live(Person p)
    {
        if (p.JailDays > 0) { p.Place = Place.Jail; return; }
        if (p.TripDays > 0) { p.Place = Place.Road; return; }
        bool adult = p.IsAdult(Day);
        if (Hour < 6 || Hour >= 22) { p.Place = Place.Home; return; }
        if (Hour == 6) { p.HoursWorked = 0; if (adult) PlanWork(p); return; }

        if (Hour >= 7 && Hour <= 16)
        {
            if (p.ShopDay == Day && p.Shop >= 0) { p.Place = Place.Work; return; }
            if (adult && Hour == ShoppingHour(p) && IsShopper(p)) { p.Place = Place.Market; Shop(p); return; }
            if (!adult || p.Sick || !_canWork(p)) { p.Place = Place.Home; if (adult && !p.Sick) LookForErrand(p); return; }
            p.Place = Place.Work;
            p.HoursWorked++;
            if (Hour == 16) FinishWork(p);
            return;
        }
        if (Hour == 18) { p.Place = Place.Home; if (IsShopper(p)) Eat(Households[p.Household], p); return; }
        if (Hour == 19 && adult && !p.Sick) { Evening(p); return; }
        if (Hour == 21) p.Place = Place.Home;
    }

    int ShoppingHour(Person p) => 9 + p.Household % 7;

    /// <summary>The first adult at home does the household's shopping and serves its meals.</summary>
    bool IsShopper(Person p)
    {
        foreach (int id in Households[p.Household].Members)
        {
            var m = People[id];
            if (m.JailDays == 0 && m.TripDays == 0 && m.IsAdult(Day)) return id == p.Id;
        }
        return false;
    }

    void Evening(Person p)
    {
        var home = Households[p.Household];
        double richness = Math.Min(1, home.Coins / 45000.0);
        if (home.Coins > 2000 && _rng.Chance(0.05 + 0.6 * richness) && VisitInn(p, home)) return;
        if (p.Spouse < 0) Meet(p, _rng.Next(People.Count));
    }

    void EndDay()
    {
        HouseholdsEndDay();
        FillGranary();
        TownEndDay();
        Careers();
        PremisesEndDay();
        if (_trollsEnabled) TrollsEndDay();
        RecordDay();
    }

    void RecordDay()
    {
        var t = Today;
        var coins = new List<long>();
        foreach (var h in Households)
        {
            if (h.Members.Count == 0) continue;
            coins.Add(h.Coins);
            t.TownCoins += h.Coins;
            if (h.House < 0) t.Homeless += h.Members.Count;
        }
        coins.Sort();
        t.MedianCoins = coins.Count == 0 ? 0 : coins[coins.Count / 2];
        foreach (var p in People)
        {
            if (!p.Alive) continue;
            t.Jobs[(int)p.Job]++;
            if (p.Side == Side.Trolls) { t.Trolls++; if (p.Job == Job.Warrior) t.Warriors++; continue; }
            t.Population++;
            if (p.HungryDays > 0) t.Hungry++;
        }
        for (int g = 0; g < Goods; g++) t.Prices[g] = AveragePrice[g];
        t.Treasury = Treasury;
        t.TrollCoins = Camp.Coins;
        t.CampFoodDays = Camp.Food / Math.Max(1, t.Trolls);
        t.BridgesHeld = Bands.Count(b => b.State == BandState.Holding && b.Goal == BandGoal.HoldBridge);
        t.HousesFinished = Houses.Count(h => h.Stage == House.Finished);
        t.HousesBeingBuilt = Houses.Count - t.HousesFinished;
        History.Add(t);
    }

    // ---- memory ----

    void Remember(Person p, int who, int feeling, MemoryKind kind)
    {
        int slot = 0, weakest = int.MaxValue;
        for (int i = 0; i < p.Memories.Length; i++)
        {
            ref var m = ref p.Memories[i];
            if (m.Kind == kind && m.Who == who)
            {
                m.Feeling = Math.Clamp(m.Feeling + feeling, -100, 100);
                m.Day = Day;
                return;
            }
            int strength = m.Kind == MemoryKind.None ? -1 : Math.Abs(m.Feeling) * 4 - (Day - m.Day);
            if (strength < weakest) { weakest = strength; slot = i; }
        }
        p.Memories[slot] = new Memory { Who = who, Feeling = feeling, Kind = kind, Day = Day };
    }

    /// <summary>Feelings fade over a year unless something renews them.</summary>
    public int FeelingAbout(Person p, int who)
    {
        int sum = 0;
        foreach (var m in p.Memories)
            if (m.Kind != MemoryKind.None && m.Who == who) sum += m.Feeling * Math.Max(0, DaysPerYear - (Day - m.Day)) / DaysPerYear;
        return sum;
    }

    /// <summary>A number that changes if anything important differs, used to check that runs repeat exactly.</summary>
    public ulong Fingerprint()
    {
        ulong h = _rng.State;
        void Mix(long v) => h = (h ^ (ulong)v) * 1099511628211UL;
        foreach (var p in People) { Mix(p.Alive ? 1 : 0); Mix(p.Stock); Mix(p.Price); Mix((long)p.Job); Mix(p.Health); }
        foreach (var x in Households) { Mix(x.Coins); Mix(x.Bread); }
        Mix(Treasury); Mix(Camp.Coins);
        return h;
    }
}
