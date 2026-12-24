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
    /// <summary>The bearing of a spot from the market.</summary>
    public static double Bearing(Point p) => Math.Atan2(p.Y, p.X);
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

    /// <summary>
    /// Where numbered things lie that grew up round a place: tents, huts, fields. The first came near the middle and
    /// later ones where there was room, more on one side than another, never on a road or a landmark. The same number is
    /// always in the same spot, about <paramref name="spacing"/> from its neighbours.
    /// </summary>
    public static Point Scatter(int n, Point centre, double spacing) => Grown.At(n, centre, spacing);

    /// <summary>Somewhere within reach of a spot, always the same for the same number, and off any landmark.</summary>
    public static Point About(Point centre, double reach, int number)
    {
        Point at = centre;
        for (int i = 0; i < 6; i++)
        {
            double r = reach * Math.Sqrt(World.Own(number, i, 21)), a = 2 * Math.PI * World.Own(number, i, 22);
            at = new(centre.X + r * Math.Cos(a), centre.Y + r * Math.Sin(a));
            if (TownPlan.LandmarkAt(at, 1) == null) break;
        }
        return at;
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
        if (p.Side == Side.Trolls) return Map.About(Map.Scatter(p.Id % 130, Map.Camp, 12.5), 4.5, p.Id);      // each with their own fire
        int house = Households[p.Household].House;
        return house >= 0 ? PlotOf(Houses[house]).At : Map.Scatter(p.Household % 200, new(-330, -880), 5);   // tents outside the walls
    }

    Point WorkplaceOf(Person p) => p.ErrandDay == Day && p.Errand >= 0 ? HomeOf(People[p.Errand]) : p.ShopDay == Day && p.Shop >= 0 ? Shops[p.Shop].At : p.RoomDay == Day && p.Room >= 0 ? Premises[p.Room].At : p.Job switch
    {
        // Neighbours share a field and move over it as the day goes on. Crews fell a clearing and go on to the next.
        Job.Farmer => Map.About(Map.Scatter((p.Household * 7 + Season * 131) % 520, Map.Farms, 25), 13, p.Seed + Now / 3),
        Job.Woodcutter => Map.About(Map.Scatter((p.Id / 90 + (Day + p.Id / 90 * 5) / 12 * 17) % 160, Map.Forest, 27), 14, p.Seed + Now / 4),
        Job.Miner => Map.About(Map.Scatter(p.Id % 9, Map.Mine, 17), 8, p.Seed + Now / 4),
        Job.Guard => Beat(p),
        Job.Builder => p.BuildSite >= 0 ? Map.About(PlotOf(Houses[p.BuildSite]).At, 4, p.Id + Now / 2) : TownPlan.InsideWall(2 * Math.PI * Own(p.Id % 40, Day / 5, 23), 10),
        Job.Innkeeper => TownPlan.Plots[p.Id % TownPlan.InnPlots].At,
        _ => HomeOf(p)          // bakers, smiths and healers work from home
    };

    /// <summary>Where a guard is on their beat: a stretch of the wall, a gate, or the square. They move on every hour or two.</summary>
    Point Beat(Person p)
    {
        int leg = (Now + p.Id % 2) / 2;
        double where = Own(p.Seed, leg, 24);
        if (where < 0.3) return Map.About(KnotAt((int)(Own(p.Seed, leg, 25) * Knots.Length)), 4, p.Seed + leg);
        double bearing = Map.Bearing(TownPlan.Gates[p.Id % TownPlan.Gates.Length]) + (where < 0.55 ? 0 : (Own(p.Seed, leg, 26) - 0.5) * 1.2);
        return Map.About(TownPlan.InsideWall(bearing, 9), 2.5, p.Seed + leg);
    }

    Point Spot(Person p, Place place) => place switch
    {
        Place.Out => p.OutAt,
        Place.Visit => p.With >= 0 && People[p.With] is { Alive: true, Household: >= 0 } friend ? HomeOf(friend) : HomeOf(p),
        Place.Work => WorkplaceOf(p),
        Place.Market => StallOf(p) is { } stall ? Map.About(stall.Front, 1.9, p.Seed + Now) : Map.About(KnotAt(KnotToday(p)), 2.6, p.Seed + Now),
        Place.Inn => TownPlan.Plots[(int)(Own(p.Seed, Day, 28) * TownPlan.InnPlots)].At,
        Place.Jail => Map.About(new(20, -50), 5, p.Id),
        _ => HomeOf(p)
    };

    /// <summary>Out of sight inside a building once they have arrived.</summary>
    public static bool Indoors(Person p) => p.Side == Side.Town && (p.Place is Place.Home or Place.Visit or Place.Inn or Place.Jail
        || p.Place == Place.Work && p.Job is Job.Baker or Job.Smith or Job.Healer or Job.Innkeeper);

    /// <summary>The walk someone took in the last hour stepped, or null if they stayed put or are on the road.</summary>
    public List<Point>? WalkOf(Person p)
    {
        if (p.Place is Place.Road or Place.Warband) return null;
        Point from = p.LastPlace is Place.Road or Place.Warband ? HomeOf(p) : p.WasAt, to = Spot(p, p.Place);
        return Map.Distance(from, to) < 1 ? null : TownPlan.Route(from, to);
    }

    /// <summary>How fast someone walks, in metres an hour: their own pace, slower for the old and the very young.</summary>
    public double PaceOf(Person p) => Map.WalkMetresPerHour * (0.88 + 0.3 * p.Nature.Brisk) * (p.Side == Side.Town && p.AgeYears(Day) is < 10 or > 60 ? 0.8 : 1);

    /// <summary>The part of the hour just lived in which someone made a walk. When they set off is different every time, but all arrive within the hour.</summary>
    public (double Start, double Stop) WalkTime(Person p, double length)
    {
        double takes = Math.Min(1, length / PaceOf(p)), start = (1 - takes) * Own(p.Seed, Now, 14) * 0.95;
        return (start, start + takes);
    }

    /// <summary>How far along a walk they are.</summary>
    public double WalkedBy(Person p, double length, double hourPart)
    {
        var (start, stop) = WalkTime(p, length);
        return length * Math.Clamp((hourPart - start) / Math.Max(1e-9, stop - start), 0, 1);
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
            double t = RoadPart(p, hourPart, out _, out _);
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
