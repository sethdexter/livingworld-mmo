namespace LivingWorld.Sim;

/// <summary>A stretch of wall. Raised runs from 0, staked out, to 1, whole. Kind is 0 for a palisade, 1 for a stone wall, 2 for a side of a keep.</summary>
public readonly record struct WallRun(Point A, Point B, float Raised, byte Kind);
/// <summary>A way through a wall, 5 m wide, facing out.</summary>
public readonly record struct Gate(Point At, double Facing, bool Stone);

/// <summary>A wall, of stone where there is rock to quarry and of stakes where not, round what stood when it was begun. Its line follows the houses, and its gates are where people were walking.</summary>
public sealed class Rampart
{
    public const double Wide = 5;
    public readonly List<Point> Line = new(); public readonly List<(Point A, Point B)> Runs = new(); public readonly List<Gate> Gates = new();
    public Structure Works = null!; public int Inside;
    public bool Stone; public readonly List<(Point A, Point B)> Keep = new();   // a great stone wall has a keep, which makes it a castle
    public bool Whole => Works.Done;
    public double Metres => Runs.Concat(Keep).Sum(r => Map.Distance(r.A, r.B));
    public bool Within(Point p)
    {
        bool odd = false; for (int i = 0, k = Line.Count - 1; i < Line.Count; k = i++) { var (a, b) = (Line[i], Line[k]); if (a.Y > p.Y != b.Y > p.Y && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) odd = !odd; }
        return odd;
    }

    internal static Rampart? Around(Settlement s, Land land, Treading tread)
    {
        var w = new Rampart { Stone = s.Lie.Rock != null }; var corners = new List<Point>(); Point c = s.Centre;
        foreach (var p in s.Streets.Built) foreach (var (x, z) in new[] { (p.X0, p.Z0), (p.X1, p.Z0), (p.X0, p.Z1), (p.X1, p.Z1) }) corners.Add(p.On(x, z));
        for (int i = 0; i < 12; i++) { double a = i * Math.PI / 6, r = s.Streets.SquareAt(a) + 4; corners.Add(new(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a))); }
        foreach (var p in s.Streets.Hand) if (Map.Distance(p, c) < s.Streets.Reach + 25) corners.Add(p);          // what somebody has built at the edge is taken in too
        if (corners.Count < 20) return null;
        // How far everything reaches each way, and from that the line that goes round it at a little distance.
        const int Ways = 48; var reach = new double[Ways]; for (int i = 0; i < Ways; i++) { double a = 2 * Math.PI * i / Ways; reach[i] = corners.Max(p => (p.X - c.X) * Math.Cos(a) + (p.Y - c.Y) * Math.Sin(a)) + 8; }
        int seed = s.Id * 97 + s.Streets.Built.Count; double turn = 2 * Math.PI * World.Own(seed, 1, 92);
        for (double a = 0; a < 2 * Math.PI - 0.12;)
        {
            double b = a + turn, r = double.MaxValue; for (int i = 0; i < Ways; i++) { double cos = Math.Cos(2 * Math.PI * i / Ways - b); if (cos > 0.15) r = Math.Min(r, reach[i] / cos); }
            r += 5 * World.Own(seed, w.Line.Count, 93); w.Line.Add(new(c.X + r * Math.Cos(b), c.Y + r * Math.Sin(b))); a += 0.17 + 0.2 * World.Own(seed, w.Line.Count, 94);
        }
        // Gates where the ground is most worn.
        double all = 0; for (int i = 0; i < w.Line.Count; i++) all += Map.Distance(w.Line[i], w.Line[(i + 1) % w.Line.Count]);
        var ring = w.Line.Append(w.Line[0]).ToList(); var worn = new List<(double At, double Worn)>();
        for (double at = 6; at < all - 6; at += 2) { var p = TownPlan.Along(ring, at); if (land.Wet(p) || w.Line.Exists(q => Map.Distance(p, q) < 4)) continue; worn.Add((at, tread.At(p) + 0.5 * tread.At(TownPlan.Along(ring, at - 2)) + 0.5 * tread.At(TownPlan.Along(ring, at + 2)))); }
        var gates = new List<double>(); int most = 2 + (int)(all / 170);
        // A gate is put where people can walk on in to the well: not where houses stand across the way and the well is twice as far on foot as it looks. Only if that leaves fewer than two is a gate put anywhere.
        bool LeadsIn(double at)
        {
            var p = TownPlan.Along(ring, at); double far = Map.Distance(p, c); if (far < 12) return true;
            var way = s.Streets.WayToWell(Map.Between(p, c, 3 / far), 0); double walked = 0; for (int i = 1; i < way.Count; i++) walked += Map.Distance(way[i - 1], way[i]);
            return way.Count > 1 && Map.Distance(way[^1], c) < 12 && walked <= 2 * far + 10;
        }
        for (int pass = 0; pass < 2 && gates.Count < 2; pass++)
            foreach (var (at, how) in worn.OrderByDescending(x => x.Worn)) { if (gates.Count >= most || gates.Count > 1 && how < 0.12) break; if (gates.All(g => Math.Min(Math.Abs(g - at), all - Math.Abs(g - at)) > 38) && (pass == 1 || LeadsIn(at))) gates.Add(at); }
        if (gates.Count == 0) return null;
        double done = 0;
        for (int i = 0; i < w.Line.Count; i++)
        {
            Point p = ring[i], q = ring[i + 1]; double len = Map.Distance(p, q), from = 0; var cuts = gates.Where(g => g >= done && g < done + len).Select(g => g - done).OrderBy(g => g).ToList(); cuts.Add(len + Wide / 2);
            foreach (double g in cuts)
            {
                double to = Math.Min(len, g - Wide / 2);
                if (to - from > 0.5) { int parts = Math.Max(1, (int)Math.Round((to - from) / 4)); for (int k = 0; k < parts; k++) { Point u = Map.Between(p, q, (from + (to - from) * k / parts) / len), v = Map.Between(p, q, (from + (to - from) * (k + 1) / parts) / len); if (!land.Wet(Map.Between(u, v, 0.5))) w.Runs.Add((u, v)); } }
                if (g < len) { var at = Map.Between(p, q, g / len); double f = Math.Atan2(q.Y - p.Y, q.X - p.X) - Math.PI / 2; if ((at.X - c.X) * Math.Cos(f) + (at.Y - c.Y) * Math.Sin(f) < 0) f += Math.PI; w.Gates.Add(new Gate(at, f, w.Stone)); }
                from = g + Wide / 2;
            }
            done += len;
        }
        w.Inside = s.Streets.Built.Count;
        if (w.Stone && w.Inside >= 30)
        {
            // Just inside the line where it is farthest from the gates: the line keeps 8 m off every house, so there is room.
            var at = w.Line.Select(p => Map.Between(p, c, 5.5 / Map.Distance(p, c))).Where(p => !land.Wet(p)).OrderByDescending(p => w.Gates.Min(g => Map.Distance(g.At, p))).Cast<Point?>().FirstOrDefault();
            if (at is { } k) { var four = new[] { new Point(k.X - 4, k.Y - 4), new Point(k.X + 4, k.Y - 4), new Point(k.X + 4, k.Y + 4), new Point(k.X - 4, k.Y + 4) }; for (int i = 0; i < 4; i++) w.Keep.Add((four[i], four[(i + 1) % 4])); }
        }
        return w;
    }
}
