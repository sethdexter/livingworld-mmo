namespace LivingWorld.Sim;

/// <summary>A point in the one continuous world, in metres. Doubles stay exact to well under a millimetre at any size we need.</summary>
public readonly record struct Point(double X, double Y);

/// <summary>
/// Where things are. There is one coordinate space: no zones, no instances and no loading borders.
/// The town sits in the lowlands inside the bend of a river. Timber is north of it and ore is east, each over a bridge.
/// </summary>
public static class Map
{
    /// <summary>
    /// How far people get in one game hour. At 15 real minutes to the hour (a six-hour day) this is a brisk walk of
    /// 3.3 metres a second, so local distances have to fit inside it.
    /// </summary>
    public const double WalkMetresPerHour = 3000, WarbandMetresPerHour = 1100;

    public const double RiverNorth = 1150, RiverEast = 1250;
    public static readonly Point Market = new(0, 0), Mine = new(1750, 150), Forest = new(0, 1650), Farms = new(-1050, -900), Camp = new(6000, 3400);
    public static readonly Point NorthBridge = new(0, RiverNorth), EastBridge = new(RiverEast, 0);
    public static readonly Point RoadEnd = new(0, 14000);      // where the carters trade
    public static readonly Point EastGate = new(TownPlan.WallRadius + 25, 0);
    /// <summary>
    /// Where settlers work what they gather: a sawyers' yard at the edge of the woods just over the north bridge, and
    /// a masons' yard beside the old quarry, a field of rock south of the mine road just over the east bridge.
    /// </summary>
    public static readonly Point WoodYard = new(26, 1236), Quarry = new(1425, -115), QuarryYard = new(1343, -62);
    public const double YardRadius = 11, QuarryRadius = 72;

