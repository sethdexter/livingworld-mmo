namespace LivingWorld.Sim;

public enum Doing : byte { Rest, Work, Forage, CutWood, Build, Boon, Travel, Shop }

/// <summary>One person of the wider land.</summary>
public sealed partial class Soul
{
    /// <summary>The troll clan they belong to, or -1 for people.</summary>
    public int Clan = -1;
    /// <summary>The day they fell in a fight.</summary>
    internal int FellDay = -1;
    public int Id, Seed, BornDay, Family = -1, Spouse = -1, Mother = -1, Father = -1;
    /// <summary>The household that took them in when their own could not feed them, the one they came from and the day, or -1. They are in service while the first is still their household.</summary>
    public int Service = -1, ServiceFrom = -1, ServiceDay = -1;
    /// <summary>Who took them in as their own when they had no parents, counted from one, or nought; and the day.</summary>
    public int RaisedBy, RaisedOn;
    public string Name = "";
    public bool Woman, Alive = true, Sick;
    /// <summary>Somebody plays this person and is at the controls: the land does not walk them about, and nothing in it ends them.</summary>
    public bool Played;
    public Nature Nature;
    /// <summary>What they mostly do, and what they turn to when there is none of that to be done.</summary>
    public Job Calling, Spare;
    /// <summary>What they did before their turn at the watch, to which they go back when it is over.</summary>
    internal Job Before;
    public int SinceDay, ThinkDay;
    /// <summary>The day they last went to see kin in another market's villages.</summary>
    internal int Called;
    /// <summary>How long and how badly they have felt that something else would suit them better.</summary>
    internal double Restive;
    /// <summary>The last day they lay down at noon to get more out of it, and whether at home, in a bed or a tent, or on the ground by their work.</summary>
    public int WoodOn { get; internal set; } = -1; public int NapOn { get; internal set; } = -1; public bool NapAbed { get; internal set; }
    /// <summary>What work for others has lately brought them in a day, how much of the time they are asked, what for, and whom they worked for last.</summary>
    public float Share => Asked;
    internal double Hire; internal float Asked; internal Chore Known; internal Job KnownTrade; internal int Taken = -1, LastFor = -1; public int For = -1;
    /// <summary>What a guard has been promised for a day.</summary>
    public long Pay;
    /// <summary>Whether they have a spear and a shield, or only a stave.</summary>
    public bool Armed;
    /// <summary>How good they are at each thing they have tried, by job.</summary>
    internal readonly Dictionary<Job, float> Skills = new();
    public double Health = 1;
    /// <summary>What today is spent on, as what, and where.</summary>
    public Doing Doing; public Job Acting; public Point At; public bool AtHome;
    public int Years(int day) => (day - BornDay) / World.DaysPerYear;
    public bool Grown(int day) => Years(day) >= 14;
    public double SkillAt(Job job) => Skills.TryGetValue(job, out float s) ? s : 0.6;
}

/// <summary>People who share a purse, a larder and a roof.</summary>
public sealed partial class Family
{
    public int Id, Place;
    public readonly List<int> Members = new();
    public long Coins;
    [PerWare] public readonly float[] Stock = new float[Callings.Wares];
    /// <summary>The day the household last paid for an evening's cheer: 0 if never. Not kept; a land read back starts from never.</summary>
    public int CheeredOn;
    [PerWare] internal readonly float[] Due = new float[Callings.Wares], Uses = new float[Callings.Wares];
    /// <summary>What they ask for what they sell.</summary>
    [PerWare] public readonly int[] Ask = new int[Callings.Wares];
    public House? Home;
    /// <summary>Whose house they share while they have none, or -1; and where their tent stands if nobody's.</summary>
    public int LodgesWith = -1; public Plot Tent;
    internal readonly List<Croft> Fields = new();
    /// <summary>How much of what they needed to eat they have gone without lately, 0 to 1, and how much of what they wanted to buy was not to be had.</summary>
    public double Hunger, Short, Cold;
    /// <summary>What came in lately, in coins a day, and what they have done without.</summary>
    public double Income, Wants;
    /// <summary>How much land they brought in at the last harvest, and whether some of it was left standing.</summary>
    internal double Reached; internal bool Stretched;
    /// <summary>The day they last went to market.</summary>
    internal int Marketed = -9;
    internal long Took; internal int MovedDay, HouseThink, GoesTo = -1;
    public Journey? Trip;
    /// <summary>The stretch of road one of them was on today, and the way they came if they are new here.</summary>
    internal (int Who, List<Point> Path, double From, double To)? Went; internal List<Point>? CameBy;
    public bool Gone => Members.Count == 0;
}

