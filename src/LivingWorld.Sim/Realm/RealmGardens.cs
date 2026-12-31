namespace LivingWorld.Sim;

/// <summary>A piece of dug ground near a house, where somebody grows greens. All of it in square metres.</summary>
public sealed class Garden
{
    public Point At; public double Facing;
    /// <summary>How much is dug, and how much of that is planted.</summary>
    public double Size, Sown;
    /// <summary>How far on the plants are, from just sown to bearing, and how much strength the ground has. Greens take it out, and dung puts it back.</summary>
    public double Grown, Heart = 0.8;
    /// <summary>What stands ready to be picked, and the last day anybody worked there.</summary>
    public double Ripe; public int Worked, Watered = -10;
    /// <summary>The most one garden ever is, and how far apart the middles of two must lie for that.</summary>
    public const double Most = 700, Apart = 27;
}

public sealed partial class Family
{
    public Garden? Garden;
    /// <summary>Barrow loads of dung and scraps on the heap behind the house, from whatever beasts stand there and what the household throws out.</summary>
    public double Dung;
    internal int NoGround = -1;
}

/// <summary>
/// Kitchen gardens. Whoever lives by greens, or grows some in spare hours, needs ground near the house, plants to set in it, and something to feed it with.
/// It gives what it gives: a big garden badly dunged brings less than a small one behind a byre.
/// </summary>
public sealed partial class Realm
{
    readonly List<Garden> _gardens = new();
    /// <summary>What a day gets done: ground dug, ground planted, dung carried out, and greens picked and weeded round. And how much ground one of the last year's plants sets.</summary>
    const double DigsADay = 45, SetsADay = 260, LoadsADay = 9, PicksADay = 16, EachPlants = 30;
    /// <summary>What a load of dung does for the ground, and what each of the greens takes out of it.</summary>
    const double LoadFeeds = 14, GreensTake = 0.4;

    static double Bears(int season) => season switch { 0 => 0.010, 1 => 0.018, 2 => 0.017, _ => 0.003 };
    double SoilAt(Point p) => Land.At(p) is >= 0 and var c ? 0.3 + Land.Soil[c] / 255.0 : 0;

    bool Diggable(Settlement s, Point p, Garden? own)
    {
        if (Land.At(p) is not (>= 0 and var c) || Land.Kind[c] is Terrain.Sea or Terrain.River or Terrain.Brook or Terrain.Rock || Land.Soil[c] < 50 || Land.Trees[c] > 60 || Tread.At(p) > Path) return false;
        if (s.Wall is { } wall) foreach (var run in wall.Runs) if (Off(p, run.A, run.B) < 9) return false;
        foreach (var g in _gardens) if (g != own && Map.Distance(g.At, p) < Garden.Apart) return false;
        if (_steads.Count > 0 && BuiltNear(p, OffBuilt)) return false;
        return s.Streets.Open(p) && !s.Streets.OnPlot(p, 9) && Map.Distance(p, s.Centre) > s.Streets.SquareAt(Math.Atan2(p.Y - s.Centre.Y, p.X - s.Centre.X)) + 12 && !OnField(p, 12) && !Works.Any(w => w.Plan is not ("wall" or "bridge") && Map.Distance(w.Place.At, p) < 16);
    }
    /// <summary>Looks round the house for ground to dig: near, and good.</summary>
    Garden? Ground(Family f, Settlement s)
    {
        if (f.Garden != null) return f.Garden; if (f.NoGround >= 0 && Day - f.NoGround < 25) return null;
        var home = HomeOf(f); Point? best = null; double most = 0, turn = 2 * Math.PI * Own(f.Id, 1, 101);
        for (int i = 0; i < 72; i++)
        {
            double far = 14 + 7 * (i / 8) + 9 * Own(f.Id, i, 102), a = turn + i * Math.PI / 4 + 0.7 * Own(f.Id, i, 103); var p = new Point(home.X + far * Math.Cos(a), home.Y + far * Math.Sin(a)); double worth = SoilAt(p) * (1 - far / 260); if (worth <= most || !Diggable(s, p, null)) continue; most = worth; best = p;
        }
        if (best is not { } at) { f.NoGround = Day; return null; }
        _gardens.Add(f.Garden = new Garden { At = at, Facing = Math.Atan2(home.Y - at.Y, home.X - at.X), Worked = Day }); return f.Garden;
    }
    void LeaveGarden(Family f) { if (f.Garden is not { } g) return; _gardens.Remove(g); f.Garden = null; }

    /// <summary>What a garden would give one pair of hands in a day, beside a full day's picking in high summer.</summary>
    double GardenGives(Family f) => (Season == 3 ? 0.25 : Season == 0 ? 0.8 : 1.25) * (f.Garden is { } g ? 0.35 + 0.65 * Math.Min(1, g.Heart) : 0.85);

