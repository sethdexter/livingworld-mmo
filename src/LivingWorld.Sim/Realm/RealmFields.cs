namespace LivingWorld.Sim;

/// <summary>A strip of ploughland, from one end of a shared field to the other, and whoever holds it.</summary>
public sealed partial class Croft
{
    /// <summary>What a strip of <see cref="Size"/> 1 is, in square metres.</summary>
    public const double Acre = 504;
    /// <summary>What a year asks of a farmer for so much land: days to plough and sow it alone, and days to bring it in; and what it gives.</summary>
    public const double SowDays = 5.8, ReapDays = 6, Yields = 285;
    /// <summary>Who works it, or -1 when nobody does.</summary>
    public int Family = -1;
    /// <summary>The played person's land it belongs to, if it does. Then no family has it.</summary>
    public Holding? Holder { get; internal set; }
    public bool Free => Family < 0 && Holder == null;
    public Common In = null!; internal int K;
    public double Soil, Sown, Tended, Reaped;
    /// <summary>How much strength is left in the ground. Corn takes it out, and a year of grass and grazing puts it back.</summary>
    public double Heart = 1;
    /// <summary>For how many springs nobody has ploughed it.</summary>
    public int Idle { get; internal set; }
    /// <summary>Days of work left to fell, grub up and burn what grew here before the plough can go in.</summary>
    public double Rough { get; internal set; }
    /// <summary>How much of it people have walked bare. Nobody ploughs, sows or weeds that part.</summary>
    public double Worn { get; internal set; }
    /// <summary>More of it is path than field, and nobody would keep it.</summary>
    public bool Trodden => Worn > 0.6;
    public double Care => Sown * (0.75 + 0.25 * Math.Min(1, Tended / 3));
    public bool Tired => Heart < 0.7;
    public Point At { get; private set; }
    /// <summary>What there is of it to plough: the part that is worn bare does not count.</summary>
    public double Size { get; private set; }
    public double Facing => In.Facing;
    /// <summary>Its four corners, in order.</summary>
    public Point[] Edge { get; private set; } = Array.Empty<Point>();
    /// <summary>How long it is along the furrows, and how broad across them.</summary>
    public (double Along, double Across) Spread { get { var (a, b) = (In.Line(K), In.Line(K + 1)); return (Math.Max(a.B, b.B) - Math.Min(a.A, b.A), In.Broad); } }
    internal void Measure()
    {
        var (a, b) = (In.Line(K), In.Line(K + 1)); double y = K * In.Broad, z = y + In.Broad; Size = In.Broad * (a.B - a.A + b.B - b.A) / 2 / Acre * (1 - Worn);
        At = In.On((a.A + a.B + b.A + b.B) / 4, (y + z) / 2); Edge = new[] { In.On(a.A, y), In.On(a.B, y), In.On(b.B, z), In.On(b.A, z) };
    }
}

