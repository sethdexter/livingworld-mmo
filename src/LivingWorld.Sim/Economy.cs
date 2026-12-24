namespace LivingWorld.Sim;

public sealed partial class World
{
    // Starting prices in coins, and what the outside world pays in normal times.
    static readonly int[] BasePrice = { 100, 135, 125, 200, 550, 800 };
    public readonly double[] AveragePrice = BasePrice.Select(x => (double)x).ToArray();
    public readonly double[] JobIncome = new double[13];
    readonly int[] _unmet = new int[Goods];
    readonly List<Person>[] _stalls = Enumerable.Range(0, Goods).Select(_ => new List<Person>()).ToArray();
    readonly long[] _sales = new long[Goods], _units = new long[Goods];
    readonly List<Person> _healers = new(), _inns = new();
    int _healerSlots, _innSlots;
    double _farmCrowding = 1;
    public int Granary;                 // the town's own grain, bought cheap and kept for winter
    int _farmsBurntDays;

    static readonly Dictionary<Job, Good> Makes = new()
    {
        [Job.Farmer] = Good.Grain, [Job.Baker] = Good.Bread, [Job.Woodcutter] = Good.Wood,
        [Job.Miner] = Good.Ore, [Job.Smith] = Good.Tool, [Job.Carter] = Good.Cloth,
    };
    static readonly Job[] OpenJobs = { Job.Farmer, Job.Baker, Job.Woodcutter, Job.Miner, Job.Smith, Job.Carter, Job.Builder, Job.Healer, Job.Innkeeper };

    public int Season => Day % DaysPerYear / 30;   // 0 spring, 1 summer, 2 autumn, 3 winter
    double HarvestFactor => Season switch { 0 => 0.95, 1 => 1.15, 2 => 1.35, _ => 0.65 };

    const int FarmerYield = 6, BakerYield = 42, WoodYield = 6, MinerYield = 3, SmithYield = 2;

    static int StockLimit(Job j) => j switch
    {
        Job.Farmer => 160,        // a barn: enough to carry the autumn harvest into winter
        Job.Baker => 70, Job.Woodcutter => 40, Job.Miner => 20, Job.Smith => 8, _ => 0
    };

    /// <summary>Before dawn: who has something to sell today, and where.</summary>
    void OpenMarket()
    {
        for (int g = 0; g < Goods; g++)
        {
            _stalls[g].Clear();
            _unmet[g] = 0; _sales[g] = 0; _units[g] = 0;
        }
        _healers.Clear(); _inns.Clear();
        int farmers = 0;
        foreach (var p in People)
        {
            if (!p.Alive || p.Side != Side.Town) continue;
            p.EarnedToday = 0; p.SoldToday = 0; p.MorningStock = p.Stock;
            if (p.JailDays > 0) continue;
            if (Makes.ContainsKey(p.Job)) _stalls[(int)p.Sells].Add(p);
            if (p.Job == Job.Farmer) farmers++;
            if (p.Sick) continue;
            if (p.Job == Job.Healer) _healers.Add(p);
            if (p.Job == Job.Innkeeper) _inns.Add(p);
        }
        _healerSlots = _healers.Count * Workrooms.PatientsAtHome;
        ListPremises();
        ManShops();
        _innSlots = _inns.Count * 30;
        // The town has good land for about a third of its people. Beyond that, farms get thinner.
        double land = 0.34 * _startPeople;
        _farmCrowding = farmers <= land ? 1 : land / farmers;
        if (_farmsBurntDays > 0) _farmsBurntDays--;
    }

