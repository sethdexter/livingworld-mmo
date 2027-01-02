namespace LivingWorld.Sim;

/// <summary>
/// The ground of one settlement: what stands on it, how people get about between, and where the next house goes. Nobody
/// lays out streets. Families build against each other round the well, and the lanes are what must be left open.
/// </summary>
public sealed partial class Streets
{
    const int Fine = Treading.Fine;
    /// <summary>How near two houses may stand; the ground before a front that nobody may build on; and the furthest anybody is made to go round a new house.</summary>
    const double Gap = 1.2, Forecourt = 2.6; const int GoesRound = 70;

    readonly Land _land; readonly Treading _tread; readonly int _seed;
    public Point Centre { get; }
    Grid _field = null!; bool[] _solid = null!; int[]? _toWell; int _half;
    readonly List<Pitch> _all = new();
    readonly Dictionary<Point, Pitch> _plotAt = new();
    readonly Dictionary<(int, int), List<Pitch>> _pinned = new();
    readonly Dictionary<(int, int), List<Point>?> _known = new();
    /// <summary>The squares a way round went by, kept as long as <see cref="_known"/> is: most are asked for over and over.</summary>
    // Beside the streets and not in them, so that a kept land is saved as before.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Streets, Dictionary<(int, int), List<int>?>> Rounds = new();

    /// <summary>How far from the well the furthest building stands.</summary>
    public double Reach { get; private set; } = 20;
    public IReadOnlyList<Pitch> Built => _all;
    /// <summary>True when something has been built since the ground was last thought over.</summary>
    public bool Changed { get; private set; }

    public Streets(Land land, Treading tread, Point centre, int seed)
    {
        _land = land; _tread = tread; _seed = seed;
        // On a corner of the wear cells, so that both know the same squares.
        Centre = new(Math.Round(centre.X / Fine) * Fine, Math.Round(centre.Y / Fine) * Fine);
        Spread(120);
    }

    void Spread(int half)
    {
        _half = half; int side = 2 * half / Fine;
        _field = new Grid(side, side, Fine, Centre.X - half, Centre.Y - half); _solid = new bool[side * side];
        for (int c = 0; c < _solid.Length; c++) _solid[c] = _land.KindAt(_field.Middle(c)) is Terrain.Sea or Terrain.River;
        foreach (var pitch in _all) foreach (int c in CellsOf(pitch)) _solid[c] = true;
        _floor = new bool[side * side];
        foreach (var p in _hand) if (_field.At(p) is >= 0 and var c) { _solid[c] = true; if (_floors.Contains(p)) _floor[c] = true; }
        foreach (var (a, b) in _shut) _field.SetShut(_field.At(a), _field.At(b), true);
        var gateways = Gateways(); foreach (var (a, b) in _wall) Stakes(a, b, gateways);
        Think();
    }

