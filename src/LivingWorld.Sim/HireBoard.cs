namespace LivingWorld.Sim;

public enum JobKind { Firewood, WallStone, WallWork, RaiseHouse, Carriage, Letters, Tending, Loaves, NewTool, Mending }

/// <summary>
/// A paper on the hire board: someone in the town who needs something done today, and what they will pay. Each one is
/// a real need of a real household, or of the town, and doing it changes their life in the simulation.
/// </summary>
/// <param name="Client">Who asks, as a number in <see cref="World.People"/>, or <see cref="Town"/> for the town itself.</param>
/// <param name="Variant">Which of several papers of a kind the same client has up. Only the town uses it.</param>
/// <param name="Units">Logs, blocks, builder's days, goods to carry, letters or patients, by the kind of job.</param>
/// <param name="From">Carriage only: the seller the goods are fetched from.</param>
/// <param name="Pay">The coins that are held when the job is taken.</param>
/// <param name="Hours">How long there is to do it, in hours of the game.</param>
public sealed record JobOffer(JobKind Kind, Profession Profession, int Grade, int Client, int Variant, int Units, int From, Good Goods, long Pay, int Hours, string Title)
{
    public const int Town = -1;
    /// <summary>What has to be in the pack at the end, and how much. Null when nothing is.</summary>
    public (Stuff What, int Count)? Brings => Kind switch
    {
        JobKind.Firewood => (Stuff.Log, Units),
        JobKind.Loaves => (Stuff.Bread, Units),
        JobKind.NewTool => (Stuff.Tool, Units),
        JobKind.WallStone => (Stuff.Block, Units),
        JobKind.WallWork => (Stuff.Block, Units * HireBoard.BlocksPerDay),
        JobKind.RaiseHouse => (Stuff.Plank, Units * HireBoard.PlanksPerDay),
        _ => null
    };
    /// <summary>Kilograms to carry for the client.</summary>
    public int LoadWeight => Kind == JobKind.Carriage ? Units * HireBoard.WeightOf(Goods) : 0;
}

public enum JobState { Open, Done, Failed, Off }

/// <summary>A job someone has taken. The pay has left the client's purse and is held until it ends one way or another.</summary>
public sealed class Contract
{
    public required JobOffer Offer { get; init; }
    public required Settler Who { get; init; }
    /// <summary>The house to be raised, for that kind of job.</summary>
    public int Site { get; init; } = -1;
    /// <summary>The hour, counted from the world's first, when time is up.</summary>
    public required int Due { get; init; }
    public long Held { get; internal set; }
    public JobState State { get; internal set; } = JobState.Open;
    /// <summary>The people still to be visited, in order.</summary>
    public IReadOnlyList<int> Stops => _stops;
    internal readonly List<int> _stops = new();
    /// <summary>Letters handed over, or a load picked up.</summary>
    public int Steps { get; internal set; }
    /// <summary>The household the coins came from, or -1 for the town.</summary>
    public int Payer { get; init; } = -1;
    /// <summary>What to do next, in words.</summary>
    public string Next { get; internal set; } = "";
}

/// <summary>What came of trying to do the next part of a job.</summary>
/// <param name="Moved">Whether anything happened. If not, <paramref name="Say"/> tells why.</param>
public readonly record struct JobStep(bool Moved, bool Finished, long Paid, int Experience, bool NewLevel, string Say);

