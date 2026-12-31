namespace LivingWorld.Sim;

/// <summary>Everything that is made, eaten, worn, burned or done for somebody in the wider land. Building to Writing are services: a day's work, gone at nightfall. After them come the tools of the trades, and what else a smith makes for a house. New ones at the end only: kept lands know them by number.</summary>
public enum Ware
{
    Grain, Flour, Bread, Greens, Fish, Meat, Cheese, Ale, Log, Plank, Stone, Ore, Charcoal, Iron, Pot, Beast, Wool, Cloth, Clothes,
    Hide, Leather, Shoes, Tallow, Candle, Herb, Furniture, Building, Healing, Cheer, Lodging, Blessing, Writing,
    Lantern,
    Axe, Pick, Crowbar, Hammer, Saw, Plane, Hoe, Scythe, Spade, Sickle, Shears, Knife, Cleaver, Awl, Tongs, Ladle, Censer, Rod, Crook, Shovel, Peel, Paddle, Shuttle, Pestle, Scoop, Quill, Ledger, Whip, Lock, Pan, Clay
}

/// <summary>A thing made one at a time when somebody wants it: by which trade, out of what, and the share of a day it takes a skilled hand.</summary>
public sealed record Craftwork(Ware What, Job By, (Ware W, double N)[] Of, double Days);

/// <summary>Where a calling is followed: at home, or out where the thing is.</summary>
public enum Haunt { Home, Fields, Pasture, Garden, Water, Woods, Quarry, Mine, Clay, Round }

/// <param name="Loads">How many times a day they carry something home. The more, the more a long walk costs them.</param>
/// <param name="Makes">What a skilled hand makes in a full day, and <paramref name="Takes"/> what that uses up.</param>
/// <param name="Capital">What a dealer needs for the first goods to deal in, as prices were where the settlers come from.</param>
/// <param name="Bench">The piece of furniture that shows it in their house.</param>
public sealed record Livelihood(Job Job, string Name, Haunt Site, double Loads, (Ware W, double N)[] Makes, (Ware W, double N)[] Takes, long Capital = 0, string? Bench = null)
{
    /// <summary>What the gear for it is made of, the days that takes, and what it is called. Empty where hands and tools do.</summary>
    public (Ware W, double N)[] Kit { get; init; } = Array.Empty<(Ware, double)>(); public double KitDays { get; init; } public string KitName { get; init; } = "";
    /// <summary>What of the things it makes takes none of what the day uses up: a night's bed takes no ale.</summary>
    public Ware[] Bare { get; init; } = Array.Empty<Ware>();
    /// <summary>What else a day at the same bench can go into, and out of what: another day's work than the usual one, taken up when it is wanted (RealmLantern.cs).</summary>
    public (Ware W, double N)[] Also { get; init; } = Array.Empty<(Ware, double)>(); public (Ware W, double N)[] AlsoTakes { get; init; } = Array.Empty<(Ware, double)>();
    /// <summary>What a day makes and takes in which this thing is made.</summary>
    public ((Ware W, double N)[] Makes, (Ware W, double N)[] Takes) DayFor(Ware w) => Array.Exists(Also, x => x.W == w) ? (Also, AlsoTakes) : (Makes, Takes);
    /// <summary>True for a trade nobody can take up with empty hands.</summary>
    public bool Craft => Kit.Length > 0 || Capital > 0;
    /// <summary>True for those who bring in raw food, and would sooner be at work than stand at a stall.</summary>
    public bool Raises => Job is Job.Farmer or Job.Herder or Job.Gardener or Job.Fisher or Job.Hunter;
}