/// <summary>
/// An open field that several families plough together. It grows strip by strip as one or another of them needs more land, so
/// what each holds lies mixed with what the others hold, and it ends where water, stone, a wall, a road or the next field does.
/// </summary>
public sealed class Common
{
    public int Id; public Point At; public double Facing;
    /// <summary>How broad a strip is here.</summary>
    public double Broad = 5;
    /// <summary>In order across the furrows, from the first line to the last.</summary>
    public readonly List<Croft> Strips = new();
    // The lines between strips, the first being number Low, each from A to B along the furrows. Neighbours share them.
    internal readonly List<(double A, double B)> Lines = new(); internal int Low; internal double Long = 28; internal int Most = 20;
    /// <summary>How many plough here in a day of spring, as it has been lately, and who has today.</summary>
    internal double Ploughs; internal readonly HashSet<int> Today = new();
    internal bool ShutLow, ShutHigh; internal double Reach;
    internal (double A, double B) Line(int k) => Lines[k - Low];
    public Point On(double along, double across) { var (s, c) = Math.SinCos(Facing); return new(At.X + along * c - across * s, At.Y + along * s + across * c); }
    public (double Along, double Across) Local(Point p) { var (s, c) = Math.SinCos(Facing); double x = p.X - At.X, y = p.Y - At.Y; return (x * c + y * s, y * c - x * s); }
    /// <summary>Whether a spot is on the field, or within about so many metres of it.</summary>
    public bool Covers(Point p, double more = 0)
    {
        if (Lines.Count < 2 || Map.Distance(p, At) > Reach + more) return false; var (x, y) = Local(p); double at = y / Broad - Low, last = Lines.Count - 1; if (at * Broad < -more || (at - last) * Broad > more) return false;
        at = Math.Clamp(at, 0, last); int i = Math.Min((int)at, Lines.Count - 2); double t = at - i; var (l, r) = (Lines[i], Lines[i + 1]); return x > l.A + (r.A - l.A) * t - more && x < l.B + (r.B - l.B) * t + more;
    }
    Point[]? _edge;
    /// <summary>The outline, in order round the field.</summary>
    public Point[] Edge => _edge ??= Enumerable.Range(0, Lines.Count).Select(i => On(Lines[i].B, (Low + i) * Broad)).Concat(Enumerable.Range(0, Lines.Count).Reverse().Select(i => On(Lines[i].A, (Low + i) * Broad))).ToArray();
    internal void Measure()
    {
        foreach (var x in Strips) x.Measure(); _edge = null; Reach = 0;
        for (int i = 0; i < Lines.Count; i++) { double y = (Low + i) * Broad, a = Math.Max(Math.Abs(Lines[i].A), Math.Abs(Lines[i].B)); Reach = Math.Max(Reach, Math.Sqrt(a * a + y * y) + 1); }
    }
}

/// <summary>Taking land under the plough, together.</summary>
public sealed partial class Realm
{
    /// <summary>The open fields, each shared by whoever has strips in it.</summary>
    public readonly List<Common> Commons = new(); int _commons;
    IEnumerable<Common> CommonsNear(Point p, double within) { foreach (var c in Commons) if (Map.Distance(c.At, p) < c.Reach + within) yield return c; }
    bool OnField(Point p, double within = 0) { foreach (var c in Commons) if (c.Covers(p, within)) return true; return false; }

    /// <summary>How trodden a way must be before nobody would plough it up, and the shortest furrow worth turning a team for.</summary>
    public const double Path = 0.45; const double Shortest = 10, Bank = 6;
    /// <summary>Whether a spot could go under the plough: dry, not stony or poor, and nobody's house, wall, way or field.</summary>
    bool Ploughable(Point p, Common? own, List<Common> about, List<House> homes, List<Settlement> walled)
    {
        int c = Land.At(p); if (c < 0 || Land.Kind[c] is Terrain.Sea or Terrain.River or Terrain.Brook or Terrain.Rock || Land.Soil[c] < 50 || Tread.At(p) > Path) return false;
        if (_steads.Count > 0 && BuiltNear(p, OffBuilt)) return false;
        foreach (var q in about) if (q != own && q.Covers(p)) return false;
        foreach (var g in _gardens) if (Map.Distance(g.At, p) < 15) return false;
        // The banks of a stream are too wet for corn.
        for (int i = 0; i < 4; i++) if (Land.Wet(new(p.X + (i < 2 ? Bank : -Bank), p.Y + (i % 2 == 0 ? Bank : -Bank)))) return false;
        foreach (var h in homes) if (h.Pitch.Covers(p, 7)) return false;
        foreach (var s in walled) { if (s.Wall!.Within(p)) return false; foreach (var run in s.Wall.Runs) if (Off(p, run.A, run.B) < 3) return false; }
        foreach (var w in Works) if (w.Plan != "wall" && w.Plan != "bridge" && Map.Distance(w.Place.At, p) < 11) return false;
        return true;
    }
    static double Off(Point p, Point a, Point b) { double x = b.X - a.X, y = b.Y - a.Y, t = Math.Clamp(((p.X - a.X) * x + (p.Y - a.Y) * y) / Math.Max(1e-9, x * x + y * y), 0, 1); return Map.Distance(p, new(a.X + x * t, a.Y + y * t)); }
    (List<Common>, List<House>, List<Settlement>) Round(Point p) => (CommonsNear(p, 130).ToList(), Houses.Where(h => !h.Gone && Map.Distance(h.Pitch.Middle, p) < 150).ToList(), Places.Where(s => s.Living && s.Wall != null && Map.Distance(s.Centre, p) < s.Streets.Reach + 220).ToList());
    static double Lumpy(Point p, double size, int which)
    {
        double x = p.X / size, y = p.Y / size; int i = (int)Math.Floor(x), k = (int)Math.Floor(y); x -= i; y -= k; x = x * x * (3 - 2 * x); y = y * y * (3 - 2 * y);
        return (Own(i, k, which) * (1 - x) + Own(i + 1, k, which) * x) * (1 - y) + (Own(i, k + 1, which) * (1 - x) + Own(i + 1, k + 1, which) * x) * y;
    }