/// <summary>The numbers behind the hire board.</summary>
public static class HireBoard
{
    /// <summary>Papers up at once for each kind of job.</summary>
    public const int PerKind = 4;
    /// <summary>How near someone has to be to the place, in metres from the middle of a house plot.</summary>
    public const double Near = 16;
    /// <summary>What a builder's day uses. The town's own builders use two logs, which is the same.</summary>
    public const int PlanksPerDay = 4;
    public const int BlockPrice = 120;
    /// <summary>What a mason lays in a day on the wall, and the day's wage. The town pays its own builders the same.</summary>
    public const int BlocksPerDay = 6, WallWage = 350;
    /// <summary>The town hires for its wall while it has this much put by for each thousand people. It sits a little over a hundred thousand in most years.</summary>
    public const long TownKeeps = 90_000;
    /// <summary>How much more a household pays to have wood brought to the door than it costs at the market.</summary>
    public const double ToTheDoor = 1.1;
    /// <summary>Where the town takes in stone for its wall: just inside, a short way along from the east gate.</summary>
    public static readonly Point WallYard = TownPlan.Polar(TownPlan.WallRadius - 14, 0.06);
    public static int WeightOf(Good g) => g switch { Good.Grain => 4, Good.Bread => 1, Good.Wood => 10, Good.Ore => 5, Good.Tool => 3, _ => 2 };
    /// <summary>The town's own papers: loads of stone to be brought, and days of masonry with the stone found by the mason.</summary>
    public static readonly int[] StonesForWall = { 12, 30 }, DaysOnWall = { 1, 2, 5 };
    public static int Fee(Good g, int units, double metres) => 60 + (int)(units * WeightOf(g) * 0.8 + metres / 5);
    public static readonly int[] TendingFee = { 200, 300, 450 };
    /// <summary>The chance that care cures a sickness: a little for anyone who sits with the patient, much more for a practised healer.</summary>
    public static double Cures(int level, bool practises) => practises ? Math.Min(0.95, 0.45 + 0.1 * level) : 0.35;
    public static int Mends(int level, bool practises) => practises ? Math.Min(45, 20 + 5 * level) : 15;
}

public sealed partial class World
{
    readonly List<Contract> _contracts = new();
    readonly HashSet<(JobKind, int, int)> _servedToday = new();
    int _servedDay = -1;

    /// <summary>The jobs in hand, everybody's.</summary>
    public IReadOnlyList<Contract> Contracts => _contracts;
    public IEnumerable<Contract> ContractsOf(Settler who) => _contracts.Where(c => c.Who == who);
    /// <summary>Coins held for jobs in hand. They belong to nobody until the job ends, and are part of the world's sum.</summary>
    public long HeldCoins { get { long sum = 0; foreach (var c in _contracts) sum += c.Held; return sum; } }
    int Now => Day * 24 + Hour;

    /// <summary>
    /// What is on the hire board now. Reading it changes nothing: a paper is only a need that exists, so it goes
    /// when somebody in the town sees to that need first. The same papers stay up all day otherwise.
    /// </summary>
    public List<JobOffer> Board(Profession? only = null)
    {
        var board = new List<JobOffer>();
        void Put(JobKind kind, Profession profession, int count)
        {
            if (only != null && only != profession || count == 0) return;
            // Walks through everyone from a different place each day, in strides, so clients live all over the town.
            int stride = 7919;
            while (Gcd(stride, count) != 1) stride += 2;
            long at = (Day * 104729L + (int)kind * 6151L) % count;
            bool town = kind is JobKind.WallStone or JobKind.WallWork;
            for (int i = 0, up = 0; i < count && up < HireBoard.PerKind; i++, at = (at + stride) % count)
                if (OfferOf(kind, town ? JobOffer.Town : (int)at, town ? (int)at : 0) is { } offer) { board.Add(offer); up++; }
        }
        Put(JobKind.Carriage, Profession.Transportation, People.Count);
        Put(JobKind.RaiseHouse, Profession.Infrastructure, People.Count);
        Put(JobKind.WallWork, Profession.Infrastructure, HireBoard.DaysOnWall.Length);
        Put(JobKind.Letters, Profession.Communication, People.Count);
        Put(JobKind.Firewood, Profession.Resources, People.Count);
        Put(JobKind.WallStone, Profession.Resources, HireBoard.StonesForWall.Length);
        Put(JobKind.Loaves, Profession.Food, People.Count);
        Put(JobKind.NewTool, Profession.Making, People.Count);
        Put(JobKind.Mending, Profession.Textiles, People.Count);
        Put(JobKind.Tending, Profession.Medical, People.Count);
        return board;
    }

    static int Gcd(int a, int b) { while (b != 0) (a, b) = (b, a % b); return a; }