/// <summary>
/// What can be done with what. These are the facts of each craft: how much a day makes, and out of what. Who takes one up,
/// where and when, what they ask and whether they last is left to them.
/// </summary>
public static class Callings
{
    /// <summary>How many wares there are. Weapons in a bag are numbered from 128, so it goes no higher than that.</summary>
    public const int Wares = 64;
    /// <summary>The numbers of all that can be laid down and carried: every ware that is not a service.</summary>
    public static readonly int[] Goods = Enumerable.Range(0, Wares).Where(w => !Service((Ware)w)).ToArray();
    static (Ware, double)[] L(params (Ware, double)[] all) => all;
    public static readonly Livelihood[] All =
    {
        new(Job.Farmer, "farmer", Haunt.Fields, 1, L((Ware.Grain, 8)), L()),
        new(Job.Herder, "herder", Haunt.Pasture, 1, L((Ware.Wool, 0.45), (Ware.Cheese, 2.2)), L()),
        new(Job.Gardener, "market gardener", Haunt.Garden, 1, L((Ware.Greens, 10)), L()),
        new(Job.Fisher, "fisher", Haunt.Water, 1, L((Ware.Fish, 9)), L()),
        new(Job.Hunter, "hunter", Haunt.Woods, 1, L((Ware.Meat, 3), (Ware.Hide, 1.3)), L()),
        new(Job.Woodcutter, "woodcutter", Haunt.Woods, 5, L((Ware.Log, 7)), L()),
        new(Job.Quarryman, "quarryman", Haunt.Quarry, 6, L((Ware.Stone, 9)), L()),
        new(Job.Miner, "miner", Haunt.Mine, 5, L((Ware.Ore, 6)), L()),
        new(Job.CharcoalBurner, "charcoal burner", Haunt.Woods, 2, L((Ware.Charcoal, 9)), L((Ware.Log, 4))),
        new(Job.Sawyer, "sawyer", Haunt.Home, 0, L((Ware.Plank, 16)), L((Ware.Log, 8)), 0, "sawhorse") { Kit = L((Ware.Log, 3), (Ware.Iron, 2)), KitDays = 2, KitName = "a saw pit" },
        new(Job.Smith, "smith", Haunt.Home, 0, L((Ware.Iron, 4)), L((Ware.Ore, 6), (Ware.Charcoal, 4)), 0, "anvil") { Kit = L((Ware.Stone, 4), (Ware.Ore, 8), (Ware.Charcoal, 8)), KitDays = 4, KitName = "a hearth and an anvil" },
        new(Job.ClayDigger, "clay digger", Haunt.Clay, 1, L((Ware.Clay, 18)), L()),
        new(Job.Potter, "potter", Haunt.Home, 0, L((Ware.Pot, 9)), L((Ware.Clay, 9), (Ware.Log, 1)), 0, "barrel") { Kit = L((Ware.Stone, 10), (Ware.Log, 2)), KitDays = 3, KitName = "a kiln" },
        new(Job.Miller, "miller", Haunt.Home, 0, L((Ware.Flour, 60)), L((Ware.Grain, 60)), 0, "sack") { Kit = L((Ware.Stone, 12), (Ware.Plank, 10), (Ware.Iron, 1)), KitDays = 5, KitName = "a pair of millstones" },
        new(Job.Baker, "baker", Haunt.Home, 0, L((Ware.Bread, 45)), L((Ware.Flour, 36), (Ware.Log, 1)), 0, "table") { Kit = L((Ware.Stone, 14), (Ware.Log, 2)), KitDays = 4, KitName = "an oven" },
        new(Job.Butcher, "butcher", Haunt.Home, 0, L((Ware.Meat, 13), (Ware.Hide, 2.5), (Ware.Tallow, 6)), L((Ware.Beast, 2.5)), 0, "butcher_block") { Kit = L((Ware.Log, 2), (Ware.Iron, 2)), KitDays = 1, KitName = "a butcher's block and knives" },
        new(Job.Brewer, "brewer", Haunt.Home, 0, L((Ware.Ale, 42)), L((Ware.Grain, 10), (Ware.Log, 1)), 0, "brewing_vat") { Kit = L((Ware.Plank, 10), (Ware.Stone, 6), (Ware.Iron, 0.5)), KitDays = 3, KitName = "a brewing vat" },
        new(Job.Innkeeper, "innkeeper", Haunt.Home, 0, L((Ware.Cheer, 24), (Ware.Lodging, 6)), L((Ware.Ale, 18)), 0, "bar_counter") { Kit = L((Ware.Plank, 14), (Ware.Pot, Realm.PotsForABar)), KitDays = 3, KitName = "a bar and pots for it", Bare = new[] { Ware.Lodging } },
        new(Job.Weaver, "weaver", Haunt.Home, 0, L((Ware.Cloth, 3)), L((Ware.Wool, 3)), 0, "loom") { Kit = L((Ware.Plank, 10), (Ware.Iron, 0.5)), KitDays = 4, KitName = "a loom" },
        new(Job.Tailor, "tailor", Haunt.Home, 0, L((Ware.Clothes, 2)), L((Ware.Cloth, 2)), 0, "tailor_table") { Kit = L((Ware.Plank, 4), (Ware.Iron, 1)), KitDays = 1, KitName = "a cutting table" },
        new(Job.Tanner, "tanner", Haunt.Home, 0, L((Ware.Leather, 5)), L((Ware.Hide, 5)), 0, "tanning_vat") { Kit = L((Ware.Plank, 10), (Ware.Stone, 4)), KitDays = 3, KitName = "tanning vats" },
        new(Job.Shoemaker, "shoemaker", Haunt.Home, 0, L((Ware.Shoes, 3)), L((Ware.Leather, 2.4)), 0, "workbench") { Kit = L((Ware.Plank, 3), (Ware.Iron, 1)), KitDays = 1, KitName = "a last and a bench" },
        new(Job.Chandler, "chandler", Haunt.Home, 0, L((Ware.Candle, 20)), L((Ware.Tallow, 14)), 0, "market_scales") { Kit = L((Ware.Pot, 4), (Ware.Plank, 3)), KitDays = 1, KitName = "candle moulds", Also = L((Ware.Lantern, 2)), AlsoTakes = L((Ware.Iron, 1), (Ware.Hide, 1)) },
        new(Job.Joiner, "joiner", Haunt.Home, 0, L((Ware.Furniture, 1)), L((Ware.Plank, 3.5)), 0, "workbench") { Kit = L((Ware.Plank, 4), (Ware.Iron, 3)), KitDays = 2, KitName = "a joiner's bench" },
        new(Job.Builder, "builder", Haunt.Round, 0, L((Ware.Building, 1)), L(), 0, "mason_bench"),
        new(Job.Healer, "healer", Haunt.Home, 0, L((Ware.Healing, 5)), L((Ware.Herb, 2)), 0, "herb_rack"),
        new(Job.Forager, "herb gatherer", Haunt.Woods, 1, L((Ware.Herb, 5), (Ware.Greens, 3)), L()),
        new(Job.Priest, "priest", Haunt.Home, 0, L((Ware.Blessing, 14)), L(), 0, "candle_table"),
        new(Job.Scribe, "scribe", Haunt.Home, 0, L((Ware.Writing, 4)), L((Ware.Hide, 0.4)), 0, "writing_desk") { Kit = L((Ware.Plank, 4)), KitDays = 1, KitName = "a writing desk" },
        new(Job.Grocer, "grocer", Haunt.Home, 0, L(), L(), 3000, "crate"),
        new(Job.Merchant, "merchant", Haunt.Round, 0, L(), L(), 5000, "chest_ironbound"),
        new(Job.Coachman, "coachman", Haunt.Round, 0, L(), L()) { Kit = L((Ware.Plank, 10), (Ware.Iron, 1), (Ware.Leather, 2)), KitDays = 3, KitName = "a wagon with benches" },
    };
    static Craftwork[] Each(Job by, double days, (Ware, double)[] of, params Ware[] all) => all.Select(w => new Craftwork(w, by, of, days)).ToArray();
    /// <summary>What is made to be used up in work or to furnish a house, and by whom. A smith's goes through the fire once more, so it takes charcoal beside the iron.</summary>
    public static readonly Craftwork[] Crafted = new[]
    {
        Each(Job.Smith, 0.2, L((Ware.Iron, 1), (Ware.Charcoal, 1)), Ware.Axe, Ware.Hammer, Ware.Hoe, Ware.Sickle, Ware.Knife, Ware.Cleaver, Ware.Awl, Ware.Ladle, Ware.Spade, Ware.Plane),
        Each(Job.Smith, 0.3, L((Ware.Iron, 1), (Ware.Charcoal, 1)), Ware.Shears, Ware.Tongs, Ware.Censer, Ware.Saw, Ware.Pan),
        Each(Job.Smith, 0.3, L((Ware.Iron, 2), (Ware.Charcoal, 1)), Ware.Pick, Ware.Crowbar, Ware.Scythe), Each(Job.Smith, 0.4, L((Ware.Iron, 1), (Ware.Charcoal, 1)), Ware.Lock),
        Each(Job.Joiner, 0.2, L((Ware.Plank, 1)), Ware.Rod, Ware.Crook, Ware.Shovel, Ware.Peel, Ware.Paddle, Ware.Shuttle, Ware.Pestle, Ware.Scoop),
        Each(Job.Hunter, 0.1, L(), Ware.Quill), Each(Job.Scribe, 0.5, L((Ware.Hide, 1)), Ware.Ledger), Each(Job.Shoemaker, 0.2, L((Ware.Leather, 1)), Ware.Whip),
    }.SelectMany(x => x).ToArray();
    static readonly Craftwork?[] ByWare = Enumerable.Range(0, Wares).Select(w => Crafted.FirstOrDefault(c => (int)c.What == w)).ToArray();
    /// <summary>How it is made, or null if it is not made one at a time.</summary>
    public static Craftwork? Making(Ware w) => ByWare[(int)w];
    public static bool Tool(Ware w) => w is >= Ware.Axe and <= Ware.Whip or Ware.Pan;
    static readonly Ware[][] ToolsBy = Enum.GetValues<Job>().Select(j => j switch
    {
        Job.Farmer => new[] { Ware.Hoe, Ware.Scythe }, Job.Gardener => new[] { Ware.Spade, Ware.Hoe }, Job.Herder => new[] { Ware.Crook, Ware.Shears }, Job.Fisher => new[] { Ware.Rod }, Job.Hunter => new[] { Ware.Knife }, Job.Forager => new[] { Ware.Sickle },
        Job.Woodcutter => new[] { Ware.Axe }, Job.CharcoalBurner => new[] { Ware.Spade, Ware.Axe }, Job.Quarryman => new[] { Ware.Pick, Ware.Crowbar }, Job.Miner => new[] { Ware.Pick }, Job.Sawyer => new[] { Ware.Saw }, Job.Joiner => new[] { Ware.Plane, Ware.Saw },
        Job.Builder => new[] { Ware.Hammer, Ware.Saw }, Job.Smith => new[] { Ware.Hammer, Ware.Tongs }, Job.Potter or Job.ClayDigger => new[] { Ware.Spade }, Job.Miller => new[] { Ware.Shovel }, Job.Baker => new[] { Ware.Peel }, Job.Butcher => new[] { Ware.Cleaver, Ware.Knife },
        Job.Brewer => new[] { Ware.Paddle }, Job.Innkeeper => new[] { Ware.Pan, Ware.Ladle }, Job.Weaver => new[] { Ware.Shuttle }, Job.Tailor => new[] { Ware.Shears }, Job.Tanner => new[] { Ware.Knife }, Job.Shoemaker => new[] { Ware.Awl, Ware.Hammer }, Job.Chandler => new[] { Ware.Ladle },
        Job.Healer => new[] { Ware.Pestle }, Job.Priest => new[] { Ware.Censer }, Job.Scribe => new[] { Ware.Quill }, Job.Grocer => new[] { Ware.Scoop }, Job.Merchant => new[] { Ware.Ledger }, Job.Coachman => new[] { Ware.Whip }, _ => Array.Empty<Ware>()
    }).ToArray();
    /// <summary>The tools a trade is worked with, the first of them the one they cannot do without.</summary>
    public static Ware[] ToolsOf(Job job) => ToolsBy[(int)job];
    /// <summary>What newcomers may have learned where they come from. Nobody drove a coach there.</summary>
    public static readonly Livelihood[] Learned = All.Where(c => c.Job != Job.Coachman).ToArray();
    static readonly Livelihood?[] ByJob = Enum.GetValues<Job>().Select(j => All.FirstOrDefault(c => c.Job == j)).ToArray();
    public static Livelihood? Of(Job job) => ByJob[(int)job];
    /// <summary>What people call somebody of this trade. Guards, carters and warriors make nothing to sell, so they are in no list of livelihoods, but theirs is a trade all the same.</summary>
    public static string NameOf(Job job) => Of(job)?.Name ?? job switch { Job.None => "no trade", Job.Guard => "guard", Job.Carter => "carter", Job.Warrior => "warrior", _ => job.ToString().ToLowerInvariant() };
    /// <summary>The callings that make a thing.</summary>
    public static readonly Livelihood[][] Makers = Enum.GetValues<Ware>().Select(w => All.Where(c => c.Makes.Any(m => m.W == w) || c.Also.Any(m => m.W == w)).ToArray()).ToArray();

