namespace LivingWorld.Sim;

public enum Good { Grain, Bread, Wood, Ore, Tool, Cloth }
public enum Job { None, Farmer, Baker, Woodcutter, Miner, Smith, Carter, Builder, Guard, Healer, Innkeeper, Forager, Warrior }
public enum Side { Town, Trolls }
public enum Place { Home, Work, Market, Inn, Road, Jail, Camp, Warband, Out, Visit }
public enum Site { EastBridge, NorthBridge, Farms, Town }
public enum MemoryKind { None, GoodTrade, Robbed, Friend, TrollHarm }

public struct Memory
{
    public const int Trolls = -1;   // Who, when the memory is about the trolls as a people
    public int Who;
    public int Feeling;             // -100 to 100
    public MemoryKind Kind;
    public int Day;
}

/// <summary>One simulated individual. Townsfolk and trolls are the same type, on different sides.</summary>
public sealed partial class Person
{
    public int Id;
    /// <summary>A number of their own, drawn when they come into the world. Their nature and every habit and place of their own follow from it.</summary>
    public int Seed;
    public Nature Nature = Nature.Middling;
    public string Name = "";
    public Side Side;
    public bool Alive = true;       // false once dead or moved away
    public int BornDay;
    public int Household = -1;      // -1 for trolls, who share one camp store
    public int Spouse = -1;
    public Job Job;
    public double Skill = 1;
    public int Health = 100;
    public int HungryDays;
    public bool Sick;
    public int JailDays;
    public Place Place, LastPlace;
    public int BuildSite = -1;      // builders: the house they are working on today
    public int Room = -1, RoomDay = -1;         // the premises they work in, and the day that was arranged for
    public int Shop = -1, ShopDay = -1;         // the settler's shop they keep, and the day
    public int Errand = -1, ErrandDay = -1;     // whom they did a job for, and when
    public int TripStart;           // carters: day they set out

    public Good Sells;
    public int Stock;
    public int MorningStock;        // what they opened the stall with today
    public int Inputs;              // raw material held by bakers and smiths
    public int Price;
    public int SoldToday;
    public int ToolDays;            // days of use left in their tool
    public int ToolMends;           // times it has been mended
    public int Mends, MendDay = -1; // smiths: tools mended for others on that day
    public float Clothes = 100;     // what they wear, from new down to nothing
    public int Patches;             // times those have been mended
    public int HoursWorked;
    public long EarnedToday;
    public double Income;           // smoothed coins per day
    public int TripDays;            // carters: days left on the road

    public readonly Memory[] Memories = new Memory[6];

    public int AgeYears(int day) => (day - BornDay) / World.DaysPerYear;
    public bool IsAdult(int day) => AgeYears(day) >= 14;
}

/// <summary>People who share a purse, a larder and a roof.</summary>
public sealed class Household
{
    public int Id;
    public List<int> Members = new();
    public long Coins;
    public int Bread, Wood, Cloth;
    public int House = -1;
    public int BrokeDays;
    /// <summary>The hours they mean to sit down to supper and to go to market today.</summary>
    internal int PlanDay = -1, Supper = 18, ShopHour = 11, AteDay = -1, ShoppedDay = -1;
}

public sealed class House
{
    public const int Finished = 4;  // four stages of work, from bare ground to a home
    /// <summary>Builder-days of work in each stage.</summary>
    public const double StageWork = 2.5;
    public int Id;
    public int Stage;
    public double Work;             // builder-days put into the current stage
    public int Household = -1;
}

public enum BandGoal { HoldBridge, RaidFarms, Siege }
/// <summary>Forming is the two hours before a strike: the band comes in sight of the place and stands in line before it.</summary>
public enum BandState { Marching, Holding, Returning, Forming }

/// <summary>A group with one goal. It is a marker on the road until it arrives.</summary>
public sealed class Warband
{
    public List<int> Members = new();
    public BandGoal Goal;
    public Site Target;
    public BandState State;
    public int HoursLeft;
    public int HeldDays;
    public double Loot;
}

public sealed class TrollCamp
{
    public double Food;
    public long Coins;
    public int Tier = 1;
    public double BuildWork;
    public string Plan = "settle";
    public readonly double[] Caution = new double[4]; // per site: rises after a defeat, fades with time
    public int LastStrikeDay = -30, LastSiegeDay = -20;
    public double ScoutError = 1;   // how far off the latest scouting report is
    public double TownPowerFelt;    // how hard the town hit back last time they came
}

/// <summary>A fight, kept so it can be shown. It happened at the start of the hour after <paramref name="Hour"/>.</summary>
public sealed record Battle(int Day, int Hour, Site Site, List<int> Trolls, List<int> Defenders, List<int> Fallen, bool TrollsWon);

public sealed record WorldEvent(int Day, int Hour, string Kind, string Text);

public sealed class DayStats
{
    public int Day, Population, Hungry, Homeless, Trolls, Warriors, BridgesHeld, HousesFinished, HousesBeingBuilt;
    public int Births, Deaths, Starved, Killed, Arrived, Left, Thefts, Trades, Unmet;
    public double[] Prices = new double[6];
    public int[] Jobs = new int[13];
    public long Treasury, TownCoins, TrollCoins;
    public double CampFoodDays, MedianCoins;
}