    /// <summary>
    /// Follows a furrow both ways from a spot to where the plough has to turn. If another field lies a little further on, it goes on to meet it.
    /// Null if it would be too short to be worth it.
    /// </summary>
    (double A, double B)? Furrow(Common x, int k, double from, double back, double on, int side, Common? own = null)
    {
        own ??= x;
        var (about, homes, walled) = Round(x.On(from, k * x.Broad)); double y = k * x.Broad, half = side * x.Broad / 2;
        bool Good(double at) => Ploughable(x.On(at, y), own, about, homes, walled) && (side == 0 || Ploughable(x.On(at, y - half), own, about, homes, walled));
        if (!Good(from)) return null; double a = Run(-1, back), b = Run(1, on); return b - a < Shortest ? null : (a, b);
        double Run(int way, double goal)
        {
            double at = from; const double Step = 0.5; while (way * (goal - at) > 0) { if (!Good(at + way * Step)) return at; at += way * Step; }
            for (double more = Step; more <= 16; more += Step) if (!Good(at + way * more)) { var p = x.On(at + way * more, y); return about.Exists(q => q != own && q.Covers(p, 0.3)) ? at + way * (more - Step) : at; }
            return at;
        }
    }

    /// <summary>One more strip at one side of a field, if there is ground for it.</summary>
    Croft? Append(Common x, bool high) { if (Draws(x, high) is not { } strip) return null; Break(strip); return strip; }
    /// <summary>Marks the strip out on the ground, with nothing cleared yet. A field that is only a sketch of one that is there names that one, so as not to be in its own way.</summary>
    Croft? Draws(Common x, bool high, Common? own = null)
    {
        if (high ? x.ShutHigh : x.ShutLow) return null; int k = high ? x.Low + x.Lines.Count : x.Low - 1; var (a, b) = high ? x.Lines[^1] : x.Lines[0];
        // The ends wander a little from one strip to the next, as the ground and the ploughman have it.
        double Drift(int n) => 6.4 * (Own(x.Id * 131 + k, n, 26) - 0.5);
        double mid = (a + b) / 2, back = Math.Clamp(a + Drift(1), mid - x.Long * 1.2, mid - 6.4), on = Math.Clamp(b + Drift(2), mid + 6.4, mid + x.Long * 1.2);
        (double A, double B)? line = null; foreach (double t in new[] { 0.5, 0.25, 0.75 }) if ((line = Furrow(x, k, a + (b - a) * t, back, on, high ? 1 : -1, own)) != null) break;
        if (line is not { } l || l.A > b - 4 || l.B < a + 4) { if (high) x.ShutHigh = true; else x.ShutLow = true; return null; }
        var strip = new Croft { In = x, K = high ? k - 1 : k };
        if (high) { x.Lines.Add(l); x.Strips.Add(strip); } else { x.Lines.Insert(0, l); x.Low--; x.Strips.Insert(0, strip); }
        // A corner of the field beyond may stick in between two furrows that both miss it. Then the new one stops short of it.
        for (x.Measure(); Pokes(x, own) is { } p; x.Measure())
        {
            var (along, _) = x.Local(p); int i = high ? x.Lines.Count - 1 : 0; l = x.Lines[i]; if (along > (l.A + l.B) / 2) l.B = Math.Min(l.B - 2, along - 1); else l.A = Math.Max(l.A + 2, along + 1);
            if (l.B - l.A >= Shortest) { x.Lines[i] = l; continue; }
            if (high) { x.Lines.RemoveAt(i); x.Strips.RemoveAt(x.Strips.Count - 1); x.ShutHigh = true; } else { x.Lines.RemoveAt(0); x.Strips.RemoveAt(0); x.Low++; x.ShutLow = true; }
            x.Measure(); return null;
        }
        return strip;
    }
    /// <summary>A corner of another field that lies inside this one, or of this one inside another.</summary>
    Point? Pokes(Common x, Common? own = null)
    {
        foreach (var o in CommonsNear(x.At, x.Reach)) if (o != x && o != own) { foreach (var p in o.Edge) if (x.Covers(p, -1)) return p; foreach (var p in x.Edge) if (o.Covers(p, -1)) return p; }
        return null;
    }
    /// <summary>How many logs a day a pair of hands gets down, with the stumps out and the brush burnt.</summary>
    const double LogsADay = 6;
    /// <summary>Works at clearing a strip with so many days to give. Returns what is left of them. Half the wood is worth carting home.</summary>
    double Grub(Croft x, double days, Family f)
    {
        double part = Math.Min(x.Rough, days); if (part <= 0) return days;
        x.Rough -= part; if (x.Rough < 0.05) x.Rough = 0; f.Stock[(int)Ware.Log] += (float)(part * LogsADay * 0.5); return days - part;
    }
    /// <summary>What grows there will have to come down before anything is sown, and the soil is what it is.</summary>
    void Break(Croft x)
    {
        double soil = 0, logs = 0; const int N = 5; var (a, b) = (x.In.Line(x.K), x.In.Line(x.K + 1)); double y = (x.K + 0.5) * x.In.Broad;
        for (int i = 0; i < N; i++) { double t = (i + 0.5) / N; int c = Land.At(x.In.On((a.A + b.A) / 2 + ((a.B + b.B) - (a.A + b.A)) / 2 * t, y)); if (c < 0) continue; soil += Land.Soil[c] / 255.0; if (Land.Trees[c] > 0) logs += Land.Fell(c, 40); }
        x.Rough = logs / N * x.Size * Croft.Acre / (Land.Cell * Land.Cell) / LogsADay; x.Soil = 0.3 + soil / N; Fields.Add(x);
    }