    List<Point> _hand = new();
    /// <summary>The squares somebody has built on by hand. People go round them, and nobody builds there.</summary>
    public IReadOnlyList<Point> Hand => _hand;
    internal void SetHand(List<Point> cells) => SetHand(cells, null, null);
    /// <summary>
    /// The same, where whoever built has said where the walls are: on those squares people walk, since a floor stops nobody, and between
    /// each pair of squares that lie side by side a wall stands that nobody steps through. The squares are taken ground all the same.
    /// </summary>
    internal void SetHand(List<Point> cells, IEnumerable<Point>? floors, IEnumerable<(Point A, Point B)>? shut)
    {
        _hand = cells; _floors = floors == null ? new() : new(floors); _shut = shut?.ToList() ?? new(); Spread(_half);
    }
    HashSet<Point> _floors = new(); List<(Point A, Point B)> _shut = new(); bool[] _floor = Array.Empty<bool>();
    /// <summary>True if something stands on the cell that feet cannot cross. A floor somebody has laid is taken ground, and walked over.</summary>
    bool Stands(int c) => _solid[c] && !(c < _floor.Length && _floor[c]);     // a land kept from before floors has none until its ground is next spread
    /// <summary>The cell of a household's door, or -1 if it lies off this ground.</summary>
    internal int DoorCell(Point home) => _field.At(Door(home));
    /// <summary>How far every cell is from the well as things stand.</summary>
    internal int[] WellFlow => _toWell!;
    /// <summary>How far a door is from the well by a reckoning of the whole ground, in metres felt; no way at all is infinitely far, and off this ground is not a number.</summary>
    internal double Felt(int[] far, int cell)
    {
        if (cell < 0) return double.NaN; int best = far[cell], w = _field.W;
        // A door that has itself been built over is reckoned from the open ground beside it.
        if (best == int.MaxValue && _solid[cell]) for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { int cx = cell % w + x, cy = cell / w + y; if (cx >= 0 && cy >= 0 && cx < w && cy < w && far[cy * w + cx] < best) best = far[cy * w + cx]; }
        return best == int.MaxValue ? double.PositiveInfinity : best * Fine / 100.0;
    }
    /// <summary>Reckons the ground as it would be without some of what has been built by hand, or with more of it, and hands that reckoning on.</summary>
    internal T Supposing<T>(IEnumerable<Point> cells, bool gone, Func<int[], T> then, IEnumerable<(Point A, Point B)>? walls = null)
    {
        var changed = new List<(int, ushort)>(); var edges = new List<(int, int, bool)>();
        // Walls between squares: gone with the rest, or put up between squares that are otherwise left to walk on.
        if (walls != null) foreach (var (a, b) in walls) { int ca = _field.At(a), cb = _field.At(b); if (ca < 0 || cb < 0) continue; bool was = _field.Shut(ca, cb); if (was == !gone || !_field.SetShut(ca, cb, !gone)) continue; edges.Add((ca, cb, was)); }
        foreach (var p in cells)
        {
            int c = _field.At(p); if (c < 0) continue;
            if (gone) { if (_field.Cost[c] == 0 && _hand.Contains(p) && !OnPlot(p) && _land.KindAt(p) is not (Terrain.Sea or Terrain.River)) { changed.Add((c, 0)); _field.Cost[c] = 100; } }
            else if (walls == null && _field.Cost[c] > 0) { changed.Add((c, _field.Cost[c])); _field.Cost[c] = 0; }
        }
        try { int well = _field.Near(Centre); return then(well < 0 ? WellFlow : _field.Flow(well)); } finally { foreach (var (c, was) in changed) _field.Cost[c] = was; foreach (var (a, b, was) in edges) _field.SetShut(a, b, was); }
    }
    /// <summary>The squares built by hand that lie on the way a household would take to the well if they were not there.</summary>
    internal List<Point> InTheWay(IReadOnlyCollection<Point> cells, Point home, int who, IReadOnlyCollection<(Point A, Point B)>? walls = null) => Supposing(cells, true, far =>
    {
        var found = new List<Point>(); int c = DoorCell(home), w = _field.W; if (c < 0) return found; var on = new HashSet<int>(); foreach (var p in cells) if (_field.At(p) is >= 0 and var k) on.Add(k);
        if (far[c] == int.MaxValue) { int best = -1; for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { int cx = c % w + x, cy = c / w + y; if (cx >= 0 && cy >= 0 && cx < w && cy < w && far[cy * w + cx] != int.MaxValue && (best < 0 || far[cy * w + cx] < far[best])) best = cy * w + cx; } if (best < 0) return found; c = best; }
        var way = _field.Downhill(far, c, who, p => Map.Distance(p, Centre) < 3); if (way == null) return found; var need = new HashSet<int>(way);
        // And the squares a slanting step passes between.
        for (int i = 1; i < way.Count; i++) { int a = way[i - 1], b = way[i], dx = b % w - a % w, dy = b / w - a / w; if (Math.Abs(dx) == 2 || Math.Abs(dy) == 2) { int hx = dx / 2, hy = dy / 2; need.Add(a + hy * w + hx); need.Add(b - hy * w - hx); } else if (dx != 0 && dy != 0) { need.Add(a + dx); need.Add(a + dy * w); } }
        if (walls != null)
        {
            // Only walls are in anybody's way: the squares on either side of each wall the way goes through.
            var shut = new HashSet<(int, int)>(); foreach (var (a, b) in walls) { int ca = _field.At(a), cb = _field.At(b); if (ca >= 0 && cb >= 0) { shut.Add((ca, cb)); shut.Add((cb, ca)); } }
            var beside = new HashSet<int>(); void Through(int a, int b) { if (shut.Contains((a, b))) { beside.Add(a); beside.Add(b); } }
            for (int i = 1; i < way.Count; i++)
            {
                int a = way[i - 1], b = way[i], dx = b % w - a % w, dy = b / w - a / w;
                if (Math.Abs(dx) == 2 || Math.Abs(dy) == 2) { int hx = dx / 2, hy = dy / 2, m1 = a + hy * w + hx, m2 = b - hy * w - hx; Through(a, m1); Through(m1, m2); Through(m2, b); }
                else if (dx != 0 && dy != 0) { int s1 = a + dx, s2 = a + dy * w; Through(a, s1); Through(a, s2); Through(s1, b); Through(s2, b); }
                else Through(a, b);
            }
            need = beside;
        }
        foreach (int k in need) if (on.Contains(k)) found.Add(cells.First(p => _field.At(p) == k));
        return found;
    }, walls);
    IReadOnlyList<(Point A, Point B)> _wall = Array.Empty<(Point, Point)>();
    /// <summary>A little broader than the timber, so that no straight step slips between two cells of a slanting wall.</summary>
    void Stakes(Point a, Point b, HashSet<int> gateways)
    {
        double d = Math.Max(Map.Distance(a, b), 0.01), x = -(b.Y - a.Y) / d * 0.7, y = (b.X - a.X) / d * 0.7;
        for (int side = -1; side <= 1; side++) for (double at = 0; at <= d; at += 0.5) { var p = Map.Between(a, b, at / d); if (_field.At(new(p.X + x * side, p.Y + y * side)) is >= 0 and var c && !gateways.Contains(c)) _solid[c] = true; }
    }
    /// <summary>
    /// The squares a gateway goes through: wherever one stretch of the wall does not join the next, those on a pace-wide strip through the middle of the gap, out and in.
    /// The posts on either side take up their squares whole, and a gate that stands at a slant to the squares would have none left to walk through.
    /// </summary>
    HashSet<int> Gateways()
    {
        var open = new HashSet<int>();
        for (int i = 0; i < _wall.Count; i++)
        {
            Point a = _wall[i].B, b = _wall[(i + 1) % _wall.Count].A; double gap = Map.Distance(a, b); if (gap < 1) continue;
            double ux = (b.X - a.X) / gap, uy = (b.Y - a.Y) / gap; var m = Map.Between(a, b, 0.5);
            for (double across = -0.5; across <= 0.5; across += 0.25) for (double along = -4; along <= 4; along += 0.2)
                if (_field.At(new(m.X + ux * across - uy * along, m.Y + uy * across + ux * along)) is >= 0 and var c) open.Add(c);
        }
        return open;
    }
    /// <summary>From now on there is a wall to go round, in place of any other.</summary>
    internal void Enclose(IReadOnlyList<(Point A, Point B)> wall) { _wall = wall; Spread(Math.Max(_half, (int)(wall.Max(r => Map.Distance(r.A, Centre)) / 2) * 2 + 40)); }