    /// <summary>
    /// Buy from a stall. There is no central market: the buyer tries a seller they remember fondly,
    /// then a few stalls they happen to pass, and takes the cheapest.
    /// </summary>
    int Buy(Person buyer, Household purse, Good g, int want, int maxPrice = int.MaxValue)
    {
        int got = 0;
        var stalls = _stalls[(int)g];
        for (int round = 0; round < 5 && got < want && (stalls.Count > 0 || _shops.Count > 0); round++)
        {
            Person? best = null;
            if (round == 0)
                foreach (var m in buyer.Memories)
                    if (m.Kind == MemoryKind.GoodTrade && People[m.Who] is { Alive: true } s && s.Sells == g && s.Stock > 0 && Makes.ContainsKey(s.Job)
                        && s.JailDays == 0 && (best == null || s.Price < best.Price)) best = s;
            for (int i = 0; i < 6 && stalls.Count > 0; i++)
            {
                var s = stalls[_rng.Next(stalls.Count)];
                // A friend's stall wins unless another is clearly cheaper.
                if (s.Alive && s.Stock > 0 && s.Sells == g && s.Id != buyer.Id && FeelingAbout(s, buyer.Id) > -40
                    && (best == null || s.Price < best.Price * 0.95)) best = s;
            }
            if (_shops.Count > 0 && BetterShop(buyer, g, maxPrice, best) is { } shop) { int over = BuyAt(shop, buyer, purse, g, want - got); if (over == 0) break; got += over; continue; }
            if (best == null || best.Price > maxPrice) continue;
            int n = (int)Math.Min(Math.Min(want - got, best.Stock), purse.Coins / best.Price);
            if (n <= 0) break;
            long cost = (long)n * best.Price;
            purse.Coins -= cost;
            PayWithTax(best, cost);
            best.Stock -= n; best.SoldToday += n; got += n;
            _sales[(int)g] += cost; _units[(int)g] += n;
            Today.Trades++;
            if (_rng.Chance(0.1)) Remember(buyer, best.Id, 8, MemoryKind.GoodTrade);
        }
        if (g == Good.Grain && got < want && Granary > 0)
        {
            // The town granary sells its winter store at a fixed, dearer price.
            int price = BasePrice[0] * 3 / 2;
            int n = (int)Math.Min(Math.Min(want - got, Granary), price <= maxPrice ? purse.Coins / price : 0);
            Granary -= n; purse.Coins -= (long)n * price; Treasury += (long)n * price; got += n;
        }
        if (got < want) { _unmet[(int)g] += want - got; Today.Unmet += want - got; }
        return got;
    }

    void PayWithTax(Person seller, long amount)
    {
        long tax = amount / 16;
        Treasury += tax;
        Households[seller.Household].Coins += amount - tax;
        seller.EarnedToday += amount - tax;
    }

    bool _canWork(Person p) => p.Job switch
    {
        Job.None or Job.Carter => false,
        Job.Miner => !Held(Site.EastBridge) && p.Stock < StockLimit(p.Job),
        Job.Baker or Job.Smith => p.Inputs > 0 && p.Stock < StockLimit(p.Job),
        Job.Woodcutter => !Held(Site.NorthBridge) && p.Stock < StockLimit(p.Job),
        Job.Farmer => p.Stock < StockLimit(p.Job),
        _ => true
    };

    /// <summary>Morning: set today's price from how yesterday went, and get what the day's work needs.</summary>
    void PlanWork(Person p)
    {
        if (p.Sick || p.Job == Job.None) return;
        var purse = Households[p.Household];
        if (p.Job == Job.Builder) p.BuildSite = _sites.Count > 0 ? _sites[_rng.Next(_sites.Count)].Id : -1;
        if (p.Job == Job.Carter) { PlanTrip(p, purse); return; }
        if (p.Job == Job.Baker && p.Stock < StockLimit(p.Job))
        {
            int want = Math.Max(0, BakerYield - p.Inputs);
            if (want > 0) BuyInputs(p, purse, Good.Grain, want, (int)(p.Price * 0.95));
        }
        else if (p.Job == Job.Smith && p.Stock < StockLimit(p.Job) && p.Inputs < SmithYield)
            BuyInputs(p, purse, Good.Ore, SmithYield * 2 - p.Inputs, (int)(p.Price * 0.8));
        FindRoom(p, purse);

        if (p.ToolDays <= 0 && p.Job is (Job.Farmer or Job.Woodcutter or Job.Miner or Job.Builder)
            && purse.Coins > 2 * AveragePrice[(int)Good.Tool] && Buy(p, purse, Good.Tool, 1) == 1)
        {
            p.ToolDays = 60;
            Note(p, "buys a new tool");
        }
    }

    void BuyInputs(Person p, Household purse, Good g, int want, int maxPrice)
    {
        long before = purse.Coins;
        int n = Buy(p, purse, g, want, maxPrice);
        p.Inputs += n;
        p.EarnedToday -= before - purse.Coins;
        if (n > 0) Note(p, $"buys {n} {g.ToString().ToLower()} for the day's work");
    }

