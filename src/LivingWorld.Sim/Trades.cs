namespace LivingWorld.Sim;

/// <summary>What a settler can gather, make and carry. Coins are not stuff: they are part of the world's one sum of money.</summary>
public enum Stuff { Log, Plank, Stone, Block, Ore, Grain, Bread, Tool, Cloth }

/// <summary>The lines of work a settler gets better at by doing them. Two of the game's professions, to begin with.</summary>
public enum Calling { Resources, Infrastructure }

/// <summary>
/// The numbers behind gathering, making and carrying: what a tree or a rock gives, how long a stroke takes, what
/// things weigh and what practice is worth. They are all here, and only here, so they are easy to change.
/// </summary>
public static class Labour
{
    public const int Kinds = 9, Callings = 2;
    public static readonly string[] One = { "log", "plank", "stone", "block", "lump of ore", "sack of grain", "loaf", "tool", "bolt of cloth" };
    public static readonly string[] Many = { "logs", "planks", "stone", "blocks", "ore", "sacks of grain", "loaves", "tools", "cloth" };
    public static readonly string[] CallingNames = { "Resources", "Infrastructure" };
    public static string Count(Stuff what, int n) => $"{n} {(n == 1 ? One : Many)[(int)what]}";

    /// <summary>Kilograms each, and how much one settler can carry on their back and in a handcart.</summary>
    public static readonly int[] Weight = { 10, 3, 9, 8, 5, 4, 1, 3, 2 };
    public const int CarryLimit = 400;

    /// <summary>What a newcomer brings to the town: enough sawn timber and cut stone to make a start.</summary>
    public const int StartPlanks = 30, StartBlocks = 10;

    // ---- felling ----

    /// <summary>Logs in a tree, by how big it has grown: its size is 1 for a sapling's worth and about 2.4 for the largest.</summary>
    public static int LogsIn(float size) => Math.Clamp((int)MathF.Round(size * 2), 2, 6);
    /// <summary>Strokes of the axe to bring it down.</summary>
    public static int StrokesToFell(float size) => LogsIn(size) + 1;
    /// <summary>Days before a felled tree stands again.</summary>
    public const int TreeGrowsBack = 8;

    // ---- quarrying ----

    /// <summary>A rock is worked a load at a time: so many strokes of the pick for so much stone.</summary>
    public const int StrokesPerLoad = 4, StonePerLoad = 2;
    /// <summary>Loads in a rock before it is worked out, by its size: 1 for a boulder and about 11 for a crag.</summary>
    public static int LoadsIn(float size) => Math.Clamp((int)MathF.Round(size * 2), 2, 12);
    /// <summary>Days a worked-out rock rests before there is stone to be had from it again.</summary>
    public const int RockRests = 6;
    /// <summary>Whether a load has a lump of ore in it. About one load in three does, and it is the same load every time.</summary>
    public static bool OreIn(int rock, int load) => (uint)((rock + 1) * 2654435761u + (uint)load * 40503u) % 3 == 0;

    // ---- making ----

    public const int PlanksPerLog = 2, BlocksPerStone = 1;
    /// <summary>Seconds for one stroke of an axe or pick, for sawing one log, and for dressing one stone, before practice quickens them.</summary>
    public const float StrokeSeconds = 0.9f, SawSeconds = 1.3f, DressSeconds = 1.5f;

    // ---- practice ----

    public const int FellPractice = 8, QuarryPractice = 6, SawPractice = 2, DressPractice = 3, BuildPractice = 1;
    /// <summary>Levels come quickly at first and slowly later: 40 practice for the second, 160 for the third, 360 for the fourth.</summary>
    public static int LevelOf(int practice) => 1 + (int)Math.Sqrt(Math.Max(0, practice) / 40.0);
    public static int PracticeFor(int level) { long steps = Math.Clamp(level, 1, 50_000) - 1; return (int)Math.Min(int.MaxValue, 40 * steps * steps); }
    /// <summary>Practice stops counting here, far beyond anything a life's work could reach, so the sum can never run over.</summary>
    public const int MostPractice = 1_000_000_000;
    /// <summary>How much faster the work goes at a level: an eighth quicker for each one gained.</summary>
    public static float Quicker(int level) => 1 + 0.125f * (level - 1);
}