    /// <summary>A day in the garden: planting while it is time, dung on the beds, picking what is ripe, and more ground dug when that leaves hours over.</summary>
    bool Tends(Soul p, Family f, Settlement s)
    {
        if (f.Stock[(int)Ware.Greens] > 60 || Ground(f, s) is not { } g) return false;
        double hand = Hand(p, f, Job.Gardener) * Tired(Map.Distance(HomeOf(f), g.At), 1), left = hand; var m = s.Market;
        if (g.Size < 1) Dig(0.6);
        if (Season <= 1 && g.Sown < g.Size - 1 && left > 0.02)
        {
            // Last year's roots and seed if they have any, or what grows wild.
            if (f.Stock[(int)Ware.Greens] < 1 && GroundFor(s, Wild.Greens, f.Id) is { } wild) { f.Stock[(int)Ware.Greens] += (float)WildStock.Take(Wild.Greens, wild.Stretch, 3); left -= 0.2 * hand; }
            double part = Math.Min(Math.Min(g.Size - g.Sown, Math.Max(0, left) * SetsADay), f.Stock[(int)Ware.Greens] * EachPlants); if (part > 0) { g.Grown *= g.Sown / (g.Sown + part); g.Sown += part; left -= part / SetsADay; f.Stock[(int)Ware.Greens] = (float)Math.Max(0, f.Stock[(int)Ware.Greens] - part / EachPlants); }
        }
        if (f.Dung >= 1 && g.Heart < 1.05 && left > 0.02) { double loads = Math.Min(Math.Min(f.Dung, left * LoadsADay), (1.1 - g.Heart) * g.Size / LoadFeeds); if (loads > 0) { f.Dung -= loads; g.Heart += loads * LoadFeeds / g.Size; left -= loads / LoadsADay; } }
        double picked = Math.Min(g.Ripe, Math.Max(0, left) * PicksADay); if (picked > 0) { g.Ripe -= picked; left -= picked / PicksADay; f.Stock[(int)Ware.Greens] += (float)picked; m.MadeToday[(int)Ware.Greens] += picked; }
        // Digging is for when there is nothing better to do there, and only as much as they could keep.
        if (left > 0.25 * hand && Season != 3 && g.Size < Garden.Most && g.Sown >= g.Size - 1) Dig(1);
        if (left > hand * 0.9) return false;
        g.Worked = Day; m.WorkedToday++; WearTool(f, Job.Gardener); Learn(p, Job.Gardener); p.Doing = Doing.Work; p.Acting = Job.Gardener; p.AtHome = false; p.At = Near(g.At, Math.Min(12, Math.Sqrt(g.Size) / 2.2), p.Id + Day); return true;
        void Dig(double part) { double dug = Math.Min(Garden.Most - g.Size, left * part * DigsADay); if (dug <= 0) return; g.Heart = (g.Heart * g.Size + 0.8 * dug) / (g.Size + dug); g.Size += dug; left -= dug / DigsADay; }
    }

    /// <summary>Everything grows, and what nobody picks goes over. Weeds take a garden nobody comes to.</summary>
    void GardensGrow()
    {
        foreach (var f in Families)
        {
            if (f.Gone) { LeaveGarden(f); continue; }
            f.Dung = Math.Min(HeapHolds(f), f.Dung + Mucks(f) + 0.05 * (Yard(f) + 1.5 * (f.Trip == null ? f.Oxen : 0)) + 0.012 * f.Members.Count); if (f.Garden is not { } g) continue; var s = Places[f.Place];
            if (Day - g.Worked > World.DaysPerYear || Day % 20 == f.Id % 20 && (!Diggable(s, g.At, g) || Map.Distance(HomeOf(f), g.At) > 260)) { LeaveGarden(f); continue; }
            if (DayOfYear == 0) g.Sown *= 0.25;          // what comes up again by itself
            Grows(g);
        }
        foreach (var x in _benches) if (x.Plot is { } own) { if (DayOfYear == 0) own.Sown *= 0.25; Grows(own); }
        void Grows(Garden g)
        {
            g.Grown = Math.Min(1, g.Grown + 1 / 22.0); double kept = Day - g.Worked <= 6 ? 1 : 0.4;
            double bears = g.Sown * Bears(Season) * g.Grown * SoilAt(g.At) * g.Heart * kept * (Day - g.Watered <= 2 ? 1.2 : 1) * (0.6 + 0.4 * Sky.Kind(Options.Seed, g.At, Year)); g.Ripe = g.Ripe * 0.96 + bears; if (g.Size > 0) g.Heart = Math.Clamp(g.Heart - bears * GreensTake / g.Size + 0.0004, 0.3, 1.2);
        }
    }
}