    void FinishWork(Person p)
    {
        double effort = p.HoursWorked / 10.0 * p.Skill * (p.Health > 50 ? 1 : 0.6);
        if (p.Job is Job.Farmer or Job.Woodcutter or Job.Miner or Job.Builder)
        {
            effort *= p.ToolDays > 0 ? 1 : 0.65;
            if (p.ToolDays > 0) p.ToolDays--;
        }
        effort *= RoomEffort(p);
        int made = 0;
        switch (p.Job)
        {
            case Job.Farmer: made = Round(FarmerYield * effort * HarvestFactor * _farmCrowding * (_farmsBurntDays > 0 ? 0.8 : 1)); break;
            case Job.Woodcutter: made = Round(WoodYield * effort); break;
            case Job.Miner: made = Round(MinerYield * effort); break;
            case Job.Baker: made = Math.Min(p.Inputs, Round(BakerYield * effort)); p.Inputs -= made; break;
            case Job.Smith: made = Math.Min(p.Inputs, Round(SmithYield * effort)); p.Inputs -= made; break;
            case Job.Builder: Build(p, effort); break;
        }
        p.Stock += made;
        p.Skill = Math.Min(1.3, p.Skill + 0.002);
        if (made > 0) Note(p, $"makes {made} {p.Sells.ToString().ToLower()}, has {p.Stock} to sell at {p.Price}");
    }

    int Round(double x) { int n = (int)x; return _rng.Chance(x - n) ? n + 1 : n; }

    void Reprice(Person p)
    {
        if (!Makes.ContainsKey(p.Job)) return;
        int limit = Math.Max(1, StockLimit(p.Job));
        double step = p.SoldToday > 0 && p.SoldToday >= p.MorningStock * 0.9 ? 1.05
            : p.Stock > limit * 0.7 ? 0.95
            : p.SoldToday == 0 && p.MorningStock > 0 ? 0.97 : 1;
        double floor = p.Job switch
        {
            Job.Baker => AveragePrice[(int)Good.Grain] * 1.12,
            Job.Smith => AveragePrice[(int)Good.Ore] * 1.3,
            Job.Farmer => BasePrice[(int)Good.Grain] * 0.6,    // would sooner keep it in the barn
            _ => BasePrice[(int)p.Sells] * 0.35
        };
        double next = p.Price * step;
        p.Price = (int)Math.Max(Math.Max(2, floor), step > 1 ? Math.Ceiling(next) : Math.Floor(next));
        p.Price = Math.Min(p.Price, BasePrice[(int)p.Sells] * 8);
    }

    // ---- carters: the only link to the outside world ----

    const int Cargo = 120;
    /// <summary>The outside pays less when it is short of coin and more when it has plenty, so money cannot drain one way.</summary>
    double OutsideMood => Math.Clamp((double)OutsideCoins / _outsideStart, 0.7, 1.3);
    double OutsideBuys(Good g) => BasePrice[(int)g] * 0.85 * OutsideMood;
    double OutsideSells(Good g) => BasePrice[(int)g] * 1.05 * OutsideMood * (g == Good.Cloth ? 0.6 : 1);

    void PlanTrip(Person p, Household purse)
    {
        if (Held(Site.NorthBridge) && !PayToll(p, purse)) { Note(p, "waits: the trolls hold the north bridge"); return; }

        // Outbound: whatever is cheap here and dear outside.
        Good export = Good.Wood; double bestGain = 1.05;
        foreach (var g in new[] { Good.Grain, Good.Ore, Good.Tool, Good.Wood })
        {
            double gain = OutsideBuys(g) / Math.Max(1, AveragePrice[(int)g]);
            if (gain > bestGain) { bestGain = gain; export = g; }
        }
        if (bestGain > 1.05)
        {
            long before = purse.Coins;
            int n = Buy(p, purse, export, Cargo, (int)OutsideBuys(export));
            long paid = Math.Min(OutsideCoins, (long)(n * OutsideBuys(export)));
            OutsideCoins -= paid; purse.Coins += paid;
            p.EarnedToday += purse.Coins - before;
        }
        // Return load: what the town lacks most.
        Good import = Good.Cloth; double bestMargin = 0;
        for (int g = 0; g < Goods; g++)
        {
            double margin = AveragePrice[g] / OutsideSells((Good)g);
            if (margin > bestMargin) { bestMargin = margin; import = (Good)g; }
        }
        if (p.Stock > 0 && p.Sells != import) import = p.Sells;
        int load = p.Stock > Cargo / 8 ? 0 : (int)Math.Min(Cargo / 4, purse.Coins * 0.8 / OutsideSells(import));
        if (load > 0)
        {
            long cost = (long)Math.Ceiling(load * OutsideSells(import));
            purse.Coins -= cost; OutsideCoins += cost; p.EarnedToday -= cost;
            p.Sells = import; p.Stock += load;
            p.Price = (int)Math.Max(OutsideSells(import) * 1.1, AveragePrice[(int)import]);
        }
        if (load <= 0 && bestGain <= 1.05) return;   // nothing worth the journey
        p.TripDays = 2; p.TripStart = Day;
        Note(p, load > 0 ? $"sets out over the north bridge for {load} {import.ToString().ToLower()}" : "sets out over the north bridge with goods to sell");
    }

