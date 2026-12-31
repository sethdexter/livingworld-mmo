namespace LivingWorld.Sim;

// The ground is known in squares of two metres, and a wall stands where it stands: a way that is free by the squares can still clip a corner. Here it is mended to the wall itself.
public sealed partial class Streets
{
    const double Berth = 0.35;
    /// <summary>Whether a straight step goes over the ground of a building, so much wider all round. Both ends are measured as the building is.</summary>
    static bool Over(in Pitch q, (double X, double Z) a, (double X, double Z) b, double more)
    {
        double from = 0, to = 1;
        bool Slab(double p, double d, double low, double high) { if (Math.Abs(d) < 1e-9) return p > low && p < high; double t0 = (low - p) / d, t1 = (high - p) / d; if (t0 > t1) (t0, t1) = (t1, t0); from = Math.Max(from, t0); to = Math.Min(to, t1); return true; }
        return Slab(a.X, b.X - a.X, q.X0 - more, q.X1 + more) && Slab(a.Z, b.Z - a.Z, q.Z0 - more, q.Z1 + more) && to - from > 1e-6;
    }
    /// <summary>The buildings a step may come near: those by any part of it.</summary>
    IEnumerable<Pitch> Beside(Point a, Point b)
    {
        var (ax, ay) = Square(a); var (bx, by) = Square(b); for (int x = Math.Min(ax, bx) - 1; x <= Math.Max(ax, bx) + 1; x++) for (int y = Math.Min(ay, by) - 1; y <= Math.Max(ay, by) + 1; y++) if (_pinned.TryGetValue((x, y), out var here)) foreach (var q in here) yield return q;
    }
    /// <summary>Whether a step goes in or out through the wall of a building, or right across one.</summary>
    public bool Walled(Point a, Point b, double more = 0.1)
    {
        foreach (var q in Beside(a, b)) { bool from = q.Covers(a), to = q.Covers(b); if (from != to || !from && Over(q, q.Of(a), q.Of(b), more)) return true; }
        return false;
    }
    static double Side(Point a, Point b, Point p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
    /// <summary>The same with elbow room, and the town's own wall besides. Where an end is hard by a building there is none to be had there.</summary>
    bool Blocked(Point a, Point b, double berth = Berth)
    {
        foreach (var q in Beside(a, b)) { bool from = q.Covers(a), to = q.Covers(b); if (from != to || !from && Over(q, q.Of(a), q.Of(b), q.Covers(a, berth) || q.Covers(b, berth) ? 0.02 : berth)) return true; }
        return Fenced(a, b);
    }
    bool Fenced(Point a, Point b) { foreach (var (c, d) in _wall) if (Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0) return true; return false; }
    /// <summary>The nearest open ground to a spot that lies within the walls of a building.</summary>
    public Point Outside(Point p, double within)
    {
        if (!OnPlot(p, within)) return p; Point best = p; double least = double.MaxValue;
        for (int x = -4; x <= 4; x++) for (int y = -4; y <= 4; y++) if (_field.At(new(p.X + 2 * x, p.Y + 2 * y)) is >= 0 and var c && _field.Cost[c] > 0 && _field.Middle(c) is var m && Map.Distance(m, p) is var d && d < least && !OnPlot(m, within)) (best, least) = (m, d);
        return best;
    }
    List<int>? Round(int from, int to)
    {
        var known = Rounds.GetOrCreateValue(this); if (known.TryGetValue((from, to), out var cells)) return cells;
        if (known.Count > 6000) known.Clear();
        return known[(from, to)] = _field.Way(from, to);
    }
    /// <summary>
    /// The same way, but round every building it would have cut across, and through the middle of a gate. A step there is no such way for stays as it was, and then it is <paramref name="shut"/>:
    /// what it leads to is walled in on all sides, or lies within the walls of somebody's house.
    /// </summary>
    public List<Point> Skirt(List<Point> way, ref bool shut)
    {
        way = Parted(way); for (int i = way.Count - 2; i > 0; i--) if (OnPlot(way[i], 0.1)) way.RemoveAt(i);       // the middle of a square may lie within a wall
        var round = new List<Point> { way[0] };
        for (int i = 1; i < way.Count; i++)
        {
            Point a = way[i - 1], b = way[i]; if (!Knows(a) || !Knows(b) || OnPlot(a) || !Blocked(a, b)) { round.Add(b); continue; }
            // Square by square, and then straight on past every turn that need not be made.
            int from = _field.Near(a), to = _field.Near(b); if (from < 0 || to < 0 || OnPlot(b) || (from == to ? new List<int> { from } : Round(from, to)) is not { } cells) { shut = true; Corners(a, b, round, 5); continue; }
            var turns = cells.Select(_field.Middle).ToList(); for (int k = 0; k < _wall.Count; k++) Gate(turns, _wall[k].B, _wall[(k + 1) % _wall.Count].A); turns.Add(b); var here = a;
            for (int k = 0; k < turns.Count;) { int far = -1; foreach (double berth in new[] { Berth, 0.2, 0.02 }) for (int j = Math.Min(turns.Count - 1, k + 20); far < 0 && j >= k; j--) if (!Blocked(here, turns[j], berth)) far = j; if (far < 0) Corners(here, turns[far = k], round, 2); else round.Add(turns[far]); here = turns[far]; k = far + 1; }
        }
        return round;
    }
    /// <summary>The same way with a point where it comes into what is known here and where it leaves it again: a road may come from far off in one line.</summary>
    List<Point> Parted(List<Point> way)
    {
        var all = new List<Point> { way[0] }; double reach = _half - 4;
        for (int i = 1; i < way.Count; i++)
        {
            Point a = way[i - 1], b = way[i]; double dx = b.X - a.X, dy = b.Y - a.Y, fx = a.X - Centre.X, fy = a.Y - Centre.Y, l = dx * dx + dy * dy, m = fx * dx + fy * dy, root = m * m - l * (fx * fx + fy * fy - reach * reach);
            if (l > 1 && root > 0) foreach (double k in new[] { (-m - Math.Sqrt(root)) / l, (-m + Math.Sqrt(root)) / l }) if (k is > 0 and < 1) all.Add(Map.Between(a, b, k));
            all.Add(b);
        }
        return all;
    }
    /// <summary>How far to one side of a way there is room to walk: as far as they would, or half of it, or less.</summary>
    public double Room(List<Point> way, double across)
    {
        double all = TownPlan.Length(way);
        for (; Math.Abs(across) > 0.1; across /= 2) if (Free()) return across;
        return 0;
        bool Free()
        {
            double gone = 0;
            for (int i = 1; i < way.Count; i++)
            {
                Point a = way[i - 1], b = way[i]; double length = Map.Distance(a, b); int parts = Math.Max(1, (int)Math.Ceiling(length / 4)); if (length < 0.01 || !Knows(a) && !Knows(b)) { gone += length; continue; }
                Point Off(double k) { double side = across * Math.Clamp(Math.Min(gone + k * length, all - gone - k * length) / 8, 0, 1) / length; return new(a.X + (b.X - a.X) * k - (b.Y - a.Y) * side, a.Y + (b.Y - a.Y) * k + (b.X - a.X) * side); }
                for (int k = 0; k < parts; k++) { double k0 = (double)k / parts, k1 = (k + 1.0) / parts; if (Fenced(Off(k0), Off(k1)) || Walled(Off(k0), Off(k1)) && !Walled(Map.Between(a, b, k0), Map.Between(a, b, k1), 0)) return false; }
                gone += length;
            }
            return true;
        }
    }
    /// <summary>Where there is no way by the squares, as over a brook nobody has bridged: straight on, but by the corners of whatever building is in between.</summary>
    void Corners(Point a, Point b, List<Point> round, int deep)
    {
        foreach (var q in deep > 0 ? Beside(a, b).Distinct() : Array.Empty<Pitch>())
        {
            if (q.Covers(a, 0.1) || q.Covers(b, 0.1) || !Over(q, q.Of(a), q.Of(b), 0.1)) continue; var p = q;
            var c = new[] { p.On(q.X0 - Berth, q.Z0 - Berth), p.On(q.X1 + Berth, q.Z0 - Berth), p.On(q.X1 + Berth, q.Z1 + Berth), p.On(q.X0 - Berth, q.Z1 + Berth) };
            bool Clear(Point u, Point v) => !Over(p, p.Of(u), p.Of(v), 0.1); List<Point>? best = null; double least = double.MaxValue;
            for (int i = 0; i < 4; i++) foreach (int k in new[] { 0, 1, 3 }) { var by = k == 0 ? new List<Point> { c[i] } : new List<Point> { c[i], c[(i + k) % 4] }; if (!Clear(a, by[0]) || !Clear(by[^1], b)) continue; double length = Map.Distance(a, by[0]) + Map.Distance(by[0], by[^1]) + Map.Distance(by[^1], b); if (length < least) { least = length; best = by; } }
            if (best == null) continue; var at = a; foreach (var turn in best.Append(b)) { Corners(at, turn, round, deep - 1); at = turn; } return;
        }
        round.Add(b);
    }
    /// <summary>Where a way goes through a gate, the two steps on either side of it are straight before its middle.</summary>
    static void Gate(List<Point> turns, Point a, Point b)
    {
        double gap = Map.Distance(a, b); if (gap is < 1 or > 12) return; double ux = (b.X - a.X) / gap, uy = (b.Y - a.Y) / gap; var m = Map.Between(a, b, 0.5); Point p = new(m.X - ux * gap, m.Y - uy * gap), q = new(m.X + ux * gap, m.Y + uy * gap);
        for (int k = 1; k < turns.Count; k++)
            if (Side(p, q, turns[k - 1]) is var was && Side(p, q, turns[k]) is var now && was * now <= 0 && was != now && Map.Distance(turns[k], m) < gap / 2 + 3) { double way = was > 0 ? 1 : -1; Point Off(double d) => new(m.X - uy * d, m.Y + ux * d); turns.InsertRange(k, new[] { Off(1.5 * way), Off(-1.5 * way) }); k += 2; }
    }
}
