namespace LivingWorld.Sim;

/// <summary>The numbers behind townsfolk taking work off the hire board.</summary>
public static class Errand
{
    /// <summary>The most a person without a cart will carry, in kilograms. Heavier loads wait for somebody who can.</summary>
    public const int Carries = 120;
    /// <summary>And with one: a carter kept at home by a held bridge takes the heavy loads round the town.</summary>
    public const int CartCarries = 400;
    /// <summary>How far the going rate moves in a day, and how far it can go from where it began.</summary>
    public const double RateStep = 0.05, LowestRate = 0.15, HighestRate = 3;
    /// <summary>Friends who have heard nothing from each other for this many days are missed.</summary>
    public const int MissedAfter = 10;
    /// <summary>Hours a household would spend on each thing itself. It pays nobody more than those are worth to it, so as the rate climbs, those of small means see to things themselves.</summary>
    public const double MarketHours = 1.5, LetterHours = 1.5, SewingHours = 2;
}

/// <summary>
/// Anyone the day has left without work looks for some. When the trolls hold the north bridge it is the
/// woodcutters who sit at home, so it is they who carry the town's grain and letters that week, and with so many
/// hands about, the pay for it falls. Nothing here says so: it follows from who is idle and who needs what.
/// </summary>
public sealed partial class World
{
    static readonly JobKind[] ErrandKinds = { JobKind.Carriage, JobKind.Letters, JobKind.Firewood, JobKind.Loaves, JobKind.NewTool, JobKind.Mending };
    readonly double[] _rates = Enumerable.Repeat(1.0, Enum.GetValues<JobKind>().Length).ToArray();
    readonly int[] _papersUp = new int[Enum.GetValues<JobKind>().Length], _papersDone = new int[Enum.GetValues<JobKind>().Length];
    readonly List<int>[] _papers = Enum.GetValues<JobKind>().Select(_ => new List<int>()).ToArray();     // clients, by kind of job
    int _papersDay = -1;

    /// <summary>What a kind of errand pays now against what it paid at the start. It rises while papers are left hanging and falls when they are all gone by evening.</summary>
    public double GoingRate(JobKind kind) => _rates[(int)kind];
    /// <summary>Errands townsfolk have run since the world began.</summary>
    public int ErrandsRun { get; private set; }

    /// <summary>What an hour is worth to someone: what the town earns in one, more to the well off and less to those with nothing in the house.</summary>
    double HourWorth(Household home) => Math.Max(20, JobIncome.Average() / 10) * Math.Clamp(home.Coins / 5000.0, 0.4, 3);

    /// <summary>Once in the day, someone at a loose end looks at a few of the papers and takes the best one worth the walk.</summary>
    void LookForErrand(Person p)
    {
        if (Hour != 10 + p.Id % 5) return;
        if (_papersDay != Day) ReadPapers();
        var home = Households[p.Household];
        double worth = HourWorth(home);
        JobOffer? best = null;
        for (int i = 0; i < 4; i++)
        {
            // They look at one kind of work and then another, so a rare kind is seen as soon as a common one.
            var kind = ErrandKinds[_rng.Next(ErrandKinds.Length)];
            var papers = _papers[(int)kind];
            if (papers.Count == 0) continue;
            int k = _rng.Next(papers.Count), client = papers[k];
            if (People[client].Household == p.Household) continue;
            if (OfferOf(kind, client, 0) is not { } offer) { papers[k] = papers[^1]; papers.RemoveAt(papers.Count - 1); continue; }     // seen to already
            if (offer.LoadWeight > (p.Job == Job.Carter ? Errand.CartCarries : Errand.Carries) || Gain(offer) < worth || best != null && Gain(offer) <= Gain(best)) continue;
            best = offer;
        }
        if (best == null || !Run(p, home, best)) return;
        _papers[(int)best.Kind].Remove(best.Client);
        p.Errand = best.Client; p.ErrandDay = Day; p.Place = Place.Work;
        ErrandsRun++;
    }

    /// <summary>Whether a household would sooner pay this than spend the hours itself.</summary>
    bool WorthPaying(Household home, double fee, double hours) => fee <= HourWorth(home) * hours;

    /// <summary>What is left of the pay when whatever has to be bought for it has been.</summary>
    double Gain(JobOffer o) => o.Kind is JobKind.Firewood or JobKind.Loaves or JobKind.NewTool ? o.Pay - o.Units * AveragePrice[(int)o.Goods] : o.Pay;