    /// <summary>
    /// A family that needs more land takes a strip. Best is one that somebody has let go, or the next one in a field where others plough already, since a
    /// team and a plough shared between several get over the ground quicker. Failing that they break new ground, against a field that is there if they can.
    /// </summary>
    Croft? Clear(Family f, Settlement s)
    {
        double most = double.MinValue; Func<Croft?>? take = null;
        void Think(double worth, Func<Croft?> how) { if (worth > most) { most = worth; take = how; } }
        double Worth(Point at) { int c = Land.At(at); return c < 0 ? -9999 : (0.3 + Land.Soil[c] / 255.0) * 1100 - Map.Distance(at, s.Centre) * 1.1 - Land.Trees[c] / 255.0 * 800; }
        var near = CommonsNear(s.Centre, 1600).ToList();
        foreach (var x in near)
        {
            // What it is worth not to plough alone, and to have one's strips where one is anyway.
            double team = 260 * Math.Min(1, Pulls(x, f) / FullTeam) + (x.Strips.Exists(q => q.Family == f.Id) ? 60 : 0) + 90 * _rng.Unit();
            foreach (var q in x.Strips) if (q.Free && !q.Trodden) { Think(Worth(q.At) + team + 200 * (q.Heart - 0.6) + 150, () => q); }
            if (x.Strips.Count >= x.Most) continue;
            foreach (bool high in new[] { false, true }) if (!(high ? x.ShutHigh : x.ShutLow)) { var (a, b) = high ? x.Lines[^1] : x.Lines[0]; Think(Worth(x.On((a + b) / 2, (high ? x.Low + x.Lines.Count - 0.5 : x.Low - 0.5) * x.Broad)) + team, () => Append(x, high)); }
        }
        for (int i = 0; i < 40; i++)
        {
            Point at; double facing; bool joins = near.Count > 0 && i % 4 != 0;
            if (joins)
            {
                // Along the side or the end of a field that is there, so that no ground is wasted between them.
                var x = near[_rng.Next(near.Count)]; var edge = x.Edge; int e = _rng.Next(edge.Length); Point p = edge[e], q = edge[(e + 1 + _rng.Next(Math.Min(5, edge.Length - 1))) % edge.Length]; double d = Map.Distance(p, q); if (d < 4) continue;
                double nx = (q.Y - p.Y) / d, ny = -(q.X - p.X) / d; var m = Map.Between(p, q, 0.5); if (x.Covers(new(m.X + nx * 3, m.Y + ny * 3))) (nx, ny) = (-nx, -ny);
                at = new(m.X + nx * 0.6, m.Y + ny * 0.6); for (int n = 0; n < 12 && x.Covers(at); n++) at = new(at.X + nx * 0.7, at.Y + ny * 0.7); facing = Math.Atan2(q.Y - p.Y, q.X - p.X);
            }
            else { double r = s.Streets.Reach + 14 + 900 * _rng.Unit() * _rng.Unit() * (1 + i / 12), a = 2 * Math.PI * _rng.Unit(); at = new(s.Centre.X + r * Math.Cos(a), s.Centre.Y + r * Math.Sin(a)); facing = AlongTheSlope(at, 2 * Math.PI * _rng.Unit()); }
            double far = Map.Distance(at, s.Centre); if (far < s.Streets.Reach + 8 || Places.Any(o => o != s && o.Living && Map.Distance(o.Centre, at) < o.Streets.Reach + 30)) continue;
            double worth = Worth(at) + (joins ? 60 : 0) + 260 * Math.Min(1, Strong(f) / FullTeam); if (worth > most) Think(worth, () => Begin(at, facing));
        }
        for (int tries = 0; take != null && tries < 6; tries++)
        {
            if (take() is { } x) { x.Family = f.Id; x.Idle = 0; x.Sown = 0; f.Fields.Add(x); s.Lie.FarField = 0.8 * s.Lie.FarField + 0.2 * Map.Distance(x.At, s.Centre); return x; }
            // No room there after all. They look along the other fields before they give it up.
            var left = near.Where(x => x.Strips.Count < x.Most && !(x.ShutLow && x.ShutHigh)).OrderByDescending(x => Worth(x.At)).FirstOrDefault(); if (left == null) break; take = () => Append(left, !left.ShutHigh);
        }
        s.Lie.FarField = Math.Max(s.Lie.FarField, 0.8 * s.Lie.FarField + 600); return null;
    }
    Croft? Begin(Point at, double facing)
    {
        if (Lays(at, facing) is not { } n) return null; var (x, strip) = n; Break(strip); _commons++; Commons.Add(x);
        // Whoever ploughs beside it takes the ends of their furrows up to the new one.
        foreach (var o in CommonsNear(at, 60).ToList()) if (o != x) Meet(o);
        return strip;
    }
    /// <summary>A new field of one strip as it would lie here, not yet broken. Null if there is no room.</summary>
    (Common Field, Croft Strip)? Lays(Point at, double facing)
    {
        int key = (int)(at.X * 7 + at.Y * 13); var x = new Common { Id = _commons, At = at, Facing = facing, Broad = 3.9 + 2.5 * Own(key, 1, 27), Long = 18.4 + 18.4 * Own(key, 2, 27), Most = 8 + (int)(26 * Own(key, 3, 27)) };
        if (Furrow(x, 0, 0, -x.Long, x.Long, 0) is not { } first) return null; x.Lines.Add(first); x.Measure();
        return (Draws(x, true) ?? Draws(x, false)) is { } strip ? (x, strip) : null;
    }
    /// <summary>Takes the ends of the furrows on to another field that lies just beyond them.</summary>
    void Meet(Common x)
    {
        for (int i = 0; i < x.Lines.Count; i++) { var (a, b) = x.Lines[i]; if (b - a > 2 * x.Long * 1.5) continue; if (Furrow(x, x.Low + i, (a + b) / 2, a, b, 0) is { } l && l.A <= a && l.B >= b && (l.A < a || l.B > b)) { x.Lines[i] = l; x.Measure(); if (Pokes(x) != null) { x.Lines[i] = (a, b); x.Measure(); } } }
    }

