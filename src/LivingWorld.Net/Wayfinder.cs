using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>
/// The way a player's feet are sent when a spot is clicked: round the buildings, the town wall and deep water, and in and out by the doors, from what the whole neighbourhood is known to hold.
/// What is small and near, a tree or a fence, whoever walks goes round when they come to it.
/// </summary>
public static class Wayfinder
{
    /// <summary>How much room is left between the feet and a wall, and how wide a square of ground is looked at. Wider when it is far.</summary>
    const double Berth = 0.5, Square = 0.5;
    readonly record struct Building(Plot Place, Rooms Rooms)
    {
        public bool Holds(Point p, double more) { var h = Rooms.Here(Place, p, 0); foreach (var c in Rooms.Cells) if (Math.Abs(h.X - c.X) < 1 + more && Math.Abs(h.Z - c.Z) < 1 + more) return true; return false; }
        public Point Sill => Rooms.On(Place, Rooms.Door!.Value).At;
        public Point Step { get { var d = Rooms.Door!.Value; double turn = d.Face * Math.PI / 180; return Rooms.On(Place, new Stand(d.X + (float)Math.Sin(turn) * 1.2f, 0, d.Z + (float)Math.Cos(turn) * 1.2f, 0)).At; } }
    }
    static readonly Dictionary<Design, Rooms> _homes = new();

    /// <summary>The turnings from one spot to another, the last of them the spot itself. Only that if nothing is in between, or no way was found.</summary>
    public static List<Point> Way(Land land, Frame now, Point from, Point to) => Way(land, now, from, to, 25, Square) ?? Way(land, now, from, to, 120, 0.7) ?? new() { to };      // the gate of a town wall may be a long way round
    static List<Point>? Way(Land land, Frame now, Point from, Point to, double margin, double square)
    {
        double far = Map.Distance(from, to); margin += far * 0.2; double x0 = Math.Min(from.X, to.X) - margin, y0 = Math.Min(from.Y, to.Y) - margin, x1 = Math.Max(from.X, to.X) + margin, y1 = Math.Max(from.Y, to.Y) + margin;
        bool About(Point p) => p.X > x0 - 14 && p.X < x1 + 14 && p.Y > y0 - 14 && p.Y < y1 + 14;
        var all = new List<Building>();
        foreach (var h in now.Homes) if (h.Design.Drawn && About(h.Place.At)) { if (!_homes.TryGetValue(h.Design, out var rooms)) _homes[h.Design] = rooms = Rooms.Of(Architect.Draw(h.Design, out int shell), shell); all.Add(new(h.Place, rooms)); }
        foreach (var w in now.Works) if (w.Standing > 0 && About(w.Place.At) && Rooms.OfPlan(w.Plan) is { } rooms) all.Add(new(w.Place, rooms));
        Building? In(Point p) { foreach (var b in all) if (b.Rooms.Door != null && b.Holds(p, 0)) return b; return null; }
        var a = In(from); var z = In(to); if (a != null && a == z) return new() { to };
        Point start = a?.Step ?? from, end = z?.Step ?? to; var way = new List<Point>(); if (a is { } left) { way.Add(left.Sill); way.Add(left.Step); }

        double size = Math.Max(square, far / 160); int wide = (int)Math.Ceiling((x1 - x0) / size), high = (int)Math.Ceiling((y1 - y0) / size); var shut = new bool[wide * high];
        Point Middle(int c) => new(x0 + (c % wide + 0.5) * size, y0 + (c / wide + 0.5) * size);
        int At(Point p) => Math.Clamp((int)((p.X - x0) / size), 0, wide - 1) + wide * Math.Clamp((int)((p.Y - y0) / size), 0, high - 1);
        void Around(Point p, double r, Func<Point, bool> fills) { for (int y = Math.Max(0, (int)((p.Y - r - y0) / size)); y <= Math.Min(high - 1, (int)((p.Y + r - y0) / size)); y++) for (int x = Math.Max(0, (int)((p.X - r - x0) / size)); x <= Math.Min(wide - 1, (int)((p.X + r - x0) / size)); x++) if (!shut[y * wide + x] && fills(Middle(y * wide + x))) shut[y * wide + x] = true; }
        foreach (var b in all) Around(b.Place.At, 14, p => b.Holds(p, Berth));
        // Stalls, wells and notice boards, as large as they stand in the game (RealmMain.InTheWay).
        void Stands(Point at, double facing, double broad, double deep) { double sin = Math.Sin(facing), cos = Math.Cos(facing); Around(at, 2.5, p => { double dx = p.X - at.X, dy = p.Y - at.Y; return Math.Abs(dy * cos - dx * sin) < broad / 2 + Berth && Math.Abs(dx * cos + dy * sin) < deep / 2 + Berth; }); }
        foreach (var c in now.Counters) Stands(c.At, c.Facing, 2.3, 1.6); foreach (var w in now.Works) if (w.Standing > 0 && w.Plan is ("well" or "notice_board")) Stands(w.Place.At, w.Place.Facing, 1.8, w.Plan == "well" ? 1.7 : 0.4);
        foreach (var w in now.Wall) if (w.Raised > 0.3) { double half = Map.Distance(w.A, w.B) / 2; Around(Map.Between(w.A, w.B, 0.5), half + 1, p => TownPlan.FromLine(p, w.A, w.B) < Berth + size / 2); }
        // Not by the very brink of deep water either: a step over it is taken back.
        for (int c = 0; c < shut.Length; c++) if (land.KindAt(Middle(c)) is Terrain.Sea or Terrain.River && Protocol.Deep(land, now, Middle(c))) for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) if (c % wide + dx is var x && c / wide + dy is var y && x >= 0 && y >= 0 && x < wide && y < high) shut[y * wide + x] = true;