/// <summary>
/// Someone played by a person rather than by the simulation: what they carry, what coin they have and what they have
/// learnt. They live in the same world as everyone else and trade with the same stallholders.
/// </summary>
public sealed partial class Settler
{
    /// <summary>Coins in hand. Only the world's own dealings change this, so that money is never made or lost.</summary>
    public long Coins { get; internal set; }
    readonly int[] _carries = new int[Labour.Kinds], _practice = new int[Labour.Callings];
    /// <summary>How many of each kind of <see cref="Stuff"/> are in the pack. Only the methods below change it, so it never holds more than it can.</summary>
    public IReadOnlyList<int> Carries => _carries;
    /// <summary>Practice in each <see cref="Calling"/>.</summary>
    public IReadOnlyList<int> Practice => _practice;
    /// <summary>Goes up by one whenever anything about the settler changes, so a view knows when to redraw.</summary>
    public int Version { get; private set; }

    public int Has(Stuff what) => _carries[(int)what];
    public int Weight { get { int sum = LoadWeight + GoodsWeight; for (int i = 0; i < Labour.Kinds; i++) sum += _carries[i] * Labour.Weight[i]; return sum; } }
    /// <summary>How many more of something fit in the pack.</summary>
    public int RoomFor(Stuff what) { int n = Math.Max(0, (Limit - Weight) / Labour.Weight[(int)what]); return WareOf(what) is { } w ? InSquares(w, n) : n; }
    public int Level(Calling c) => Labour.LevelOf(_practice[(int)c]);

    /// <summary>Puts things in the pack, as many as it will hold. Returns how many went in.</summary>
    public int Take(Stuff what, int count)
    {
        int n = Math.Clamp(count, 0, RoomFor(what));
        if (n > 0) { _carries[(int)what] += n; Version++; }
        return n;
    }

    /// <summary>Takes things out of the pack. False, and nothing is taken, if there are not that many.</summary>
    public bool Spend(Stuff what, int count)
    {
        if (count < 0 || _carries[(int)what] < count) return false;
        if (count > 0) { _carries[(int)what] -= count; Version++; }
        return true;
    }

    /// <summary>Adds practice. True if it brought a new level.</summary>
    public bool Learn(Calling c, int practice)
    {
        int before = Level(c);
        _practice[(int)c] = (int)Math.Min(Labour.MostPractice, (long)_practice[(int)c] + Math.Max(0, practice));
        Version++;
        return Level(c) > before;
    }

    /// <summary>Saws one log into planks. False without a log.</summary>
    public bool Saw()
    {
        if (!Spend(Stuff.Log, 1)) return false;
        _carries[(int)Stuff.Plank] += Labour.PlanksPerLog;      // lighter than the log they came from, so they always fit
        return true;
    }

    /// <summary>Dresses one rough stone into a building block. False without a stone.</summary>
    public bool Dress()
    {
        if (!Spend(Stuff.Stone, 1)) return false;
        _carries[(int)Stuff.Block] += Labour.BlocksPerStone;    // and a block is lighter than the rough stone
        return true;
    }

    /// <summary>Whether the pack holds the planks and blocks a building piece takes.</summary>
    public bool CanPutUp(BuildPart part) => Has(Stuff.Plank) >= part.Planks && Has(Stuff.Block) >= part.Blocks && (part.Many == 0 || Has(part.Of) >= part.Many);

    /// <summary>Uses up what a building piece takes. False, and nothing is used, if the pack is short.</summary>
    public bool PutUp(BuildPart part)
    {
        if (!CanPutUp(part)) return false;
        _carries[(int)Stuff.Plank] -= part.Planks; _carries[(int)Stuff.Block] -= part.Blocks; if (part.Many > 0) Spend(part.Of, part.Many);
        Version++;
        return true;
    }