    /// <summary>
    /// A land kept from when a strip took twice the ground. Every strip there is cut in two along its length, which gives two of the size it had, so
    /// the nearest fields hold what lay in all of them and still join as they did. The furthest go back to grass. True if there was anything to do.
    /// </summary>
    internal bool HalveStrips()
    {
        var old = Commons.Where(c => c.Strips.Sum(q => { var (a, b) = (c.Line(q.K), c.Line(q.K + 1)); return c.Broad * (a.B - a.A + b.B - b.A) / 2 / Croft.Acre; }) > c.Strips.Sum(q => q.Size / (1 - q.Worn)) * 1.5).ToList(); if (old.Count == 0) return false;
        int PlaceOf(Common c) => c.Strips.Find(q => q.Family >= 0) is { } q ? Families[q.Family].Place : -1;
        Fields.RemoveAll(q => old.Contains(q.In)); Commons.RemoveAll(old.Contains);
        foreach (var fields in old.GroupBy(PlaceOf))
        {
            // Where somebody played holds a strip, it stays theirs where it is.
            var near = fields.OrderBy(c => c.Strips.Exists(q => q.Holder != null) ? 0 : 1).ThenBy(c => fields.Key < 0 ? 0 : Map.Distance(c.At, Places[fields.Key].Centre)).ToList();
            var left = near.SelectMany(c => c.Strips).Where(q => q.Family >= 0).ToList(); var laid = new HashSet<Croft>(); var held = left.ToList(); double lacks = held.Sum(q => q.Size); int more = 0;
            // Near strips may be longer than the far ones were. Once the village has as much as it had, nobody who has a strip already gets another.
            bool Takes(Croft q) { if (!laid.Add(q)) return false; if (lacks > 0 || !held.Exists(o => o != q && o.Family == q.Family && laid.Contains(o))) return true; Families[q.Family].Fields.Remove(q); return false; }
            Croft? Furthest() { while (left.Count > 0) { var q = left[^1]; left.RemoveAt(left.Count - 1); if (Takes(q)) return q; } return null; }
            foreach (var c in near)
            {
                var (was, lines) = (c.Strips.ToList(), c.Lines.ToList()); c.Strips.Clear(); c.Lines.Clear(); c.Lines.Add(lines[0]); c.Low *= 2; c.Broad /= 2; c.Most *= 2;
                for (int i = 0; i < was.Count; i++)
                {
                    var (l, m) = (lines[i], lines[i + 1]); c.Lines.Add(((l.A + m.A) / 2, (l.B + m.B) / 2)); c.Lines.Add(m); var (own, soil) = (was[i], was[i].Soil);
                    for (int half = 0; half < 2; half++)
                    {
                        var q = half == 0 && !own.Free && (own.Holder != null || Takes(own)) ? own : Furthest();
                        // Near strips may be shorter than the far ones were. Then some households get one more, so that together they have as much.
                        if (q == null && lacks > 0 && held.Count > 0) { var o = held[more++ % held.Count]; q = new Croft { Family = o.Family, Soil = o.Soil, Sown = o.Sown, Tended = o.Tended, Reaped = o.Reaped, Heart = o.Heart, Rough = o.Rough }; Families[o.Family].Fields.Add(q); }
                        q ??= new Croft { Soil = soil, Idle = 3 }; q.In = c; q.K = c.Low + c.Strips.Count; c.Strips.Add(q); var (x, y) = (c.Lines[^(3 - half)], c.Lines[^(2 - half)]); if (q.Family >= 0) lacks -= c.Broad * (x.B - x.A + y.B - y.A) / 2 / Croft.Acre;
                    }
                }
                while (c.Strips.Count > 0 && c.Strips[^1].Free) { c.Strips.RemoveAt(c.Strips.Count - 1); c.Lines.RemoveAt(c.Lines.Count - 1); }
                while (c.Strips.Count > 0 && c.Strips[0].Free) { c.Strips.RemoveAt(0); c.Lines.RemoveAt(0); c.Low++; }
                if (c.Strips.Count == 0) continue; c.Measure(); Commons.Add(c); Fields.AddRange(c.Strips);
            }
        }
        return true;
    }