    /// <summary>The job one client has to offer now, or null if they have no such need, cannot pay, or are already being seen to.</summary>
    JobOffer? OfferOf(JobKind kind, int client, int variant)
    {
        if (_servedDay == Day && _servedToday.Contains((kind, client, variant))) return null;
        foreach (var c in _contracts) if (c.Offer.Kind == kind && c.Offer.Client == client && c.Offer.Variant == variant) return null;
        if (kind is JobKind.WallStone or JobKind.WallWork)
        {
            bool stone = kind == JobKind.WallStone;
            var sizes = stone ? HireBoard.StonesForWall : HireBoard.DaysOnWall;
            if (client != JobOffer.Town || variant < 0 || variant >= sizes.Length || WallTier >= 3) return null;
            int size = sizes[variant];
            double fear = TownFear;
            long price = (long)(size * (stone ? HireBoard.BlockPrice : HireBoard.WallWage + HireBoard.BlocksPerDay * HireBoard.BlockPrice) * (1 + 0.5 * fear));
            if (Treasury - price < HireBoard.TownKeeps * _startPeople / 1000 * (1 - 0.5 * fear)) return null;
            return new JobOffer(kind, stone ? Profession.Resources : Profession.Infrastructure, variant + (stone ? 2 : 1), client, variant, size, -1, default, price, 48,
                stone ? $"The town wants {size} blocks of stone for its wall" : $"The town wants {(size == 1 ? "a day" : $"{size} days")} of masonry done on its wall");
        }
        if (variant != 0 || client < 0 || client >= People.Count) return null;
        var p = People[client];
        if (!p.Alive || p.Side != Side.Town || p.JailDays > 0 || p.TripDays > 0) return null;
        var home = Households[p.Household];
        bool Affords(long pay) => home.Coins >= pay * 3 / 2;        // nobody spends their last coin on this
        switch (kind)
        {
            case JobKind.Firewood:
            {
                int need = (Season == 3 ? 12 : 8) - home.Wood;
                if (need < 4 || !IsShopper(p)) return null;
                long pay = (long)(need * AveragePrice[(int)Good.Wood] * HireBoard.ToTheDoor + 60 * GoingRate(kind));
                return Affords(pay) && WorthPaying(home, 60 * GoingRate(kind), Errand.MarketHours) ? new JobOffer(kind, Profession.Resources, 1, client, 0, need, -1, Good.Wood, pay, 24, $"{p.Name} wants {need} logs brought to the door") : null;
            }
            case JobKind.Loaves:
            {
                int daily = BreadPerDay(home), need = daily * 3 - home.Bread;
                if (home.Bread >= daily * 2 || !IsShopper(p)) return null;
                long pay = (long)(need * AveragePrice[(int)Good.Bread] * HireBoard.ToTheDoor + 60 * GoingRate(kind));
                return Affords(pay) && WorthPaying(home, 60 * GoingRate(kind), Errand.MarketHours) ? new JobOffer(kind, Profession.Food, need <= 12 ? 1 : need <= 24 ? 2 : 3, client, 0, need, -1, Good.Bread, pay, 12, $"{p.Name} wants {need} loaves for the family") : null;
            }
            case JobKind.NewTool:
            {
                if (p.ToolDays > 0 || p.Job is not (Job.Farmer or Job.Woodcutter or Job.Miner or Job.Builder)) return null;
                long pay = (long)(AveragePrice[(int)Good.Tool] * HireBoard.ToTheDoor + 60 * GoingRate(kind));
                return Affords(pay) && WorthPaying(home, 60 * GoingRate(kind), Errand.MarketHours) ? new JobOffer(kind, Profession.Making, 1, client, 0, 1, -1, Good.Tool, pay, 48, $"{p.Name}, a {p.Job.ToString().ToLower()}, has worn out their tool and wants a new one") : null;
            }
            case JobKind.Mending:
            {
                if (home.Members[0] != p.Id || GarmentsToMend(home) is not (> 0 and var n)) return null;
                long pay = (long)((50 + 70 * n) * GoingRate(kind));
                return Affords(pay * 2) && WorthPaying(home, pay, n * Errand.SewingHours) ? new JobOffer(kind, Profession.Textiles, n == 1 ? 1 : n <= 3 ? 2 : 3, client, 0, n, -1, default, pay, 24, $"{p.Name} has clothes for {(n == 1 ? "one" : n)} that want mending") : null;
            }
            case JobKind.RaiseHouse:
            {
                if (home.Members[0] != p.Id || home.House >= 0 || SiteOf(home) is not { } site) return null;      // not for a plot they gave up for a house that stood empty
                double left = House.StageWork - site.Work;
                int stage = Math.Max(1, (int)Math.Ceiling(left)), whole = Math.Max(1, (int)Math.Ceiling(left + (House.Finished - 1 - site.Stage) * House.StageWork));
                // As much of the house as they can pay for today. It is what they were saving for.
                long perDay = BuilderFee + (long)(HireBoard.PlanksPerDay / Labour.PlanksPerLog * AveragePrice[(int)Good.Wood] * HireBoard.ToTheDoor);
                int days = (int)Math.Min(whole, home.Coins / perDay);
                if (days < 1) return null;
                int grade = days == whole && days > stage ? 3 : days > 1 ? 2 : 1;
                string what = days == whole ? "their house finished" : days == 1 ? "a day's work done on their house" : $"{days} days' work done on their house";
                return new JobOffer(kind, Profession.Infrastructure, grade, client, 0, days, -1, default, days * perDay, 24 * grade, $"{p.Name} wants {what}");
            }
            case JobKind.Carriage:
            {
                if (p.Sick || p.Job is not (Job.Baker or Job.Smith)) return null;
                bool baker = p.Job == Job.Baker;
                var good = baker ? Good.Grain : Good.Ore;
                int day = baker ? BakerYield : SmithYield * 2;
                if (p.Inputs >= day / 2 || p.Stock >= StockLimit(p.Job)) return null;
                // They lack two days' work, and go to the cheapest of a few sellers they know of.
                var stalls = _stalls[(int)good];
                Person? s = null;
                for (int i = 0; i < Math.Min(6, stalls.Count); i++)
                {
                    var x = stalls[(int)((client * 31L + Day * 7L + i) % stalls.Count)];
                    if (x.Alive && x.Sells == good && x.JailDays == 0 && x.TripDays == 0 && x.Stock > 0 && x.Price > 0 && x.Household != p.Household && (s == null || x.Price < s.Price)) s = x;
                }
                if (s == null) return null;
                double metres = TownPlan.Length(TownPlan.Route(HomeOf(s), HomeOf(p)));
                long Fee(int units) => (long)(HireBoard.Fee(good, units, metres) * GoingRate(kind));
                int n = (int)Math.Min(Math.Min(day * 2 - p.Inputs, s.Stock), (home.Coins * 2 / 3 - Fee(day * 2)) / s.Price);
                if (n < day / 4) return null;
                long pay = Fee(n);
                if (n * s.Price + pay > n * p.Price * (baker ? 0.95 : 0.8)) return null;      // it has to leave them a living
                int kilograms = n * HireBoard.WeightOf(good), grade = kilograms <= 60 ? 1 : kilograms <= 160 ? 2 : 3;
                return new JobOffer(kind, Profession.Transportation, grade, client, 0, n, s.Id, good, pay, 12, $"{p.Name} has bought {n} {(baker ? "sacks of grain" : "lumps of ore")} from {s.Name} and wants them carried home");
            }
            case JobKind.Letters:
            {
                if (!p.IsAdult(Day)) return null;
                int n = 0;
                foreach (var m in p.Memories) if (Misses(p, m)) n++;
                long pay = (long)((40 + 80 * n) * GoingRate(kind));
                if (n == 0 || !Affords(pay * 4) || !WorthPaying(home, pay, n * Errand.LetterHours)) return null;           // a letter is a small luxury
                return new JobOffer(kind, Profession.Communication, n == 1 ? 1 : n <= 3 ? 2 : 3, client, 0, n, -1, default, pay, 12, $"{p.Name} has {(n == 1 ? "a letter" : $"{n} letters")} to send across the town");
            }
            case JobKind.Tending:
            {
                if (!p.Sick && p.Health > 60) return null;
                // The very young and the old are harder to bring through it.
                bool frail = p.AgeYears(Day) is < 5 or >= 55;
                int grade = p.Health <= 35 || p.Health <= 60 && frail ? 3 : p.Health <= 60 || frail ? 2 : 1;
                long pay = HireBoard.TendingFee[grade - 1];
                bool own = home.Coins >= pay;
                if (!own && Treasury < 25000) return null;
                return new JobOffer(kind, Profession.Medical, grade, client, 0, 1, -1, default, pay, 12, $"{p.Name} is {(p.Sick ? "ill" : "hurt")}{(grade == 3 ? " and near death" : grade == 2 ? " and in a bad way" : "")}, and wants someone to come");
            }
        }
        return null;
    }