    /// <summary>Gets back what a piece was made of when it is taken down. Whatever does not fit in the pack is left behind.</summary>
    public void TakeDown(BuildPart part)
    {
        Take(Stuff.Plank, part.Planks);
        Take(Stuff.Block, part.Blocks); if (part.Many > 0) Take(part.Of, part.Many);
    }

    /// <summary>Called by the world when coins change hands.</summary>

    /// <summary>
    /// Out of a hundred. Blows take from it and nothing gives it back in a fight: there is no healer to stand
    /// behind. A wound mends by the hour afterwards, slowly.
    /// </summary>
    public int Health { get; private set; } = 100;
    int _quietHours = Combat.MendsAfterHours;
    /// <summary>Hurt badly enough to limp: no running until it has mended.</summary>
    public bool Limps => Health < Combat.Limps;

    internal void Wound(int harm)
    {
        Health = Math.Max(0, Health - Math.Max(0, harm));
        Wear(Gear.Clothes, harm / 10f);
        _quietHours = 0;
        Version++;
    }

    /// <summary>Hunger wears them down, though never to nothing.</summary>
    internal void Weaken(int by, int least) { if (Health > least) { Health = Math.Max(least, Health - by); Version++; } }

    /// <summary>Hours pass. A wound starts to mend once a couple of them have gone by without another blow.</summary>
    public void Rest(int hours)
    {
        if (hours <= 0) return;
        int waits = Math.Max(0, Combat.MendsAfterHours - _quietHours);
        _quietHours = (int)Math.Min(Combat.MendsAfterHours, (long)_quietHours + hours);
        long mending = (long)hours - waits;
        if (mending <= 0 || Health <= 0 || Health >= 100 || DaysHungry > 0) return;
        Health = (int)Math.Min(100, Health + mending * Combat.MendsPerHour / (InRags ? 2 : 1));
        Version++;
    }

    /// <summary>Someone struck down is carried off and comes round, badly hurt. Nothing they carried is lost.</summary>
    public void ComeRound()
    {
        if (Health > 0) return;
        Health = Combat.WakesWith; _quietHours = 0;
        Version++;
    }

    /// <summary>The health someone had when they were last here. Read with care: never dead, never more than whole.</summary>
    public void Restore(int health) { Health = Math.Clamp(health, 1, 100); Version++; }
}

/// <summary>
/// Which trees are down and which rocks are worked, and when they come back. Trees and rocks are known here by
/// number only; where each one stands is the business of whoever draws the land.
/// </summary>
public sealed class Wilds
{
    readonly Dictionary<int, int> _felled = new();                  // tree, and the day it came down
    readonly Dictionary<int, (int Loads, int Day)> _worked = new(); // rock, the loads taken from it, and the day of the last

    public bool Stands(int tree) => !_felled.ContainsKey(tree);
    public void Fell(int tree, int day) => _felled[tree] = day;

    public int LoadsTaken(int rock) => _worked.TryGetValue(rock, out var w) ? w.Loads : 0;
    /// <summary>Takes one load from a rock that holds so many. False if it is worked out.</summary>
    public bool TakeLoad(int rock, int holds, int day)
    {
        int taken = LoadsTaken(rock);
        if (taken >= holds) return false;
        _worked[rock] = (taken + 1, day);
        return true;
    }

    /// <summary>
    /// Everything that has had its time by a given day: the trees grown back and the rocks rested. They are forgotten
    /// here; the caller shows them whole again. Trees and rocks are numbered apart, so a tree and a rock may share a number.
    /// </summary>
    public (List<int> Trees, List<int> Rocks) Restored(int day)
    {
        var trees = new List<int>(); var rocks = new List<int>();
        foreach (var (tree, felled) in _felled) if (day - felled >= Labour.TreeGrowsBack) trees.Add(tree);
        foreach (var (rock, w) in _worked) if (day - w.Day >= Labour.RockRests) rocks.Add(rock);
        foreach (int tree in trees) _felled.Remove(tree);
        foreach (int rock in rocks) _worked.Remove(rock);
        return (trees, rocks);
    }
}