    double AlongTheSlope(Point p, double orElse)
    {
        float H(double dx, double dy) => Land.At(new(p.X + dx, p.Y + dy)) is >= 0 and var c ? Land.Height[c] : 0;
        double x = H(40, 0) - H(-40, 0), y = H(0, 40) - H(0, -40); return x * x + y * y < 1e-6 ? orElse : Math.Atan2(y, x) + Math.PI / 2;
    }
    /// <summary>A family lets a strip go. It lies there for whoever wants it.</summary>
    void GiveUp(Croft x) { if (x.Family >= 0) Families[x.Family].Fields.Remove(x); x.Holder?.Books.Fields.Remove(x); x.Holder = null; x.Family = -1; x.Sown = x.Reaped = x.Tended = 0; x.Idle = 0; }
    /// <summary>In spring it shows what has been left. Strips nobody has worked for years at the side of a field go back to grass.</summary>
    void Neglect()
    {
        foreach (var x in Fields) if (x.Sown <= 0) { x.Idle++; if (!x.Free && x.Idle >= 2) GiveUp(x); } else x.Idle = 0;
        foreach (var x in Fields) if (x.Family >= 0 && x.Trodden) GiveUp(x);
        foreach (var x in Commons.ToList())
        {
            bool any = false;
            while (x.Strips.Count > 0 && x.Strips[^1] is { Free: true, Idle: >= 3 } last) { Fields.Remove(last); x.Strips.RemoveAt(x.Strips.Count - 1); x.Lines.RemoveAt(x.Lines.Count - 1); any = true; }
            while (x.Strips.Count > 0 && x.Strips[0] is { Free: true, Idle: >= 3 } first) { Fields.Remove(first); x.Strips.RemoveAt(0); x.Lines.RemoveAt(0); x.Low++; any = true; }
            x.ShutLow = x.ShutHigh = false; if (x.Strips.Count == 0) Commons.Remove(x); else if (any) x.Measure();
        }
    }
    /// <summary>Looks how much of every strip has been walked bare. Where people stop going it can be ploughed again.</summary>
    void Trample()
    {
        foreach (var x in Fields)
        {
            var e = x.Edge; int along = Math.Max(2, (int)(x.Spread.Along / Treading.Fine)), across = Math.Max(2, (int)Math.Ceiling(x.Spread.Across / Treading.Fine)), bare = 0;
            for (int i = 0; i < along; i++) for (int k = 0; k < across; k++) if (Tread.At(Map.Between(Map.Between(e[0], e[1], (i + 0.5) / along), Map.Between(e[3], e[2], (i + 0.5) / along), (k + 0.5) / across)) > Path) bare++;
            // A little is always left, so that nothing divides by a strip of no size.
            double worn = Math.Min(0.9, (double)bare / (along * across)); if (worn == x.Worn) continue; double had = x.Size; x.Worn = worn; x.Measure();
            // What comes back from under a path has nothing sown on it.
            if (x.Size > had) x.Sown *= had / x.Size;
        }
    }
    /// <summary>What a year has done to the ground.</summary>
    static void Spend(Croft x) => x.Heart = x.Sown > 0.3 ? Math.Max(0.4, x.Heart - 0.15) : Math.Min(1.1, x.Heart + 0.3);