/// <summary>A building that is nobody's house, going up as timber, stone and days are put into it.</summary>
public sealed partial class Structure
{
    public int Id, Begun, Settlement, Owner = -1;      // -1: everybody's
    public string Plan = "";
    /// <summary>The middle of it, and the way its front looks.</summary>
    public Plot Place;
    public int Pieces; public double Planks, Stone, Days, NeedPlanks, NeedStone, NeedDays;
    /// <summary>The played person whose it is, when it is nobody's of the village.</summary>
    public Settler? Keeper { get; internal set; }
    /// <summary>Planks and blocks that weather has spoiled since it was last seen to.</summary>
    public double Rotten, Cracked;
    public int Version;
    public double Share => Math.Min(Math.Min(NeedDays == 0 ? 1 : Days / NeedDays, NeedPlanks == 0 ? 1 : Planks / NeedPlanks), NeedStone == 0 ? 1 : Stone / NeedStone);
    public bool Done => Share >= 0.9999;
    public int Standing => Done ? Pieces : (int)(Pieces * Share);

    /// <summary>What each asks for: cells across and deep, pieces, planks, blocks and days.</summary>
    internal const int JailPieces = 63;
    internal static readonly Dictionary<string, (int Wide, int Deep, int Pieces, double Planks, double Stone, double Days)> Plans = new()
    {
        ["well"] = (1, 1, 1, 6, 30, 24), ["windmill"] = (3, 3, 44, 140, 30, 24), ["barn"] = (3, 2, 57, 90, 0, 12), ["inn"] = (4, 4, 183, 380, 60, 60), ["waystation"] = (4, 2, 140, 260, 40, 40),
        // Planks as the pieces of each take them.
        ["byre_small"] = (2, 2, 37, 78, 0, 8), ["byre"] = (3, 2, 49, 102, 0, 10), ["byre_long"] = (4, 2, 61, 126, 0, 13),
        ["sawmill"] = (3, 2, 58, 90, 0, 12), ["smithy"] = (2, 2, 48, 80, 20, 14), ["market_hall"] = (4, 2, 113, 260, 40, 40), ["chapel"] = (4, 2, 129, 170, 160, 60), ["watchtower"] = (1, 1, 61, 110, 20, 18), ["jail"] = (3, 2, JailPieces, 50, 110, 26), ["bridge"] = (3, 4, 6, 90, 40, 20), ["wall"] = (0, 0, 1, 0, 0, 0), ["notice_board"] = (1, 1, 1, 3, 0, 1),
    };
}

/// <summary>A trader on the road, with what is on the cart.</summary>
public sealed partial class Journey
{
    public int Who, From, To;
    public List<Point> Path = new(); public double Metres, Gone, Before;
    [PerWare] public readonly float[] Cargo = new float[Callings.Wares];
    /// <summary>Days left to stay where they are, once there.</summary>
    public int Stays = -1; public bool Homeward, Packed;
    /// <summary>The last day they had a bed for the night at the far market, the household that gave it (none: an inn) and what it asked.</summary>
    public int BedDay = -1, Host = -1, BedCost;
    /// <summary>Those hired to walk beside the cart to where it goes and home again, and what each is paid for a day of it.</summary>
    public readonly List<int> Guards = new(); public long GuardPay;
    /// <summary>What they mean to load, and how much.</summary>
    [PerWare] internal readonly float[] Means = new float[Callings.Wares];
}