    /// <summary>From 0 to 1: how fresh the last attack on the town or its farms is in everybody's mind. A frightened town pays more for its wall and digs deeper to do it.</summary>
    public double TownFear
    {
        get
        {
            for (int i = Battles.Count - 1; i >= 0 && Day - Battles[i].Day < 40; i--)
                if (Battles[i].Site is Site.Town or Site.Farms) return 1 - (Day - Battles[i].Day) / 40.0;
            return 0;
        }
    }

    House? SiteOf(Household h)
    {
        foreach (var s in _sites) if (s.Household == h.Id) return s;
        return null;
    }

    /// <summary>Takes up a profession, or changes to another at a cost in time. False if it is theirs already.</summary>
    public bool TakeUp(Settler who, Profession p)
    {
        if (!_settlers.Contains(who) || !who.Career.TakeUp(p, Day)) return false;
        who.Touch();
        return true;
    }

    /// <summary>Why someone may not take a job, or null if they may.</summary>
    public string? WhyNot(Settler who, JobOffer offer)
    {
        if (!_settlers.Contains(who)) return "You are not of this town.";
        int level = who.Career.WorksAt(offer.Profession, Day), needs = Professions.LevelFor(offer.Grade);
        if (level < needs) return $"They want someone of level {needs} in {Professions.Names[(int)offer.Profession]}.";
        if (ContractsOf(who).Count() >= who.Career.JobsAtOnce(Day)) return "You have as many jobs in hand as you can see to.";
        if (offer.Client >= 0 && offer.Client < People.Count && who.Career.RefusedBy(People[offer.Client].Household, Day)) return "You let them down, and they have not forgotten.";
        if (offer.Client >= 0 ? Shuns(offer.Client, who) : Wanted(who)) return "They will have nothing to do with you.";
        if (offer.LoadWeight > Labour.CarryLimit) return "That is more than you can carry.";
        return null;
    }