    public static Point Of(Site s) => s switch { Site.EastBridge => EastBridge, Site.NorthBridge => NorthBridge, Site.Farms => new(-350, -900), _ => EastGate };
    public static double Distance(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    public static Point Between(Point a, Point b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    static bool OverRiver(Point p) => p.Y > RiverNorth || p.X > RiverEast;
    /// <summary>The bridge someone must use, if the river lies between two places.</summary>
    public static Point? BridgeBetween(Point a, Point b)
    {
        if (OverRiver(a) == OverRiver(b)) return null;
        var far = OverRiver(a) ? a : b;
        return far.X > RiverEast ? EastBridge : NorthBridge;
    }

    /// <summary>Spreads numbered things evenly over a disc, like seeds in a sunflower.</summary>
    public static Point Scatter(int n, Point centre, double spacing)
    {
        double r = spacing * Math.Sqrt(n + 0.5), a = n * 2.399963229728653;
        return new(centre.X + r * Math.Cos(a), centre.Y + r * Math.Sin(a));
    }

    /// <summary>The way a warband takes from the camp.</summary>
    public static List<Point> MarchRoute(Site s) => s switch
    {
        Site.Town => new() { Camp, EastBridge, EastGate },
        Site.Farms => new() { Camp, EastBridge, new(700, -800), Of(Site.Farms) },
        _ => new() { Camp, Of(s) }
    };
}

public sealed partial class World
{
    public Plot PlotOf(House h) => TownPlan.Plots[(h.Id + TownPlan.InnPlots) % TownPlan.Plots.Length];

    public Point HomeOf(Person p)
    {
        if (p.Side == Side.Trolls) return Map.Scatter(p.Id % 900, Map.Camp, 5);
        int house = Households[p.Household].House;
        return house >= 0 ? PlotOf(Houses[house]).At : Map.Scatter(p.Household % 200, new(-330, -880), 5);   // tents outside the walls
    }

    Point WorkplaceOf(Person p) => p.ErrandDay == Day && p.Errand >= 0 ? HomeOf(People[p.Errand]) : p.ShopDay == Day && p.Shop >= 0 ? Shops[p.Shop].At : p.RoomDay == Day && p.Room >= 0 ? Premises[p.Room].At : p.Job switch
    {
        Job.Farmer => Map.Scatter(p.Id % 6000, Map.Farms, 7.5),
        Job.Woodcutter => Map.Scatter(p.Id % 1500, Map.Forest, 9),
        Job.Miner => Map.Scatter(p.Id % 200, Map.Mine, 4),
        Job.Guard => p.Id % 3 == 0 ? Map.Scatter(p.Id % 40, Map.Market, 8) : TownPlan.Polar(TownPlan.WallRadius - 8, p.Id % 360 * Math.PI / 180),
        Job.Builder => p.BuildSite >= 0 ? PlotOf(Houses[p.BuildSite]).At : TownPlan.Polar(TownPlan.WallRadius - 10, p.Id % 120 * Math.PI / 60),
        Job.Innkeeper => TownPlan.Plots[p.Id % TownPlan.InnPlots].At,
        _ => HomeOf(p)          // bakers, smiths and healers work from home
    };

    Point Spot(Person p, Place place) => place switch
    {
        Place.Work => WorkplaceOf(p),
        Place.Market => Map.Scatter(p.Id % 230, Map.Market, 3.6),
        Place.Inn => TownPlan.Plots[(p.Id + Day) % TownPlan.InnPlots].At,
        Place.Jail => new(20, -50),
        _ => HomeOf(p)
    };

    /// <summary>Out of sight inside a building once they have arrived.</summary>
    public static bool Indoors(Person p) => p.Side == Side.Town && (p.Place is Place.Home or Place.Inn or Place.Jail
        || p.Place == Place.Work && p.Job is Job.Baker or Job.Smith or Job.Healer or Job.Innkeeper);

    /// <summary>The walk someone took in the last hour stepped, or null if they stayed put or are on the road.</summary>
    public List<Point>? WalkOf(Person p)
    {
        if (p.Place is Place.Road or Place.Warband) return null;
        Point from = p.LastPlace is Place.Road or Place.Warband ? HomeOf(p) : Spot(p, p.LastPlace), to = Spot(p, p.Place);
        return Map.Distance(from, to) < 1 ? null : TownPlan.Route(from, to);
    }

    /// <summary>How far along a walk they are. People set off at slightly different times but all arrive within the hour.</summary>
    public static double WalkedBy(Person p, double length, double hourPart)
    {
        double needs = length / Map.WalkMetresPerHour;
        double delay = Math.Max(0, 1 - needs) * (p.Id * 0.61803398875 % 1) * 0.7;
        return Math.Clamp((hourPart - delay) * Math.Max(Map.WalkMetresPerHour, length), 0, length);
    }

    /// <summary>
    /// Where someone is, <paramref name="hourPart"/> (0 to 1) of the way through the last hour stepped.
    /// Works for everyone, seen or not, so a player who meets a person finds them exactly where their day put them.
    /// </summary>
    public Point PositionOf(Person p, double hourPart = 1)
    {
        if (p.Place == Place.Warband)
        {
            var b = Bands.FirstOrDefault(x => x.Members.Contains(p.Id));
            return b == null ? HomeOf(p) : PositionOf(b, hourPart);
        }
        if (p.Place == Place.Road)
        {
            // Out and back along the north road, arriving home before midnight on the second day.
            double hours = (Day - p.TripStart) * 24 + Hour - 7 + hourPart, half = 20;
            double t = Math.Clamp(hours <= half ? hours / half : 2 - hours / half, 0, 1);
            var road = TownPlan.Route(HomeOf(p), Map.RoadEnd);
            return TownPlan.Along(road, TownPlan.Length(road) * t);
        }
        var walk = WalkOf(p);
        return walk == null ? Spot(p, p.Place) : TownPlan.Along(walk, WalkedBy(p, TownPlan.Length(walk), hourPart));
    }

    public Point PositionOf(Warband b, double hourPart = 1)
    {
        var road = Map.MarchRoute(b.Target);
        double length = TownPlan.Length(road), left = Math.Clamp((b.HoursLeft + 1 - hourPart) / March(b.Target), 0, 1);
        return b.State switch
        {
            BandState.Marching => TownPlan.Along(road, length * (1 - left)),
            BandState.Returning => TownPlan.Along(road, length * left),
            _ => Map.Of(b.Target)
        };
    }
}