/// <summary>Buying and selling between those who live near enough to meet: what things go for, what is sold and what is asked for in vain.</summary>
public sealed partial class Market
{
    public int Id, Seat;            // the settlement it is held in
    [PerWare] public readonly double[] Price = Callings.Remembered.Select(w => (double)w).ToArray();
    /// <summary>What a day's work has lately brought here, clear of what it used up.</summary>
    public double DaysPay = Remembered;
    internal const double Remembered = 500;
    /// <summary>What each thing costs to make: the day that goes into it, at what a day is worth here, and what it is made from.</summary>
    [PerWare] public readonly double[] Worth = Callings.Remembered.Select(w => (double)w).ToArray();
    internal void Appraise()
    {
        for (int turn = 0; turn < 3; turn++)
            for (int w = 0; w < Callings.Wares; w++)
            {
                double least = double.MaxValue;
                foreach (var c in Callings.Makers[w])
                {
                    var (makes, takes) = c.DayFor((Ware)w); double stuff = 0, all = 0; foreach (var (t, n) in takes) stuff += n * Math.Min(Worth[(int)t], Price[(int)t] * 1.5); foreach (var (t, n) in makes) all += n * Price[(int)t];
                    // What is served in one day's keeping (an evening's cheer, a night's bed) is not made out of the other's price, or whichever went for more would carry the whole day and the other be worth nothing.
                    // Each carries an equal part of the day, and what the day uses up goes to those that are made of it.
                    if (c.Makes.Length > 1 && Array.TrueForAll(c.Makes, x => Callings.Service(x.W)))
                    {
                        double made = 0; int of = 0; foreach (var (t, n) in c.Makes) { if ((int)t == w) made = n; if (Array.IndexOf(c.Bare, t) < 0) of++; }
                        least = Math.Min(least, (DaysPay / 0.85 / c.Makes.Length + (Array.IndexOf(c.Bare, (Ware)w) < 0 ? stuff / of : 0)) / made); continue;
                    }
                    if (all > 0) least = Math.Min(least, (DaysPay / 0.85 + stuff) * Price[w] / all);
                }
                // Of two things that come of one day's work, neither has a cost of its own. Then a thing is worth what those who make something of it could give, if it is wanted at all.
                if (least < double.MaxValue && Callings.Makers[w].Any(c => c.Makes.Length > 1))
                    foreach (var c in Callings.All) foreach (var (t, n) in c.Takes) if ((int)t == w)
                    {
                        double left = -DaysPay; foreach (var (x, k) in c.Makes) left += k * Price[(int)x] * 0.85; foreach (var (x, k) in c.Takes) if (x != t) left -= k * Price[(int)x];
                        least = Math.Max(least, 0.5 * left / n * Math.Clamp(Want[w] / Math.Max(0.01, Made[w]), 0, 1));
                    }
                if (least < double.MaxValue) Worth[w] += 0.3 * (least - Worth[w]);
                if (Callings.Making((Ware)w) is { } piece) { double cost = DaysPay / 0.85 * piece.Days; foreach (var (t, n) in piece.Of) cost += n * Math.Min(Worth[(int)t], Price[(int)t] * 1.5); Worth[w] += 0.3 * (cost - Worth[w]); }
            }
    }
    /// <summary>How many come in from outside on each day of the week, lately.</summary>
    public readonly double[] Crowd = new double[7]; internal int CameToday;
    internal double WorkedToday, Turnover, FieldsPer = 3; [PerWare] internal readonly double[] UsedToday = new double[Callings.Wares];
    /// <summary>Lately, by the day: sold, wanted and not to be had, made, and all that is wanted, down to what the makers need for it.</summary>
    [PerWare] public readonly double[] Sold = new double[Callings.Wares], Unmet = new double[Callings.Wares], Made = new double[Callings.Wares], Want = new double[Callings.Wares];
    /// <summary>What those who have lately changed trade will be making, or have stopped making, that nobody has seen on the stalls yet. Neighbours talk.</summary>
    [PerWare] internal readonly double[] Coming = new double[Callings.Wares];
    [PerWare] internal readonly double[] SoldToday = new double[Callings.Wares], PaidToday = new double[Callings.Wares], UnmetToday = new double[Callings.Wares], MadeToday = new double[Callings.Wares];
    [PerWare] internal readonly double[] OnSale = new double[Callings.Wares];
    public double FoodWant, FoodMade, RawTurnover;
    /// <summary>What a day's work brings here against what it did where the first settlers come from. And what a day's plain food costs.</summary>
    public double Level => DaysPay / Remembered;
    public double Plain = 60;
    public int[] Hands = new int[Enum.GetValues<Job>().Length];     // how many follow each calling
    internal double FieldsGive;
    /// <summary>Who is selling today, for whoever draws the stalls.</summary>
    public readonly List<(int Family, Ware Sells)> Stalls = new();
}