    /// <summary>
    /// Takes a job. The pay leaves the client's purse now and is held. Null if it may not be taken, or if the need
    /// has passed or changed since the paper was read.
    /// </summary>
    public Contract? TakeJobFor(Settler who, JobOffer offer)
    {
        if (WhyNot(who, offer) != null || OfferOf(offer.Kind, offer.Client, offer.Variant) != offer) return null;
        var home = offer.Client >= 0 ? Households[People[offer.Client].Household] : null;
        bool town = home == null || home.Coins < offer.Pay;             // the town pays for the sick who cannot
        var c = new Contract { Offer = offer, Who = who, Due = Now + offer.Hours, Held = offer.Pay, Payer = town ? -1 : home!.Id, Site = offer.Kind == JobKind.RaiseHouse ? SiteOf(home!)!.Id : -1 };
        if (town) Treasury -= offer.Pay; else home!.Coins -= offer.Pay;
        switch (offer.Kind)
        {
            case JobKind.Carriage:
                // The goods are bought and set aside now, so nobody else can have them first.
                BuyLoad(offer);
                c._stops.Add(offer.From); c._stops.Add(offer.Client);
                break;
            case JobKind.Letters: c._stops.AddRange(Missed(People[offer.Client]).Take(offer.Units)); break;
            case JobKind.WallStone or JobKind.WallWork: break;
            default: c._stops.Add(offer.Client); break;
        }
        _contracts.Add(c);
        c.Next = Describe(c);
        who.Touch();
        return c;
    }

    string Describe(Contract c)
    {
        string name = c._stops.Count > 0 ? People[c._stops[0]].Name : "";
        return c.Offer.Kind switch
        {
            JobKind.Firewood => $"Bring {c.Offer.Units} logs to {name}'s house",
            JobKind.Mending => $"Mend the clothes at {name}'s house",
            JobKind.Loaves => $"Bring {c.Offer.Units} loaves to {name}'s house",
            JobKind.NewTool => $"Bring a tool to {name}'s house",
            JobKind.WallStone => $"Bring {c.Offer.Units} blocks to the wall by the east gate",
            JobKind.WallWork => $"Bring {c.Offer.Units * HireBoard.BlocksPerDay} blocks to the wall by the east gate and lay them",
            JobKind.RaiseHouse => $"Bring {c.Offer.Units * HireBoard.PlanksPerDay} planks to {name}'s plot and build",
            JobKind.Carriage => c.Steps == 0 ? $"Fetch the goods from {name}'s house" : $"Carry the goods to {name}'s house",
            JobKind.Letters => $"Hand {name} the letter" + (c._stops.Count > 1 ? $", and {c._stops.Count - 1} more after" : ""),
            _ => $"See to {name} at home"
        };
    }

