namespace LivingWorld.Sim;

/// <summary>A point in the one continuous world, in metres. Doubles stay exact to well under a millimetre at any size we need.</summary>
public readonly record struct Point(double X, double Y);

/// <summary>Where things are. There is one coordinate space: no zones, no instances and no loading borders.</summary>
public static class Map
{
    public const double WarbandMetresPerHour = 2400;
    public static readonly Point Market = new(0, 0), Mine = new(4800, 400), Camp = new(16000, 9000);
    public static readonly Point EastBridge = new(3500, 300), NorthBridge = new(0, 6000), Farms = new(-1800, -1600);
    public static readonly Point RoadEnd = new(0, 40000);      // where the carters trade

    public static Point Of(Site s) => s switch { Site.EastBridge => EastBridge, Site.NorthBridge => NorthBridge, Site.Farms => Farms, _ => Market };
    public static double Distance(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    public static Point Between(Point a, Point b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    /// <summary>Spreads numbered things evenly over a disc, like seeds in a sunflower.</summary>
    public static Point Scatter(int n, Point centre, double spacing)
    {
        double r = spacing * Math.Sqrt(n + 0.5), a = n * 2.399963229728653;
        return new(centre.X + r * Math.Cos(a), centre.Y + r * Math.Sin(a));
    }
}

public sealed partial class World
{
    const double WalkMetresPerHour = 5000;

    public Point HomeOf(Person p)
    {
        if (p.Side == Side.Trolls) return Map.Scatter(p.Id % 900, Map.Camp, 8);
        int house = Households[p.Household].House;
        return house >= 0 ? Map.Scatter(house, Map.Market, 15) : Map.Scatter(p.Household % 400, new(-900, 900), 6);   // tents by the west gate
    }

    Point WorkplaceOf(Person p) => p.Job switch
    {
        Job.Farmer => Map.Scatter(p.Id % 6000, Map.Farms, 24),
        Job.Woodcutter => Map.Scatter(p.Id % 1500, new(-600, 3000), 20),
        Job.Miner => Map.Scatter(p.Id % 200, Map.Mine, 5),
        Job.Guard => Map.Scatter(p.Id % 300, Map.Market, 50),
        _ => Map.Scatter(p.Id % 2500, Map.Market, 15)
    };

    Point Spot(Person p, Place place) => place switch
    {
        Place.Work => WorkplaceOf(p),
        Place.Market => Map.Scatter(p.Id % 700, Map.Market, 4),
        Place.Inn => Map.Scatter(p.Id % 60 * 41, Map.Market, 15),
        Place.Jail => new(60, 60),
        _ => HomeOf(p)
    };

    /// <summary>
    /// Where someone is, <paramref name="hourPart"/> (0 to 1) of the way through the last hour stepped.
    /// Works for everyone, seen or not, so a player who meets a person finds them exactly where their day put them.
    /// </summary>
    public Point PositionOf(Person p, double hourPart = 1)
    {
        if (p.Place == Place.Warband)
        {
            var b = Bands.FirstOrDefault(x => x.Members.Contains(p.Id));
            return b == null ? HomeOf(p) : PositionOf(b);
        }
        if (p.Place == Place.Road)
        {
            // Out and back along the north road, arriving home before midnight on the second day.
            double hours = (Day - p.TripStart) * 24 + Hour - 7 + hourPart, half = 20;
            double t = Math.Clamp(hours <= half ? hours / half : 2 - hours / half, 0, 1);
            return Map.Between(HomeOf(p), Map.RoadEnd, t);
        }
        Point from = p.LastPlace is Place.Road or Place.Warband ? HomeOf(p) : Spot(p, p.LastPlace), to = Spot(p, p.Place);
        double far = Map.Distance(from, to);
        return far < 1 ? to : Map.Between(from, to, Math.Min(1, hourPart * WalkMetresPerHour / far));
    }

    public Point PositionOf(Warband b)
    {
        double left = (double)b.HoursLeft / March(b.Target);
        return b.State switch
        {
            BandState.Marching => Map.Between(Map.Of(b.Target), Map.Camp, left),
            BandState.Returning => Map.Between(Map.Camp, Map.Of(b.Target), left),
            _ => Map.Of(b.Target)
        };
    }
}