public sealed partial class Settlement
{
    public int Id, FoundedDay, Parent = -1;
    public string Name = "";
    public Streets Streets = null!; public Market Market = null!;
    public Point Centre => Streets.Centre;
    public readonly List<int> Families = new();
    public readonly List<House> Vacant = new();
    public readonly List<Structure> Works = new();
    public long Treasury;
    /// <summary>How afraid people are of trolls here, 0 to 1. It fades when nothing happens.</summary>
    public double Dread;
    /// <summary>Arms put by from guards who were let go, and what has been bought toward the next: iron and planks.</summary>
    internal int Racked; internal readonly double[] Rack = new double[2];
    /// <summary>What thieves have been taking, by the day, in coin; what the place would like to have in its chest; and the part of every sale that goes there.</summary>
    internal double Stolen, Wish; public double Dues;
    /// <summary>The part of it their own neighbours took, which nobody lays at a stranger's door.</summary>
    internal double AmongOwn;
    /// <summary>The household that last kept the watch for nothing, by its number and one more; 0 while no watch is kept by turns.</summary>
    internal int WatchOf;
    public Rampart? Wall;
    /// <summary>The gallows by the square, and the day they were put up: 0 where there are none.</summary>
    public Point GallowsAt; public double GallowsFacing; public int GallowsDay;
    public int People;
    internal Lie Lie = new();
    public bool Living => Families.Count > 0;
    internal Structure? Project => Works.FirstOrDefault(w => w is { Owner: < 0, Done: false, Plan: "well" or "market_hall" or "chapel" or "bridge" or "watchtower" or "jail" or "wall" });
    internal bool Has(string plan) => Works.Any(w => w.Plan == plan && w.Done);
}

/// <summary>What a settlement has about it: the nearest of everything, and how much of what cannot be shared out for ever.</summary>
internal sealed class Lie
{
    public readonly Point[] At = new Point[10]; public readonly double[] Far = Enumerable.Repeat(double.MaxValue, 10).ToArray();
    /// <summary>Where there is something to fish, hunt, pick, graze or dig, the best first as they were last ranked, and how many of those are about as good.</summary>
    public readonly List<Spot>[] Grounds = Enumerable.Range(0, WildStock.Kinds).Select(_ => new List<Spot>()).ToArray(); public readonly int[] Ranked = Enumerable.Repeat(-1, WildStock.Kinds).ToArray(), Good = new int[WildStock.Kinds];
    /// <summary>Cells with timber, nearest first, and how many of them are spent.</summary>
    public readonly List<int> Woods = new(); public int Spent; public int WoodCell => Spent < Woods.Count ? Woods[Spent] : -1;
    public Land.Seam? Ore, Rock;
    /// <summary>How good the grazing is that they can reach, beside the best in the land. 0 until somebody has looked.</summary>
    public double Grass;
    public double FarField;      // how far out the last field had to be taken
}