    /// <summary>Where the next part of a job is done, or null when it is over.</summary>
    public Point? PlaceOf(Contract c)
    {
        if (c.State != JobState.Open) return null;
        if (c.Offer.Client == JobOffer.Town) return HireBoard.WallYard;
        if (c.Site >= 0) return PlotOf(Houses[c.Site]).At;
        return c._stops.Count > 0 ? HomeOf(People[c._stops[0]]) : null;
    }

    /// <summary>Does the next part of a job, if they are at the place and have what it takes.</summary>
    public JobStep Work(Contract c, Point at)
    {
        static JobStep No(string why) => new(false, false, 0, 0, false, why);
        if (!_contracts.Contains(c)) return No("That job is over.");
        if (CallOff(c)) return No("You are not needed there any more.");
        if (Map.Distance(PlaceOf(c)!.Value, at) > HireBoard.Near) return No("This is not the place.");
        var who = c.Who; var offer = c.Offer;
        if (offer.Brings is { } brings && who.Has(brings.What) < brings.Count) return No($"You need {Labour.Count(brings.What, brings.Count)}, and have {who.Has(brings.What)}.");
        switch (offer.Kind)
        {
            case JobKind.Firewood:
                who.Spend(Stuff.Log, offer.Units);
                Households[People[offer.Client].Household].Wood += offer.Units;
                return Finish(c, "The wood is stacked by the door.");
            case JobKind.Loaves:
                who.Spend(Stuff.Bread, offer.Units);
                Households[People[offer.Client].Household].Bread += offer.Units;
                return Finish(c, "The bread is on the table.");
            case JobKind.NewTool:
                who.Spend(Stuff.Tool, 1);
                NewTool(People[offer.Client]);
                return Finish(c, "They try the edge with a thumb, and nod.");
            case JobKind.Mending:
                Sew(Households[People[offer.Client].Household], offer.Units);
                return Finish(c, "The seams will hold another winter.");
            case JobKind.WallStone:
                who.Spend(Stuff.Block, offer.Units);
                _wallWork += offer.Units * HireBoard.BlockPrice / (double)HireBoard.WallWage;        // as much wall as the same coin buys in wages
                return Finish(c, "The stone goes up on the wall.");
            case JobKind.WallWork:
                who.Spend(Stuff.Block, offer.Units * HireBoard.BlocksPerDay);
                _wallWork += offer.Units * (1 + HireBoard.BlocksPerDay * HireBoard.BlockPrice / (double)HireBoard.WallWage);
                return Finish(c, "The new course is laid.");
            case JobKind.RaiseHouse:
                who.Spend(Stuff.Plank, offer.Units * HireBoard.PlanksPerDay);
                Raise(Houses[c.Site], offer.Units);
                return Finish(c, Houses[c.Site].Stage == House.Finished ? "The house is finished." : "The house is further along.");
            case JobKind.Carriage when c.Steps == 0:
                if (who.Weight + offer.LoadWeight > Labour.CarryLimit) return No($"The load weighs {offer.LoadWeight} kg. Your pack is too full for it.");
                who.Shoulder(offer.LoadWeight);
                c.Steps++; c._stops.RemoveAt(0); c.Next = Describe(c);
                return new(true, false, 0, 0, false, "You shoulder the load.");
            case JobKind.Carriage:
                People[offer.Client].Inputs += offer.Units;
                return Finish(c, "The goods are home.");
            case JobKind.Letters:
                Person from = People[offer.Client], to = People[c._stops[0]];
                HandOver(from, to);
                c.Steps++; c._stops.RemoveAt(0);
                DropTheDead(c);
                if (c._stops.Count == 0) return Finish(c, "The last letter is delivered.");
                c.Next = Describe(c);
                return new(true, false, 0, 0, false, "The letter is delivered.");
            default:
                var patient = People[offer.Client];
                int level = who.Career.WorksAt(Profession.Medical, Day); bool practises = who.Career.Practises(Profession.Medical, Day);
                patient.Health = Math.Min(100, patient.Health + HireBoard.Mends(level, practises));
                bool ill = patient.Sick, cured = ill && _rng.Chance(HireBoard.Cures(level, practises));
                if (cured) patient.Sick = false;
                Note(patient, "is tended by a settler");
                return Finish(c, cured ? "The fever breaks." : ill ? "They are easier, but still ill." : "The wound is clean and bound.");
        }
    }