        bool Free(Point p, Point q) { int n = Math.Max(1, (int)Math.Ceiling(Map.Distance(p, q) / (size * 0.4))); for (int i = 1; i < n; i++) if (shut[At(Map.Between(p, q, (double)i / n))]) return false; return true; }
        if (!Free(start, end)) { if (Round() is not { } turns) return null; way.AddRange(turns); } else if (z != null) way.Add(end);
        if (z is { } into) { way.Add(into.Sill); } way.Add(to); return way;

        List<Point>? Round()
        {
            int s = Open(start), g = Open(end); if (s < 0 || g < 0) return null;
            var cost = new float[shut.Length]; Array.Fill(cost, float.MaxValue); var came = new int[shut.Length]; var open = new PriorityQueue<int, float>(); cost[s] = 0; came[s] = -1; open.Enqueue(s, 0);
            float Left(int c) { float dx = c % wide - g % wide, dy = c / wide - g / wide; return MathF.Sqrt(dx * dx + dy * dy); }
            while (open.TryDequeue(out int c, out float was))
            {
                if (c == g) break; if (was > cost[c] + Left(c) + 0.01f) continue; int cx = c % wide, cy = c / wide;
                for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
                {
                    int nx = cx + dx, ny = cy + dy; if (dx == 0 && dy == 0 || nx < 0 || ny < 0 || nx >= wide || ny >= high || shut[ny * wide + nx] || dx != 0 && dy != 0 && (shut[cy * wide + nx] || shut[ny * wide + cx])) continue;
                    float price = cost[c] + (dx != 0 && dy != 0 ? 1.414f : 1); int n = ny * wide + nx; if (price < cost[n]) { cost[n] = price; came[n] = c; open.Enqueue(n, price + Left(n)); }
                }
            }
            if (cost[g] == float.MaxValue) return null;
            var steps = new List<Point>(); for (int c = g; c >= 0; c = came[c]) steps.Add(Middle(c)); steps.Reverse(); if (z != null) steps.Add(end);
            // Straight on past every step that is not a turning.
            var turns = new List<Point>(); var here = start; for (int k = 0; k < steps.Count;) { int on = k; for (int j = steps.Count - 1; j > k; j--) if (Free(here, steps[j])) { on = j; break; } here = steps[on]; turns.Add(here); k = on + 1; }
            return turns;
        }
        // Whoever stands hard by a wall begins from the nearest ground that is open.
        int Open(Point p)
        {
            int c = At(p); if (!shut[c]) return c; int best = -1; double least = 3; int r = (int)Math.Ceiling(3 / size), cx = c % wide, cy = c / wide;
            for (int y = Math.Max(0, cy - r); y <= Math.Min(high - 1, cy + r); y++) for (int x = Math.Max(0, cx - r); x <= Math.Min(wide - 1, cx + r); x++) if (!shut[y * wide + x] && Map.Distance(Middle(y * wide + x), p) is var d && d < least) { least = d; best = y * wide + x; } return best;
        }
    }
}