    /// <summary>The most stalls that have lately stood here at once. They are what the open ground is kept for.</summary>
    public double Stalls { get; internal set; }
    /// <summary>
    /// The market place: open ground round the well, wider on some sides than on others, and no wider than the stalls and the
    /// people at them need. With no market it is only room to draw water. Where houses already stand it cannot grow, and the stalls stand along the lanes.
    /// </summary>
    public double SquareAt(double bearing) => (12.0 + Math.Sqrt(16 * Stalls / Math.PI)) * (1 + 0.2 * Math.Sin(2 * bearing + 6 * World.Own(_seed, 2, 90)) + 0.13 * Math.Sin(3 * bearing + 6 * World.Own(_seed, 3, 90)));
    double FromSquare(Point p) => Map.Distance(p, Centre) - SquareAt(Math.Atan2(p.Y - Centre.Y, p.X - Centre.X));

    static (int, int) Square(Point p) => ((int)Math.Floor(p.X / 16), (int)Math.Floor(p.Y / 16));
    IEnumerable<Pitch> Around(Point p, int squares = 1)
    {
        var (cx, cy) = Square(p);
        for (int x = cx - squares; x <= cx + squares; x++) for (int y = cy - squares; y <= cy + squares; y++)
            if (_pinned.TryGetValue((x, y), out var here)) foreach (var pitch in here) yield return pitch;
    }
    public bool OnPlot(Point p, double within = 0) => Around(p, 1 + (int)(within / 16)).Any(q => q.Covers(p, within));
    /// <summary>True if a spot is on the ground this settlement knows cell by cell.</summary>
    public bool Knows(Point p) => _field.Has(p);
    public bool Open(Point p) => _field.At(p) is not (>= 0 and var c) || !_solid[c];