/// <summary>What one stallholder offers a settler today.</summary>
/// <param name="Seller">Who they are, as a number in <see cref="World.People"/>.</param>
/// <param name="Price">What they sell one for.</param>
/// <param name="Stock">How many they have to sell.</param>
/// <param name="Room">How many more they will take in.</param>
/// <param name="Purse">The coins their household has to buy with.</param>
public readonly record struct Offer(int Seller, string Name, Job Job, Good Good, int Price, int Stock, int Room, long Purse);

public sealed partial class World
{
    /// <summary>The people who are played. They are not stepped by the simulation: they act through the methods below.</summary>
    public IReadOnlyList<Settler> Settlers => _settlers;
    readonly List<Settler> _settlers = new();

    /// <summary>A stallholder buying from a settler pays this share of their own selling price, and a little over for timber already sawn.</summary>
    public const double StallPaysShare = 0.8, SawnPremium = 1.2;

    /// <summary>
    /// A settler arrives, with whatever coin they bring. It comes out of the outside world's purse, so the sum of all
    /// the coins in the world stays exactly what it was.
    /// </summary>
    public Settler Settle(long coins = 0)
    {
        coins = Math.Clamp(coins, 0, OutsideCoins);
        OutsideCoins -= coins;
        var settler = new Settler();
        settler.Pay(coins);
        _settlers.Add(settler);
        return settler;
    }

    /// <summary>The good a stallholder counts something as, or null if nobody at the market deals in it.</summary>
    public static Good? GoodOf(Stuff what) => what switch { Stuff.Log or Stuff.Plank => Good.Wood, Stuff.Ore => Good.Ore, Stuff.Grain => Good.Grain, Stuff.Bread => Good.Bread, Stuff.Tool => Good.Tool, Stuff.Cloth => Good.Cloth, _ => null };
    /// <summary>The thing a stallholder hands over for one unit of their good, or null if a settler has no use for it yet.</summary>
    public static Stuff? StuffOf(Good good) => good switch { Good.Wood => Stuff.Log, Good.Ore => Stuff.Ore, Good.Grain => Stuff.Grain, Good.Bread => Stuff.Bread, Good.Tool => Stuff.Tool, Good.Cloth => Stuff.Cloth, _ => null };
    /// <summary>How many make one unit of the stallholder's good: planks go by the pair, being half a log each.</summary>
    public static int Bundle(Stuff what) => what == Stuff.Plank ? Labour.PlanksPerLog : 1;
    /// <summary>What a stallholder gives for one unit brought to them, before the town takes its sixteenth of the sale.</summary>
    public static int PaysFor(Stuff what, int price) => GoodOf(what) == null ? 0 : (int)(price * StallPaysShare * (what == Stuff.Plank ? SawnPremium : 1));

    /// <summary>
    /// The stallholder a settler finds at one stall of the market for one kind of good. There is no central market:
    /// of the handful who trade near that stall today, it is the one who can still buy and asks the most, and
    /// among those who cannot buy, one with something left to sell. Null if nobody sells that good today.
    /// </summary>
    public Offer? OfferAt(Good g, int stall)
    {
        var stalls = _stalls[(int)g];
        Person? best = null;
        long bestScore = long.MinValue;
        if (stalls.Count == 0) return null;
        // Up to eight stallholders standing next to one another, a different eight for each stall and each day.
        uint first = ((uint)stall * 7919u + (uint)Day * 104729u) % (uint)stalls.Count;
        int pays(Person s) => PaysFor(StuffOf(g) ?? Stuff.Log, s.Price);
        for (int i = 0; i < Math.Min(8, stalls.Count); i++)
        {
            var s = stalls[(int)((first + (uint)i) % (uint)stalls.Count)];
            if (!s.Alive || s.Sells != g || s.JailDays > 0 || s.Price <= 0) continue;
            bool buys = pays(s) > 0 && StockLimit(s.Job) - s.Stock > 0 && Households[s.Household].Coins >= pays(s);
            long score = s.Price + (buys ? 2_000_000_000L : 0) + (s.Stock > 0 ? 1_000_000_000L : 0);
            if (score > bestScore) { bestScore = score; best = s; }
        }
        if (best == null) return null;
        return new Offer(best.Id, best.Name, best.Job, g, best.Price, best.Stock, Math.Max(0, StockLimit(best.Job) - best.Stock), Households[best.Household].Coins);
    }