    /// <summary>What the first settlers remember things going for where they come from. Each market soon makes up its own mind: see <see cref="Market.Worth"/>.</summary>
    public static readonly int[] Remembered =
    {
        62, 74, 78, 52, 62, 125, 80, 32, 95, 85, 70, 85, 105, 330, 65, 430, 65, 270, 610,
        95, 220, 400, 32, 50, 90, 1000, 550, 140, 55, 60, 45, 160,
        360,
        360, 480, 430, 290, 480, 330, 330, 500, 360, 280, 330, 230, 300, 150, 360, 260, 340, 260, 140, 230, 200, 170, 150, 150, 110, 60, 330, 210, 430, 330, 18
    };
    /// <summary>How many days one grown person lives on one of it.</summary>
    public static readonly double[] Feeds = Of32(new[] { 0.85, 0.9, 1, 0.75, 1, 1.4, 1.2 });
    /// <summary>What is left of it a day later. Moths have wool.</summary>
    public static readonly double[] Lasts = Of32(new[] { 0.9988, 0.998, 0.8, 0.94, 0.85, 0.93, 0.996, 0.99, 1, 1, 1, 1, 1, 1, 1, 1, 0.998 }, 1);
    /// <summary>Kilograms, for whoever carries it.</summary>
    public static readonly double[] Weighs = Of32(new[] { 1.0, 1, 1, 1.5, 1, 1, 0.6, 1.5, 30, 12, 40, 15, 8, 3, 3, 120, 2, 3, 2, 6, 4, 1.5, 1, 0.3, 0.5, 40, 0, 0, 0, 0, 0, 0,
        1.5,
        2, 3, 3, 1.5, 1.5, 1.5, 2, 3, 2.5, 1, 1, 0.3, 1, 0.2, 1.5, 0.7, 1, 1, 1.5, 2, 2, 1.5, 0.2, 0.6, 0.3, 0.05, 1, 0.5, 1, 2, 3 });
    static double[] Of32(double[] some, double rest = 0) => Enumerable.Range(0, Wares).Select(i => i < some.Length ? some[i] : rest).ToArray();
    public static bool Service(Ware w) => w is >= Ware.Building and <= Ware.Writing;
    public static bool Food(Ware w) => w <= Ware.Cheese;
    /// <summary>Food a grocer deals in.</summary>
    public static bool Raw(Ware w) => w is Ware.Grain or Ware.Greens or Ware.Fish or Ware.Meat or Ware.Cheese;
}