    /// <summary>Builder's days put into a house, which may carry it through more than one stage.</summary>
    void Raise(House site, double days)
    {
        site.Work += days;
        while (site.Work >= House.StageWork && site.Stage < House.Finished)
        {
            site.Work -= House.StageWork;
            if (++site.Stage == House.Finished) { site.Work = 0; Finish(site); }
        }
    }

    JobStep Finish(Contract c, string say)
    {
        var career = c.Who.Career; var trade = c.Offer.Profession;
        long tax = c.Payer >= 0 ? c.Held / 16 : 0, paid = c.Held - tax;     // the town does not tax what it pays itself
        c.Held = 0;
        Treasury += tax;
        c.Who.Pay(paid);
        int gained = career.Practises(trade, Day) ? Professions.ExperienceFor(c.Offer.Grade) : 0;
        bool level = gained > 0 && career.Gain(trade, gained);
        career.Done++;
        if (c.Offer.Client >= 0) Dealt(c.Who, People[c.Offer.Client].Household);
        Served(c.Offer);
        Close(c, JobState.Done);
        return new(true, true, paid, gained, level, say);
    }

    /// <summary>Gives a job up. The client has the coins back, and will not hire them again for a while.</summary>
    public bool GiveUp(Contract c)
    {
        if (!_contracts.Contains(c)) return false;
        Fail(c);
        return true;
    }

    void Fail(Contract c)
    {
        c.Who.Career.Failed++;
        if (c.Offer.Client >= 0) c.Who.Career.LetDown(People[c.Offer.Client].Household, Day);
        Refund(c);
        Close(c, JobState.Failed);
    }

    void Refund(Contract c)
    {
        if (c.Payer >= 0 && Households[c.Payer].Members.Count > 0) Households[c.Payer].Coins += c.Held; else Treasury += c.Held;
        c.Held = 0;
        // The goods were paid for: their owner goes and gets them.
        if (c.Offer.Kind == JobKind.Carriage && People[c.Offer.Client] is { Alive: true } buyer) buyer.Inputs += c.Offer.Units;
    }

    void Close(Contract c, JobState how)
    {
        if (c.Offer.Kind == JobKind.Carriage && c.Steps > 0) c.Who.Shoulder(-c.Offer.LoadWeight);
        c.State = how; c.Next = "";
        _contracts.Remove(c);
        c.Who.Touch();
    }

    void DropTheDead(Contract c)
    {
        if (c.Offer.Kind == JobKind.Letters) c._stops.RemoveAll(id => !People[id].Alive);
    }

    /// <summary>Ends a job that no longer makes sense, through nobody's fault. True if it did.</summary>
    bool CallOff(Contract c)
    {
        DropTheDead(c);
        bool off = c.Offer.Kind switch
        {
            JobKind.WallStone or JobKind.WallWork => false,
            JobKind.Letters => c._stops.Count == 0,
            JobKind.RaiseHouse => Houses[c.Site] is var h && (h.Stage == House.Finished || h.Household != c.Payer || Households[c.Payer].House >= 0),
            JobKind.Firewood or JobKind.Loaves => Households[People[c.Offer.Client].Household].Members.Count == 0,
            _ => !People[c.Offer.Client].Alive
        };
        if (!off) return false;
        if (c.Offer.Kind == JobKind.Letters && c.Steps > 0) { Finish(c, ""); return true; }     // they did what could be done
        Refund(c);
        Close(c, JobState.Off);
        return true;
    }

    /// <summary>Once an hour: jobs whose time is up, and jobs overtaken by events.</summary>
    void StepContracts()
    {
        if (Hour == 0) { SettleRates(); WearSettlers(); }
        if (Hour == 18) SellOn();
        if (Hour == 20) WitnessesTell();
        for (int i = _contracts.Count - 1; i >= 0; i--)
        {
            var c = _contracts[i];
            if (CallOff(c)) continue;
            if (Now >= c.Due) Fail(c); else c.Next = Describe(c);
        }
    }
}
