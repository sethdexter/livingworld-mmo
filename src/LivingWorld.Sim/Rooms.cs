using System.Collections.Concurrent;
using System.Text.Json;

namespace LivingWorld.Sim;

/// <summary>
/// A place indoors, measured as the kit measures a building: from its middle, the front toward +z, y up, in metres.
/// Face is in degrees about the upright as the kit turns its pieces, 0 looking to the front.
/// </summary>
public readonly record struct Stand(float X, float Y, float Z, float Face);

/// <summary>
/// The inside of one kind of building as far as people use it: where they lie, sit, cook and work, and the free floor between.
/// It is read off the very pieces the building is drawn from, with the art kit's own word (kit.json, use_spots) on where a body
/// goes at a bed, a bench, a hearth or a work bench. So whoever is under a roof is at a real thing in it.
/// </summary>
public sealed class Rooms
{
    /// <summary>Two to a bed. Seats are on benches and stools. Floor is every free patch of the ground floor, the nearest to the fire first, facing it.</summary>
    public Stand[] Beds = Array.Empty<Stand>(), Seats = Array.Empty<Stand>(), Floor = Array.Empty<Stand>();
    /// <summary>The middle of the doorway people go in and out by, if there is one: one with a door hung in it, or else the one nearest the front.</summary>
    public Stand? Door;
    /// <summary>The first flight up from the ground floor, if there is one: its foot, its top, and the step off it.</summary>
    public Stand[]? Flight;
    /// <summary>At the hearth with the pot, and at the bench of whatever trade is carried on here.</summary>
    public Stand? Cook, Work;
    /// <summary>Where the chest of the place stands if this is its town hall: its back to a wall, looking into the room. That much floor is kept clear in every plan with room for it.</summary>
    public Stand? Coffer;
    /// <summary>Where a guest stands at the bar, facing whoever serves; and the free floor as places for small groups of two or three who stand turned to one another, group after group.</summary>
    public Stand[] Bar = Array.Empty<Stand>(); Stand[]? _company;
    Stand[] Company
    {
        get
        {
            if (_company != null) return _company; static double Far(in Stand a, in Stand b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
            var middles = new List<Stand>(); var all = new List<Stand>();
            foreach (var s in Floor) if (!middles.Exists(c => Far(c, s) < 2.1)) middles.Add(s);
            foreach (var c in middles)
            {
                var ring = new List<Stand>();
                foreach (var s in Floor) if (Far(c, s) is > 0.6 and < 1.1 && ring.Count < 3 && !ring.Exists(o => Far(o, s) < 0.9) && !all.Exists(o => Far(o, s) < 0.9)) ring.Add(s with { Face = (float)(Math.Atan2(c.X - s.X, c.Z - s.Z) * 180 / Math.PI) });
                if (ring.Count >= 2) all.AddRange(ring);
            }
            return _company = all.ToArray();
        }
    }
    /// <summary>What there is to do things at on the ground floor: each bench, vat, rack, shelf and heap, and every barrel, sack, crate and cupboard, with how somebody at it is seen.</summary>
    public (Stand At, Pose Pose)[] Stops = Array.Empty<(Stand, Pose)>();
    /// <summary>Every patch of the ground floor a body can pass over, and the inner walls that stand between them.</summary>
    (float X, float Z)[] _walk = Array.Empty<(float, float)>(); (float X, float Z, bool Along)[] _inner = Array.Empty<(float, float, bool)>(); int[][]? _next;
    /// <summary>The same floor with nothing standing on it: where the furniture leaves no way, over a bench rather than through a wall.</summary>
    Rooms? _bare;
    bool Walled(float ax, float az, float bx, float bz)
    {
        foreach (var (x, z, along) in _inner)
        {
            // An inner wall two metres long, along x or along z.
            float a = along ? az - z : ax - x, b = along ? bz - z : bx - x; if (a * b > 0 || a == b) continue;
            float at = along ? ax + (bx - ax) * a / (a - b) - x : az + (bz - az) * a / (a - b) - z; if (Math.Abs(at) < 1.1f) return true;
        }
        return false;
    }
    /// <summary>Whether an inner wall of the ground floor stands between a spot on it and a place here.</summary>
    public bool Walled(in Stand from, in Stand to) => to.Y < 1 && Walled(from.X, from.Z, to.X, to.Z);
    static double Off(float ax, float az, float bx, float bz) => Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    bool Passes(float ax, float az, float bx, float bz)
    {
        if (Walled(ax, az, bx, bz)) return false; int n = (int)Math.Ceiling(Off(ax, az, bx, bz) / 0.2);
        for (int k = 1; k < n; k++) { float x = ax + (bx - ax) * k / n, z = az + (bz - az) * k / n; if (!Array.Exists(_walk, w => Math.Abs(w.X - x) < 0.3f && Math.Abs(w.Z - z) < 0.3f)) return false; }
        return true;
    }
    int Nearest(float x, float z) { int best = -1; double least = 1.6; for (int i = 0; i < _walk.Length; i++) if (Off(_walk[i].X, _walk[i].Z, x, z) is var d && d < least && !Walled(_walk[i].X, _walk[i].Z, x, z)) { least = d; best = i; } return best; }
    /// <summary>A free patch beside something on the floor, from which it can be reached, facing it. Null if there is no getting at it.</summary>
    public Stand? Beside(float x, float z)
    {
        Stand? best = null; double least = 1.15; foreach (var w in _walk) if (Off(w.X, w.Z, x, z) is var d && d > 0.45 && d < least && !Walled(w.X, w.Z, x, z)) { least = d; best = new Stand(w.X, 0, w.Z, (float)(Math.Atan2(x - w.X, z - w.Z) * 180 / Math.PI)); } return best;
    }
    /// <summary>The way across the floor from one place to another, round the furniture and through the inner doors: the turns on it, without either end. Null if there is none.</summary>
    public List<(float X, float Z)>? Across(Stand from, Stand to)
    {
        int a = Nearest(from.X, from.Z), b = Nearest(to.X, to.Z); if (a < 0 || b < 0) return _bare?.Across(from, to);
        // The way hangs only on the two squares it goes between, and nothing that asks for it changes it.
        return Found.GetOrCreateValue(this).GetOrAdd((a, b), k => Find(k.Item1, k.Item2)) ?? _bare?.Across(from, to);
    }
    // Beside the rooms and not in them: what is in them is saved with the land.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Rooms, ConcurrentDictionary<(int, int), List<(float X, float Z)>?>> Found = new();
    List<(float X, float Z)>? Find(int a, int b)
    {
        var next = _next ??= Enumerable.Range(0, _walk.Length).Select(i => Enumerable.Range(0, _walk.Length).Where(k => k != i && Math.Abs(_walk[k].X - _walk[i].X) < 0.6f && Math.Abs(_walk[k].Z - _walk[i].Z) < 0.6f && Passes(_walk[i].X, _walk[i].Z, _walk[k].X, _walk[k].Z)).ToArray()).ToArray();
        var came = new int[_walk.Length]; Array.Fill(came, -1); came[b] = b; var queue = new Queue<int>(); queue.Enqueue(b);
        while (queue.Count > 0 && came[a] < 0) { int c = queue.Dequeue(); foreach (int k in next[c]) if (came[k] < 0) { came[k] = c; queue.Enqueue(k); } }
        if (came[a] < 0) return null; var way = new List<(float X, float Z)>(); for (int c = a; ; c = came[c]) { way.Add(_walk[c]); if (c == b) break; }
        // Straight on past every turn that need not be made.
        for (int i = 0; i + 2 < way.Count; i++) while (i + 2 < way.Count && Passes(way[i].X, way[i].Z, way[i + 2].X, way[i + 2].Z)) way.RemoveAt(i + 1);
        return way;
    }
    /// <summary>Every turn on the way from one place to another, and the other at the end of it: over the floor, and by the stairs if one of them is above. Straight there where no way is known.</summary>
    public List<Stand> Route(Stand from, Stand to)
    {
        // shortcut: only the first flight is known, and nothing of the rooms above; give the storeys their own floors when houses of three are common.
        bool down = from.Y > 1.5f, up = to.Y > 1.5f; var way = new List<Stand>();
        void Over(Stand a, Stand b) { if (Across(a, b) is { } turns) foreach (var (x, z) in turns) way.Add(new Stand(x, 0, z, 0)); way.Add(b); }
        if (down != up && Flight is { } f) { if (up) { Over(from, f[0]); way.Add(f[1]); way.Add(f[2]); way.Add(to); } else { way.Add(f[2]); way.Add(f[1]); way.Add(f[0]); Over(f[0], to); } }
        else if (!up && !down) Over(from, to); else way.Add(to);
        for (int i = 0; i < way.Count - 1; i++) { var a = i > 0 ? way[i - 1] : from; way[i] = way[i] with { Face = (float)(Math.Atan2(way[i].X - a.X, way[i].Z - a.Z) * 180 / Math.PI) }; }
        return way;
    }
    /// <summary>A place on the map as a stand here: the other way round from <see cref="On"/>.</summary>
    public static Stand Here(in Plot plot, Point p, double facing) { double sin = Math.Sin(plot.Facing), cos = Math.Cos(plot.Facing), dx = p.X - plot.At.X, dy = p.Y - plot.At.Y; return new((float)(-dx * sin + dy * cos), 0, (float)(dx * cos + dy * sin), (float)((facing - plot.Facing) * 180 / Math.PI)); }
    /// <summary>The middles of the two-metre squares of ground floor, and whether a spot is on one of them: under this roof.</summary>
    public (float X, float Z)[] Cells = Array.Empty<(float, float)>();
    public bool Covers(float x, float z) { foreach (var c in Cells) if (Math.Abs(x - c.X) <= 1.05 && Math.Abs(z - c.Z) <= 1.05) return true; return false; }
    /// <summary>A place on the map as this building measures it, standing on <paramref name="plot"/>: the other way round from <see cref="On"/>.</summary>
    public bool Covers(in Plot plot, Point p) { double sin = Math.Sin(plot.Facing), cos = Math.Cos(plot.Facing), dx = p.X - plot.At.X, dy = p.Y - plot.At.Y; return Covers((float)(-dx * sin + dy * cos), (float)(dx * cos + dy * sin)); }

    static readonly Dictionary<string, (string Use, Stand At, string Clip)[]> Uses = new();
    static readonly Dictionary<string, (Laid[] Pieces, int Shell)> Plans = new();
    static readonly ConcurrentDictionary<string, Rooms?> Known = new();

    /// <summary>
    /// How far the view sets a plan off the middle of its plot: it centres what it measures of the models (Kit.Measure), which the rules cannot see.
    /// shortcut: copied from the view, which checks them against its own in --indoor-shots; work them out here once the rules can read the models' sizes.
    /// </summary>
    public static readonly Dictionary<string, (float X, float Z)> Shift = new() { ["market_hall"] = (-0.43f, 0), ["waystation"] = (-0.43f, 0), ["chapel"] = (0.06f, 0) };

    static Rooms()
    {
        using var file = typeof(Rooms).Assembly.GetManifestResourceStream("kit.json") ?? throw new InvalidOperationException("The art kit's kit.json is not built into the rules library.");
        using var doc = JsonDocument.Parse(file); var top = doc.RootElement;
        foreach (var p in top.GetProperty("use_spots").EnumerateObject())
            Uses[p.Name] = p.Value.EnumerateArray().Select(u => { var at = u.GetProperty("pos"); return (u.GetProperty("use").GetString() ?? "", new Stand(at[0].GetSingle(), at[1].GetSingle(), at[2].GetSingle(), u.TryGetProperty("face", out var f) ? f.GetSingle() : 0), u.TryGetProperty("clip", out var clip) ? clip.GetString() ?? "" : ""); }).ToArray();
        // Only what people put up together and go into: a house of their own they draw themselves (Architect).
        foreach (var p in top.GetProperty("plans").EnumerateObject())
        {
            if (!Structure.Plans.ContainsKey(p.Name)) continue;
            static Laid Read(JsonElement q, string name) => new(q.GetProperty(name).GetString()!, q.GetProperty("x").GetSingle(), q.GetProperty("y").GetSingle(), q.GetProperty("z").GetSingle(), (int)Math.Round(q.GetProperty("rot_y").GetDouble()));
            var all = p.Value.GetProperty("placements").EnumerateArray().Select(q => Read(q, "piece")).ToList(); int shell = all.Count;
            if (p.Value.TryGetProperty("furnish", out var things)) all.AddRange(things.EnumerateArray().Select(q => Read(q, "prop")));
            Plans[p.Name] = (all.ToArray(), shell);
        }
    }

    /// <summary>The rooms of something built to one of the kit's plans, set where the view stands it; null for a plan nobody goes into.</summary>
    public static Rooms? OfPlan(string plan) => Known.GetOrAdd(plan, name =>
    {
        if (!Plans.TryGetValue(name, out var p)) return null; var rooms = Of(p.Pieces, p.Shell); if (name != "jail") rooms.MakesRoom(); if (!Shift.TryGetValue(name, out var by)) return rooms;
        Stand Move(Stand s) => s with { X = s.X + by.X, Z = s.Z + by.Z };
        rooms.Beds = rooms.Beds.Select(Move).ToArray(); rooms.Seats = rooms.Seats.Select(Move).ToArray(); rooms.Floor = rooms.Floor.Select(Move).ToArray(); rooms.Bar = rooms.Bar.Select(Move).ToArray(); rooms.Cells = rooms.Cells.Select(c => (c.X + by.X, c.Z + by.Z)).ToArray();
        rooms.Stops = rooms.Stops.Select(s => (Move(s.At), s.Pose)).ToArray(); rooms._walk = rooms._walk.Select(c => (c.X + by.X, c.Z + by.Z)).ToArray(); rooms._inner = rooms._inner.Select(c => (c.X + by.X, c.Z + by.Z, c.Along)).ToArray();
        if (rooms.Door is { } d) rooms.Door = Move(d); rooms.Flight = rooms.Flight?.Select(Move).ToArray(); if (rooms.Cook is { } c) rooms.Cook = Move(c); if (rooms.Work is { } w) rooms.Work = Move(w); if (rooms.Coffer is { } k) rooms.Coffer = Move(k); return rooms;
    });
    /// <summary>Finds the chest its place, as far from the door as may be, where somebody can come in and stand before it.</summary>
    void MakesRoom()
    {
        if (Floor.Length == 0) return; var door = Door ?? new Stand(0, 0, Cells.Max(q => q.Z) + 0.75f, 0); /* a hall open below is walked into from the front */ var (walk, floor) = (_walk, Floor); var used = Seats.Concat(Stops.Select(s => s.At)).Concat(new[] { Cook, Work }.OfType<Stand>()).Where(s => s.Y < 1).ToList();
        foreach (var f in floor.OrderByDescending(f => Off(f.X, f.Z, door.X, door.Z)))
            for (int face = 0; face < 360; face += 90)
            {
                float s = MathF.Round(MathF.Sin(face * MathF.PI / 180)), c = MathF.Round(MathF.Cos(face * MathF.PI / 180)); if (Array.Exists(Cells, q => Math.Abs(f.X - 0.5f * s - q.X) < 1 && Math.Abs(f.Z - 0.5f * c - q.Z) < 1)) continue;
                float x = f.X + 0.2f * s, z = f.Z + 0.2f * c; bool Under(float px, float pz) => Math.Abs((px - x) * c - (pz - z) * s) < 0.75f && Math.Abs((px - x) * s + (pz - z) * c) < 0.6f; bool Free(float px, float pz) => Array.Exists(walk, w => Math.Abs(w.X - px) < 0.3f && Math.Abs(w.Z - pz) < 0.3f) && !Walled(x, z, px, pz);
                var before = new Stand(x + 1.1f * s, 0, z + 1.1f * c, face + 180); if (!Free(x + 0.5f * c, z - 0.5f * s) || !Free(x - 0.5f * c, z + 0.5f * s) || !Free(before.X, before.Z) || used.Exists(u => Under(u.X, u.Z) || Off(u.X, u.Z, before.X, before.Z) < 0.5)) continue;
                _walk = Array.FindAll(walk, w => !Under(w.X, w.Z)); _next = null; int a = Nearest(door.X, door.Z), b = Nearest(before.X, before.Z); var bare = _bare; _bare = null; bool reached = a >= 0 && b >= 0 && Across(door, before) != null && !used.Exists(u => Across(door, u) == null && Reached(u)); _bare = bare;
                if (!reached) { _walk = walk; _next = null; continue; }
                Floor = Array.FindAll(floor, w => !Under(w.X, w.Z) && Off(w.X, w.Z, before.X, before.Z) > 0.5); Coffer = new(x, 0, z, face); return;
                bool Reached(Stand u) { var (now, next) = (_walk, _next); _walk = walk; _next = null; bool could = Across(door, u) != null; (_walk, _next) = (now, next); return could; }
            }
    }

    /// <summary>Under canvas there is only the ground: side by side, feet to the mouth of the tent, and where there are many, a second row between the first.</summary>
    public static readonly Rooms Tent = new() { Cells = new[] { (0f, 0.7f) }, Floor = new[] { 0f, -0.5f, 0.5f, -0.95f, 0.95f }.Select(x => new Stand(x, 0, 0.4f, 0)).Concat(new[] { -0.25f, 0.25f, -0.75f, 0.75f }.Select(x => new Stand(x, 0, 1.05f, 0))).ToArray() };

    /// <summary>Where a piece's own spot is in its building, and which way a body faces there.</summary>
    static Stand At(in Laid p, in Stand u, float aside = 0)
    {
        double t = p.Turn * Math.PI / 180, c = Math.Cos(t), s = Math.Sin(t); float x = u.X + aside;
        return new((float)(p.X + x * c + u.Z * s), p.Y + u.Y, (float)(p.Z - x * s + u.Z * c), p.Turn + u.Face);
    }

    /// <summary>The rooms of a building from its pieces. From <paramref name="shell"/> on they are its furniture.</summary>
    public static Rooms Of(IReadOnlyList<Laid> pieces, int shell)
    {
        var rooms = new Rooms(); var beds = new List<Stand>(); var seats = new List<Stand>(); var bar = new List<Stand>(); var keep = new List<(float X, float Z)>(); Stand? warm = null; var stops = new List<(Stand, Pose)>(); var held = new List<(float X, float Z)>();
        static bool Ground(in Laid p) => p.Y < 1;
        var tables = pieces.Where(p => p.Piece == "table").ToList(); var doors = pieces.Where(p => p.Piece.Contains("_door") && (p.Piece.StartsWith("wall_") || p.Piece.StartsWith("partition_"))).ToList();
        foreach (var d in doors) if (Ground(d) && d.Piece.StartsWith("wall_") && pieces.Any(q => q.Piece is "door_plank" or "door_barn" && Ground(q) && Math.Abs(q.X - d.X) + Math.Abs(q.Z - d.Z) < 1.2)) rooms.Door ??= new(d.X, 0, d.Z, d.Turn);
        foreach (var d in doors.Where(d => Ground(d) && d.Piece.StartsWith("wall_")).OrderByDescending(d => d.Z)) rooms.Door ??= new(d.X, 0, d.Z, d.Turn);
        // As a door sees a spot on its own storey: its +z is out of doors. An inner door has a room on either side.
        bool InDoorway(float x, float y, float z, float deep, bool inner)
        {
            foreach (var d in doors)
            {
                bool wall = d.Piece.StartsWith("wall_"); if (!wall && !inner || Math.Abs(d.Y - y) > 0.5) continue;
                double t = d.Turn * Math.PI / 180, c = Math.Cos(t), s = Math.Sin(t), dx = x - d.X, dz = z - d.Z, lx = dx * c - dz * s, lz = dx * s + dz * c;
                if (lz < (wall ? 0.3 : deep) && lz > -deep && Math.Abs(lx) < (d.Piece.Contains("_wide") ? 1.6 : 1)) return true;
            }
            return false;
        }
        for (int i = 0; i < pieces.Count; i++)
        {
            var p = pieces[i]; bool thing = i >= shell; if (!thing && !p.Piece.StartsWith("fireplace") && !p.Piece.StartsWith("stairs") && !p.Piece.StartsWith("ladder")) continue;
            if (thing && (InDoorway(p.X, p.Y, p.Z, 1.9f, false) || doors.Any(d => Math.Abs(d.Y - p.Y) <= .5f && Lots.InWay(p.Piece, p.Turn, p.X - d.X, p.Z - d.Z, d.Piece, d.Turn)))) continue;       // the view leaves out what would stand in a doorway (Kit.InDoorway)
            if (Ground(p)) foreach (var (x, z) in Bulk(p.Piece)) { var q = At(p, new Stand(x, 0, z, 0)); keep.Add((q.X, q.Z)); }
            if (Ground(p) && thing && p.Piece is ("barrel" or "crate" or "sack" or "back_bar" or "meat_rack")) held.Add((p.X, p.Z));
            if (!Uses.TryGetValue(p.Piece, out var uses)) continue;
            if (Ground(p) && (p.Piece.StartsWith("stairs_plank") || p.Piece == "ladder_plank")) rooms.Flight ??= new[] { "foot", "top", "step_off" }.Select(u => At(p, Array.Find(uses, x => x.Use == u).At)).ToArray();
            if (Ground(p) && thing) foreach (var (use, at, clip) in uses) if (use is "work" or "open" or "take" or "tend") { stops.Add((At(p, at), use != "work" ? Pose.Reaches : clip switch { "hammer" => Pose.Hammers, "saw" => Pose.Saws, "chop" => Pose.Chops, "fork" => Pose.Tends, "serve" => Pose.Serves, "knead" => Pose.Kneads, _ => Pose.Reaches })); break; }
            foreach (var (use, at, _) in uses)
                switch (use)
                {
                    case "sleep": if (p.Piece == "bed") { beds.Add(At(p, at, -0.22f)); beds.Add(At(p, at, 0.22f)); } else beds.Add(At(p, at)); break;
                    case "sit":
                        // Whoever sits at a table faces it.
                        var seat = At(p, at); double turn = p.Turn * Math.PI / 180;
                        if (tables.Where(t => Math.Abs(t.Y - p.Y) < 1).OrderBy(t => (t.X - p.X) * (t.X - p.X) + (t.Z - p.Z) * (t.Z - p.Z)).Cast<Laid?>().FirstOrDefault() is { } table && (table.X - p.X) * Math.Sin(turn) + (table.Z - p.Z) * Math.Cos(turn) < 0) seat = seat with { Face = p.Turn + 180 };
                        seats.Add(seat); break;
                    case "cook": if (Ground(p)) rooms.Cook ??= At(p, at); break;
                    case "warm": if (Ground(p)) warm ??= At(p, at); break;
                    case "work": if (Ground(p) && thing) rooms.Work ??= At(p, at); break;
                    case "customer": if (Ground(p) && thing) bar.Add(At(p, at)); break;
                }
        }
        // Every free patch of the ground floor, half a metre apart: clear of the furniture, of the places above, and of the way in at each door.
        // shortcut: the outermost patches are a quarter of a metre from the wall, so a shoulder can touch it; small houses have no floor to spare for more.
        var focus = rooms.Cook ?? warm ?? (tables.Where(t => Ground(t)).Cast<Laid?>().FirstOrDefault() is { } altar ? new Stand(altar.X, 0, altar.Z, 0) : default);
        static double Far(float x, float z, float ox, float oz) => Math.Sqrt((x - ox) * (x - ox) + (z - oz) * (z - oz));
        var walk = new List<(float, float)>(); var bare = new List<(float, float)>(); rooms._inner = pieces.Where(p => (p.Piece.StartsWith("partition_") || p.Piece.StartsWith("wall_")) && !p.Piece.Contains("_door") && Math.Abs(p.Y) < 0.5).Select(p => (p.X, p.Z, (p.Turn % 180 + 180) % 180 is < 45 or > 135)).ToArray();
        var floor = new List<Stand>(); rooms.Cells = pieces.Where(p => p.Piece.StartsWith("floor_") && Math.Abs(p.Y) < 0.5).Select(p => (p.X, p.Z)).Distinct().ToArray();
        foreach (var (cx, cz) in rooms.Cells)
            for (int a = 0; a < 4; a++)
                for (int b = 0; b < 4; b++)
                {
                    float x = cx - 0.75f + a * 0.5f, z = cz - 0.75f + b * 0.5f;
                    bare.Add((x, z)); if (!keep.Exists(k => Far(x, z, k.X, k.Z) < 0.42)) walk.Add((x, z));
                    if (InDoorway(x, 0, z, 1.3f, true) || keep.Exists(k => Far(x, z, k.X, k.Z) < 0.56) || seats.Exists(s => s.Y < 1 && Far(x, z, s.X, s.Z) < 0.5)) continue;
                    if (rooms.Cook is { } cook && Far(x, z, cook.X, cook.Z) < 0.5 || rooms.Work is { } work && Far(x, z, work.X, work.Z) < 0.5) continue;
                    floor.Add(new Stand(x, 0, z, (float)(Math.Atan2(focus.X - x, focus.Z - z) * 180 / Math.PI)));
                }
        rooms.Beds = beds.ToArray(); rooms.Bar = bar.ToArray(); rooms.Seats = seats.ToArray(); rooms.Floor = floor.OrderBy(s => Far(s.X, s.Z, focus.X, focus.Z)).ToArray();
        rooms._walk = walk.ToArray(); rooms._bare = new Rooms { _walk = bare.ToArray(), _inner = rooms._inner }; foreach (var (x, z) in held) if (rooms.Beside(x, z) is { } by) stops.Add((by, Pose.Reaches)); rooms.Stops = stops.ToArray();
        return rooms;
    }

    /// <summary>Where the bulk of a thing lies about its middle, as the kit models it, so that nobody is put through it.</summary>
    static (float X, float Z)[] Bulk(string piece) => piece switch
    {
        "bed" or "healer_cot" or "straw_pallet" => new[] { (0f, -0.6f), (0f, 0f), (0f, 0.6f) },
        "table" or "bench" or "workbench" or "tailor_table" or "bar_counter" or "bar_run" or "back_bar" or "bar_flap" or "sawmill_frame" => new[] { (-0.6f, 0f), (0f, 0f), (0.6f, 0f) },
        _ when piece.StartsWith("fireplace") => new[] { (-0.6f, -0.6f), (0f, -0.6f), (0.6f, -0.6f) },
        _ when piece.StartsWith("stairs") => new[] { (-0.8f, 0f), (0f, 0f), (0.8f, 0f), (0f, -0.5f), (0f, 0.5f) },
        _ => new[] { (0f, 0f) },
    };

    /// <summary>A place here on the map: where a building that stands on <paramref name="plot"/> has it, and the way a body faces there.</summary>
    public static (Point At, float Facing) On(in Plot plot, in Stand s)
    {
        double sin = Math.Sin(plot.Facing), cos = Math.Cos(plot.Facing);
        return (new(plot.At.X - s.X * sin + s.Z * cos, plot.At.Y + s.X * cos + s.Z * sin), (float)(plot.Facing + s.Face * Math.PI / 180));
    }

    /// <summary>
    /// Somebody's place here for what they are at, and how they are seen at it. <paramref name="slot"/> is their number among those who live here,
    /// and after them whoever has come in today: each has a patch of floor of their own, and the first of them a place in a bed and on a bench.
    /// Whoever lives here sits down on the floor for want of a seat; a caller stands.
    /// </summary>
    /// <param name="bench">They are at their trade, and the bench is free for them.</param>
    public (Stand At, Pose Pose) For(int slot, Pose pose, bool works, bool bench, bool dwells)
    {
        var patch = Floor.Length == 0 ? default : Floor[slot % Floor.Length];
        if (pose == Pose.Sleeps) return slot < Beds.Length ? (Beds[slot], pose) : (patch with { Y = 0.05f }, pose);
        if (pose == Pose.Cooks && Cook is { } hearth) return (hearth, pose);
        if (works) return (bench && Work is { } at ? at : patch, Pose.None);
        // Whoever comes into a house with a bar stands at it first, then takes a seat, and the rest stand about in twos and threes.
        if (!dwells && Bar.Length > 0 && pose is not (Pose.Warms or Pose.Plays))
        {
            if (slot < Bar.Length) return (Bar[slot], Pose.Talks); slot -= Bar.Length;
            if (slot >= Seats.Length && Company.Length > 0) return (Company[(slot - Seats.Length) % Company.Length], Pose.Talks);
        }
        if (pose is not (Pose.Warms or Pose.Plays) && slot < Seats.Length) return (Seats[slot], pose switch { Pose.Eats => Pose.Dines, Pose.Talks => Pose.Chats, Pose.Drinks => Pose.Drinks, _ => Pose.Seated });
        return (patch, pose switch { Pose.Drinks => Pose.Talks, Pose.None when dwells => Pose.Sits, _ => pose });
    }
}