    /// <summary>Whether an offer shown a while ago is still what its stallholder offers: the same person, selling the same good at the same price today.</summary>
    public bool StillStands(in Offer offer)
    {
        if (offer.Seller < 0 || offer.Seller >= People.Count) return false;
        var s = People[offer.Seller];
        return s.Alive && s.Side == Side.Town && s.JailDays == 0 && s.Sells == offer.Good && s.Price == offer.Price && _stalls[(int)offer.Good].Contains(s);
    }

    /// <summary>
    /// A settler sells to a stallholder: logs and ore singly, planks by the pair. The stallholder pays from their own
    /// household's coins and puts the goods on their stall, and the town takes its sixteenth as on any sale.
    /// </summary>
    /// <returns>How many units changed hands, and what the settler was left with for them.</returns>
    public (int Units, long Paid) SellTo(Settler who, int seller, Stuff what, int units)
    {
        // Only a settler of this world: anyone else's purse is not in its count of coins.
        if (!_settlers.Contains(who) || seller < 0 || seller >= People.Count || GoodOf(what) is not { } g) return (0, 0);
        var s = People[seller];
        int each = PaysFor(what, s.Price), bundle = Bundle(what);
        if (!s.Alive || s.Side != Side.Town || s.Sells != g || s.JailDays > 0 || each <= 0 || Shuns(seller, who)) return (0, 0);
        var purse = Households[s.Household];
        long n = Math.Min(Math.Min(units, who.Has(what) / bundle), Math.Min(StockLimit(s.Job) - s.Stock, purse.Coins / each));
        if (n <= 0) return (0, 0);
        long cost = n * each, tax = cost / 16;
        purse.Coins -= cost; s.EarnedToday -= cost;
        Treasury += tax;
        s.Stock += (int)n;
        who.Spend(what, (int)n * bundle);
        who.Pay(cost - tax);
        Dealt(who, s.Household);
        Today.Trades++;
        Note(s, $"buys {Labour.Count(what, (int)n * bundle)} from a settler for {cost}");
        return ((int)n, cost - tax);
    }

    /// <summary>A settler buys from a stallholder at the stallholder's price, as any townsperson would. Timber comes as logs.</summary>
    /// <returns>How many were bought, and what they cost.</returns>
    public (int Units, long Cost) BuyFrom(Settler who, int seller, Stuff what, int units)
    {
        if (!_settlers.Contains(who) || seller < 0 || seller >= People.Count || GoodOf(what) is not { } g || StuffOf(g) != what) return (0, 0);
        var s = People[seller];
        if (!s.Alive || s.Side != Side.Town || s.Sells != g || s.JailDays > 0 || s.Price <= 0 || Shuns(seller, who)) return (0, 0);
        long n = Math.Min(Math.Min(units, s.Stock), Math.Min(who.Coins / s.Price, who.RoomFor(what)));
        if (n <= 0) return (0, 0);
        long cost = n * s.Price;
        who.Pay(-cost);
        PayWithTax(s, cost);
        s.Stock -= (int)n; s.SoldToday += (int)n;
        _sales[(int)g] += cost; _units[(int)g] += n;
        who.Take(what, (int)n);
        Dealt(who, s.Household);
        Today.Trades++;
        Note(s, $"sells {Labour.Count(what, (int)n)} to a settler for {cost}");
        return ((int)n, cost);
    }
}