    void ReadPapers()
    {
        _papersDay = Day;
        foreach (var kind in ErrandKinds)
        {
            var papers = _papers[(int)kind];
            papers.Clear();
            for (int i = 0; i < People.Count; i++) if (OfferOf(kind, i, 0) != null) papers.Add(i);
            _papersUp[(int)kind] = papers.Count;
        }
    }

    bool Run(Person p, Household home, JobOffer o)
    {
        var client = People[o.Client]; var theirs = Households[client.Household];
        switch (o.Kind)
        {
            case JobKind.Firewood or JobKind.Loaves or JobKind.NewTool:
                int got = Buy(p, home, o.Goods, o.Units, (int)(o.Pay / o.Units));
                bool all = got == o.Units;
                // Not enough to be had: what there was goes on their own fire or table.
                if (o.Kind == JobKind.Firewood) (all ? theirs : home).Wood += got;
                else if (o.Kind == JobKind.Loaves) (all ? theirs : home).Bread += got;
                else if (all) NewTool(client);
                if (!all) return false;
                break;
            case JobKind.Carriage: BuyLoad(o); client.Inputs += o.Units; break;
            case JobKind.Mending: Sew(theirs, o.Units); break;
            case JobKind.Letters: foreach (int friend in Missed(client).Take(o.Units)) HandOver(client, People[friend]); break;
        }
        theirs.Coins -= o.Pay;
        long earned = p.EarnedToday;
        PayWithTax(p, o.Pay);
        p.EarnedToday = earned;         // odd jobs do not hide how badly a trade is doing from those who weigh it up
        Served(o);
        Note(p, o.Kind switch { JobKind.Firewood => $"brings {client.Name} firewood", JobKind.Loaves => $"brings {client.Name} bread", JobKind.NewTool => $"brings {client.Name} a new tool", JobKind.Carriage => $"carries a load for {client.Name}", JobKind.Mending => $"mends clothes for {client.Name}", _ => $"takes letters round for {client.Name}" } + $" for {o.Pay}");
        return true;
    }

    /// <summary>At the end of the day: papers still hanging put the rate up, and a bare board brings it down.</summary>
    void SettleRates()
    {
        foreach (var kind in ErrandKinds)
        {
            int k = (int)kind;
            if (_papersUp[k] > 0)
            {
                double done = Math.Min(1, (double)_papersDone[k] / _papersUp[k]);
                _rates[k] = Math.Clamp(_rates[k] * (1 + Errand.RateStep * (1 - 2 * done)), Errand.LowestRate, Errand.HighestRate);
            }
            _papersUp[k] = _papersDone[k] = 0;
        }
    }

    // ---- what both a settler and a townsperson do ----

    /// <summary>The buyer pays the seller for a load, and it is set aside from the stall.</summary>
    void BuyLoad(JobOffer o)
    {
        Person seller = People[o.From], buyer = People[o.Client];
        long cost = (long)o.Units * seller.Price;
        Households[buyer.Household].Coins -= cost; buyer.EarnedToday -= cost;
        PayWithTax(seller, cost);
        seller.Stock -= o.Units; seller.SoldToday += o.Units;
        _sales[(int)o.Goods] += cost; _units[(int)o.Goods] += o.Units;
        Today.Trades++;
    }

    void HandOver(Person from, Person to)
    {
        Remember(to, from.Id, 15, MemoryKind.Friend);
        if (from.Alive) Remember(from, to.Id, 15, MemoryKind.Friend);
        Note(to, $"has a letter from {from.Name}");
    }

    void Served(JobOffer o)
    {
        if (_servedDay != Day) { _servedToday.Clear(); _servedDay = Day; }
        _servedToday.Add((o.Kind, o.Client, o.Variant));
        _papersDone[(int)o.Kind]++;
    }

    /// <summary>Friends under another roof they have not heard from in a while, the dearest first.</summary>
    List<int> Missed(Person p)
    {
        var found = new List<(int Who, int Feeling)>();
        foreach (var m in p.Memories)
            if (Misses(p, m)) found.Add((m.Who, m.Feeling));
        found.Sort((a, b) => a.Feeling != b.Feeling ? b.Feeling.CompareTo(a.Feeling) : a.Who.CompareTo(b.Who));
        return found.ConvertAll(f => f.Who);
    }
    bool Misses(Person p, in Memory m) => m.Kind == MemoryKind.Friend && m.Feeling >= 10 && m.Who >= 0 && Day - m.Day >= Errand.MissedAfter
        && People[m.Who] is { Alive: true, Household: >= 0 } o && o.Household != p.Household;
}