    bool PayToll(Person p, Household purse)
    {
        int toll = 750;
        if (purse.Coins < toll * 4 || FeelingAbout(p, Memory.Trolls) < -60) return false;
        purse.Coins -= toll; Camp.Coins += toll; p.EarnedToday -= toll;
        Remember(p, Memory.Trolls, -4, MemoryKind.TrollHarm);
        return true;
    }

    // ---- services ----

    const int InnPrice = 100, HealerFee = 300;

    bool VisitInn(Person p, Household home)
    {
        if (_inns.Count == 0) { return false; }
        if (_innSlots <= 0) { return false; }
        _innSlots--;
        int spend = InnPrice + (int)(home.Coins / 100);     // the better off drink better
        var keeper = _inns[_rng.Next(_inns.Count)];
        home.Coins -= spend;
        PayWithTax(keeper, spend);
        p.Place = Place.Inn;
        Meet(p, _rng.Next(People.Count));
        Note(p, $"spends the evening at {keeper.Name}'s inn");
        return true;
    }

    /// <summary>In good months the town buys spare grain, up to about 40 days of food.</summary>
    void FillGranary()
    {
        int target = _startPeople * 60;
        foreach (var p in _stalls[(int)Good.Grain])
        {
            if (Granary >= target || Treasury < 1_000_000L * _startPeople / 10_000) return;
            if (!p.Alive || p.Sells != Good.Grain || p.Stock <= 25 || p.Price > BasePrice[0] * 1.1) continue;
            int n = p.Stock - 25; long cost = (long)n * p.Price;
            Treasury -= cost; Households[p.Household].Coins += cost; p.EarnedToday += cost;
            p.Stock -= n; p.SoldToday += n; Granary += n;
        }
    }

    // ---- choosing a living ----

    void Careers()
    {
        var sum = new double[13]; var count = new int[13];
        foreach (var p in People)
        {
            if (!p.Alive || p.Side != Side.Town || p.Job == Job.None) continue;
            p.Income = 0.93 * p.Income + 0.07 * p.EarnedToday;
            sum[(int)p.Job] += p.EarnedToday; count[(int)p.Job]++;
            Reprice(p);
        }
        double average = sum.Sum() / Math.Max(1, count.Sum());
        for (int j = 0; j < 13; j++) JobIncome[j] = count[j] > 0 ? 0.9 * JobIncome[j] + 0.1 * sum[j] / count[j] : average * 2;
        for (int g = 0; g < Goods; g++)
            if (_units[g] > 0) AveragePrice[g] = 0.8 * AveragePrice[g] + 0.2 * _sales[g] / _units[g];
            else if (_unmet[g] > 0) AveragePrice[g] = Math.Min(BasePrice[g] * 8, AveragePrice[g] * 1.03);

        foreach (var p in People)
        {
            if (!p.Alive || p.Side != Side.Town || !p.IsAdult(Day) || p.Job == Job.Guard || p.TripDays > 0) continue;
            if (p.Job != Job.None && (p.Id + Day) % 15 != 0) continue;
            // Hears about a few trades from neighbours and weighs the best against their own.
            Job best = p.Job; // Land is not given up lightly: a farmer moves only for much better pay.
            double bestPay = p.Job == Job.None ? -1 : Math.Max(p.Income, 100) * (p.Job == Job.Farmer ? 2.5 : 1.35);
            for (int i = 0; i < 4; i++)
            {
                var j = OpenJobs[_rng.Next(OpenJobs.Length)];
                double pay = JobIncome[(int)j] * (0.8 + 0.4 * _rng.Unit());
                if (j == Job.Carter && Households[p.Household].Coins < 6000) continue;
                if (j == Job.Farmer) pay = Math.Max(pay, 250);      // there is always a living in growing food
                if (pay > bestPay) { best = j; bestPay = pay; }
            }
            if (best != p.Job && (p.Job == Job.None || _rng.Chance(0.3))) TakeJob(p, best);
        }
    }

    void TakeJob(Person p, Job job)
    {
        var home = Households[p.Household];
        if (p.Sells == Good.Bread) home.Bread += p.Stock;
        if (p.Sells == Good.Wood) home.Wood += p.Stock;
        if (p.Job != Job.None) Note(p, $"gives up being a {p.Job.ToString().ToLower()} to become a {job.ToString().ToLower()}");
        p.Job = job; p.Stock = 0; p.Inputs = 0; p.Skill = 0.8;
        p.Income = JobIncome[(int)job] * 0.7;
        if (Makes.TryGetValue(job, out var g)) { p.Sells = g; p.Price = Math.Max(2, (int)AveragePrice[(int)g]); }
    }
}