    IEnumerable<int> CellsOf(Pitch pitch, double more = 0.45)
    {
        int side = _field.W; double reach = pitch.Reach + more; var m = pitch.Middle;
        int x0 = Math.Max(0, (int)((m.X - reach - _field.X0) / Fine)), x1 = Math.Min(side - 1, (int)((m.X + reach - _field.X0) / Fine));
        int y0 = Math.Max(0, (int)((m.Y - reach - _field.Y0) / Fine)), y1 = Math.Min(side - 1, (int)((m.Y + reach - _field.Y0) / Fine));
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (pitch.Covers(_field.Middle(y * side + x), more)) yield return y * side + x;
    }

    /// <summary>Somebody starts to build: from now on people walk round it.</summary>
    public void Settle(Pitch pitch)
    {
        Changed = true; _all.Add(pitch); _plotAt[pitch.Place.At] = pitch;
        if (!_pinned.TryGetValue(Square(pitch.Middle), out var here)) _pinned[Square(pitch.Middle)] = here = new();
        here.Add(pitch);
        double far = Map.Distance(pitch.Middle, Centre) + pitch.Reach; Reach = Math.Max(Reach, far);
        foreach (int c in CellsOf(pitch)) { _solid[c] = true; _field.Cost[c] = 0; _tread.Clear(_field.Middle(c)); }
        _known.Clear(); Rounds.Remove(this);
        if (far > _half - 70) Spread(_half + 80);
    }

    /// <summary>Nothing stands on a plot any more: people walk over it and may build there again.</summary>
    public void Leave(Pitch pitch)
    {
        if (!_all.Remove(pitch)) return;
        Changed = true; _plotAt.Remove(pitch.Place.At); if (_pinned.TryGetValue(Square(pitch.Middle), out var here)) here.Remove(pitch);
        foreach (int c in CellsOf(pitch)) _solid[c] = _land.KindAt(_field.Middle(c)) is Terrain.Sea or Terrain.River;
        foreach (var other in _all) if (Map.Distance(other.Middle, pitch.Middle) < other.Reach + pitch.Reach + 4) foreach (int c in CellsOf(other)) _solid[c] = true;
        foreach (var p in _hand) if (_field.At(p) is >= 0 and var c) _solid[c] = true;
        _known.Clear(); Rounds.Remove(this);
    }