    /// <summary>Somebody else has need of a spot. The field draws back from it, and whoever worked that ground is paid for what they lose.</summary>
    void MakeWay(Settlement s, Point p, double clear)
    {
        // A field whose end runs at a slant is nearer than its furrows say: what counts is how far its edge is.
        bool Close(Common x) { var e = x.Edge; for (int i = 0; i < e.Length; i++) if (Off(p, e[i], e[(i + 1) % e.Length]) < clear) return true; return false; }
        foreach (var x in CommonsNear(p, clear).ToList())
        {
            if (!x.Covers(p, clear) && !Close(x)) continue; var (along, across) = x.Local(p); var had = x.Strips.ToDictionary(q => q, q => q.Size); double before = 0, after = 0; var hit = new List<int>();
            for (int i = 0; i < x.Lines.Count; i++) { var (a, b) = x.Lines[i]; if (Math.Abs((x.Low + i) * x.Broad - across) > clear + x.Broad || a > along + clear || b < along - clear) continue; hit.Add(i); before += Math.Max(0, along - clear - a); after += Math.Max(0, b - along - clear); }
            if (hit.Count == 0) continue; var dead = new HashSet<int>();
            foreach (int i in hit) { var (a, b) = x.Lines[i]; if (before >= after) b = along - clear; else a = along + clear; x.Lines[i] = (Math.Min(a, b), b); if (b - a < Shortest) dead.Add(i); }
            var parts = new List<Common>(); Common? now = null;
            for (int i = 0; i < x.Strips.Count; i++)
            {
                var q = x.Strips[i]; if (dead.Contains(i) || dead.Contains(i + 1)) { now = null; continue; }
                if (now == null) { now = parts.Count == 0 ? new Common { Id = x.Id } : new Common { Id = _commons++ }; now.At = x.At; now.Facing = x.Facing; now.Broad = x.Broad; now.Long = x.Long; now.Most = x.Most; now.Low = x.Low + i; now.Lines.Add(x.Lines[i]); parts.Add(now); }
                now.Lines.Add(x.Lines[i + 1]); now.Strips.Add(q);
            }
            Commons.Remove(x);
            foreach (var c in parts) { foreach (var q in c.Strips) q.In = c; c.Measure(); Commons.Add(c); }
            foreach (var (q, size) in had)
            {
                bool left = parts.Contains(q.In); double lost = left ? size - q.Size : size; if (!q.Free && lost > 0.001) { long pay = Math.Min(s.Treasury, (long)(600 * lost * s.Market.Level)); s.Treasury -= pay; if (q.Holder != null) q.Holder.Keeper.Pay(pay); else Families[q.Family].Coins += pay; }
                if (!left) { GiveUp(q); Fields.Remove(q); }
            }
        }
    }
}