    /// <summary>Works out afresh what each cell costs to cross and how far everything is from the well.</summary>
    public void Think()
    {
        int side = _field.W; var cost = _field.Cost;
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                int c = y * side + x;
                if (Stands(c)) { cost[c] = 0; continue; }
                var p = _field.Middle(c); int land = Land.At(p);
                bool beside = x == 0 || y == 0 || x == side - 1 || y == side - 1 || Stands(c - 1) || Stands(c + 1) || Stands(c - side) || Stands(c + side);      // nobody walks along a house wall by choice
                double rough = 0.8 + 0.4 * World.Own(x / 9, y / 9, _seed);
                cost[c] = (ushort)((_land.Kind[land] == Terrain.Brook ? 230 : 100 * rough * (1 - 0.45 * _tread.At(p))) + (beside ? 18 : 0));
            }
        _toWell = _field.Flow(_field.Near(Centre)); _known.Clear(); Rounds.Remove(this); Changed = false;
    }

    /// <summary>How far a spot is from the well on foot, in metres felt, or a great way if it is cut off or out of town.</summary>
    public double ToWell(Point p) => _field.At(p) is >= 0 and var c && _toWell![c] != int.MaxValue ? _toWell[c] * Fine / 100.0 : Map.Distance(p, Centre) * 1.2 + 200;

    // ---- choosing a place ----

    /// <summary>The best of the places somebody would look at, or null if none will do.</summary>
    /// <param name="known">Homes of people they know, near which they look first.</param>
    /// <param name="work">Where they go to work, if that is out of the settlement.</param>
    public Pitch? Look(ref Rng rng, in Nature who, IReadOnlyList<Point> known, Point? work, int wide, int deep, bool central = false, Func<Point, double>? cares = null)
    {
        Pitch? best = null; double least = double.MaxValue;
        for (int i = 0, seen = 0; i < 320 && seen < 24; i++)
        {
            Pitch by; bool shares = false; Pitch pitch;
            if (_all.Count == 0 || rng.Chance(_all.Count < 12 ? 0.35 : 0.04))
            {
                // Along the four street lines out from the square, facing the street, blending per-town compactness with per-placement jitter.
                double compact = 0.5 + 0.5 * World.Own(_seed, 7, 13), place = 0.75 + 0.25 * rng.Unit();
                double a = rng.Next(4) * (Math.PI / 2), r = SquareAt(a) + (2 + 2 * compact * place) + (6 + 10 * compact * place) * rng.Unit();
                var at = new Point(Centre.X + r * Math.Cos(a), Centre.Y + r * Math.Sin(a));
                pitch = new Pitch(new Plot(at, a + Math.PI, r), wide >= Architect.Widest ? -wide / 2 : -2 + rng.Next(Architect.Widest - wide + 1), wide, deep);
            }
            else
            {
                if (known.Count > 0 && i % 2 == 0) { if (!_plotAt.TryGetValue(known[rng.Next(known.Count)], out by)) continue; }
                else by = _all[rng.Next(_all.Count)];
                pitch = Ground.Beside(by, wide, deep, ref rng, out shares);
            }
            int c = _field.At(pitch.Door);
            if (c < 0 || _toWell![c] == int.MaxValue) continue;
            // All of it counted in metres they would walk.
            double felt = _toWell[c] * Fine / 100.0 * (central ? 3 : 0.9 + 0.5 * (1 - who.Restless)) + (work is { } w ? 0.35 * Map.Distance(w, pitch.Door) : 0)
                - (shares ? 45 + 30 * who.Sociable : 0) - 40 * _tread.At(pitch.On(0, Pitch.Front + 3));
            if (known.Count > 0) felt += 0.35 * known.Min(k => Map.Distance(k, pitch.Place.At));
            if (cares != null) felt += cares(pitch.Middle);
            if (felt >= least || !Suits(pitch)) continue;
            seen++; least = felt; best = pitch;
        }
        return best;
    }

    bool Suits(in Pitch pitch)
    {
        var middle = pitch.Middle;
        if (FromSquare(middle) < 1 + pitch.Reach * 0.8 || !Open(pitch.Door)) return false;
        for (int i = 0; i < 5; i++)
        {
            var p = i == 4 ? middle : pitch.On(i % 2 == 0 ? pitch.X0 : pitch.X1, i < 2 ? pitch.Z0 : pitch.Z1 + 2); int l = Land.At(p);
            if (l < 0 || _land.Kind[l] is Terrain.Sea or Terrain.River or Terrain.Brook || _land.Rock[l] > 190) return false;
        }
        foreach (var q in Around(middle, 2)) if (pitch.Meets(q, Gap) || pitch.Meets(q, 0, Forecourt) || q.Meets(pitch, 0, Forecourt)) return false;
        int trodden = 0, all = 0;
        foreach (int c in CellsOf(pitch, 0)) { all++; double worn = _tread.At(_field.Middle(c)); if (worn > 0.6) trodden++; if (worn > 0.75 || _solid[c]) return false; }
        return trodden * 5 <= all && LeavesWaysOpen(pitch);
    }

    [ThreadStatic] static int[]? _steps;
    [ThreadStatic] static Queue<int>? _queue;
    /// <summary>Nobody is shut in, or sent a long way round to where they could walk before.</summary>
    bool LeavesWaysOpen(in Pitch pitch)
    {
        const int Half = 24, Side = 2 * Half + 1;
        var steps = _steps ??= new int[Side * Side]; var queue = _queue ??= new(); queue.Clear();
        int side = _field.W, mid = _field.At(pitch.Middle), mx = mid % side, my = mid / side;
        if (mid < 0 || mx < Half || my < Half || mx >= side - Half || my >= side - Half) return false;
        for (int y = 0; y < Side; y++) for (int x = 0; x < Side; x++) steps[y * Side + x] = _solid[(my + y - Half) * side + mx + x - Half] ? -2 : -1;
        int Here(int c) => (c / side - my + Half) * Side + c % side - mx + Half;
        foreach (int c in CellsOf(pitch)) steps[Here(c)] = -3;
        int door = Here(_field.At(pitch.Door));
        if (steps[door] != -1) return false;
        steps[door] = 0; queue.Enqueue(door);
        while (queue.TryDequeue(out int c))
        {
            int x = c % Side, y = c / Side;
            if (x > 0 && steps[c - 1] == -1) { steps[c - 1] = steps[c] + 1; queue.Enqueue(c - 1); }
            if (x < Side - 1 && steps[c + 1] == -1) { steps[c + 1] = steps[c] + 1; queue.Enqueue(c + 1); }
            if (y > 0 && steps[c - Side] == -1) { steps[c - Side] = steps[c] + 1; queue.Enqueue(c - Side); }
            if (y < Side - 1 && steps[c + Side] == -1) { steps[c + Side] = steps[c] + 1; queue.Enqueue(c + Side); }
        }
        foreach (var q in Around(pitch.Middle, 2))
        {
            var step = q.Door; if (Math.Abs(step.X - pitch.Middle.X) > 30 || Math.Abs(step.Y - pitch.Middle.Y) > 30) continue;
            int c = _field.At(step); bool open = false;
            for (int y = -1; y <= 1 && !open; y++) for (int x = -1; x <= 1; x++) { int h = Here(c + y * side + x); if (h >= 0 && h < steps.Length && steps[h] >= 0) { open = true; break; } }
            if (!open) return false;
        }
        for (int k = 0; k < 5; k++)
        {
            double x = k == 4 ? (pitch.X0 + pitch.X1) / 2 : k < 2 ? pitch.X0 - 1.6 : pitch.X1 + 1.6, z = k == 4 || k % 2 == 0 ? pitch.Z0 - 1.6 : pitch.Z1 + 1.6;
            int h = Here(_field.At(pitch.On(x, z)));
            if (h >= 0 && h < steps.Length && steps[h] > GoesRound / Fine) return false;
        }
        // A gate is everybody's way in and out. Whatever is built in sight of one may not cut it off from the well, nor make the way between them much longer:
        // the step inside the gate, the step outside it, and where people come up to it from.
        List<int>? gates = null;
        for (int i = 0; i < _wall.Count; i++)
        {
            Point a = _wall[i].B, b = _wall[(i + 1) % _wall.Count].A; double gap = Map.Distance(a, b); if (gap < 1 || gap > 12) continue;
            var m = Map.Between(a, b, 0.5); int at = _field.At(m); if (at < 0 || Math.Abs(at % side - mx) > Half || Math.Abs(at / side - my) > Half) continue;
            double ux = (b.X - a.X) / gap, uy = (b.Y - a.Y) / gap, outward = (m.X - Centre.X) * -uy + (m.Y - Centre.Y) * ux < 0 ? -1 : 1;
            foreach (double off in new[] { -3.0, 3, 12 }) if (_field.At(new(m.X - uy * off * outward, m.Y + ux * off * outward)) is >= 0 and var c) (gates ??= new()).Add(c);
        }
        if (gates != null)
        {
            var well = _toWell!; var built = new List<Point>(); foreach (int c in CellsOf(pitch)) built.Add(_field.Middle(c));
            if (!Supposing(built, false, far => { foreach (int c in gates) if (well[c] != int.MaxValue && (far[c] == int.MaxValue || (far[c] - well[c]) * Fine / 100.0 > GoesRound)) return false; return true; })) return false;
        }
        return true;
    }

    // ---- getting about ----

    /// <summary>The step before a building's door, or the spot itself.</summary>
    public Point Door(Point p) => _plotAt.TryGetValue(p, out var pitch) ? pitch.Door : p;

    /// <summary>A way between two spots in the settlement, from door to door.</summary>
    public List<Point> Way(Point from, Point to)
    {
        var path = new List<Point> { from }; Point a = Door(from), b = Door(to);
        if (a != from) path.Add(a);
        if (_field.Straight(a, b) < 0 || Map.Distance(a, b) > 40)
        {
            int ca = _field.Near(a), cb = _field.Near(b);
            if (ca >= 0 && cb >= 0 && ca != cb)
            {
                if (!_known.TryGetValue((ca, cb), out var way))
                {
                    if (_known.Count > 6000) _known.Clear();
                    way = null; if (_field.Way(ca, cb) is { } cells) _field.Ease(cells, way = new());
                    _known[(ca, cb)] = way;
                }
                if (way is { Count: > 1 })
                {
                    // The first and last steps are the middles of cells: left out, unless that would cut a corner.
                    if (_field.Straight(a, way[1]) < 0) path.Add(way[0]);
                    for (int i = 1; i < way.Count - 1; i++) path.Add(way[i]);
                    if (_field.Straight(way[^2], b) < 0) path.Add(way[^1]);
                }
            }
        }
        if (b != to) path.Add(b);
        path.Add(to); return path;
    }

    /// <summary>The way from a door to the well, which everybody knows.</summary>
    public List<Point> WayToWell(Point from, int who)
    {
        var path = new List<Point> { from }; var a = Door(from); if (a != from) path.Add(a);
        int c = _field.Near(a);
        if (c >= 0 && _field.Downhill(_toWell!, c, who, p => Map.Distance(p, Centre) < 8) is { } way) _field.Ease(way, path);
        return path;
    }
}
