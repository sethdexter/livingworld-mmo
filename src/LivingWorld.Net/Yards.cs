using System.Numerics;
using System.Text.Json;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>All that one player has built by hand, and who else may build on it.</summary>
sealed class Yard
{
    /// <summary>Which of the land's settlers it belongs to.</summary>
    public required int Keeper; public Lots Lots = new();
    /// <summary>Those the keeper lets build here. They pay for what they put up, and may take down only that.</summary>
    public readonly HashSet<int> Helpers = new();
    /// <summary>Who put up what was not put up by the keeper.</summary>
    public readonly Dictionary<(int X, int Z, Laid Piece), int> By = new();
    /// <summary>Pieces marked out and not up yet, and what has been brought for each. They stop nobody and keep no rain off.</summary>
    public Lots Marks = new(); public readonly Dictionary<(int X, int Z, Laid Piece), Makings> Brought = new();
    /// <summary>What stands and what is marked out, as one, for aiming the next piece.</summary>
    public Lots Planned => Marks.All.Count == 0 ? Lots : new Lots { All = Lots.All.Concat(Marks.All).ToList() };
    public bool Lets(int who) => who == Keeper || Helpers.Contains(who);
}

/// <summary>How a door in a player's house is to somebody: shut but it opens to them, locked against them, broken in, or standing open.</summary>
public enum DoorIs : byte { Opens, Barred, Broken, Open }

/// <summary>A wall somebody has built, where it really stands once its house has bent. On the map, with the heights it stands between.</summary>
sealed record BuiltWall(Lot? Lot, Point A, Point B, double Bottom, double Top)
{
    /// <summary>For a door, the spot on the map the land knows it by. Shut, it stops everybody.</summary>
    public Point? Door;
    /// <summary>True for the bit of a side wall that gives way beside an open doorway, and must not beside a shut one.</summary>
    public bool Beside;
    /// <summary>Which side of it a spot is on: above nought, below it, or on it.</summary>
    public double Side(Point p) => (B.X - A.X) * (p.Y - A.Y) - (B.Y - A.Y) * (p.X - A.X);
    /// <summary>Whether going from one spot to another goes through it. At its ends it gives way a little, unless another wall goes on from there.</summary>
    public bool Crosses(Point from, Point to)
    {
        double rx = to.X - from.X, ry = to.Y - from.Y, sx = B.X - A.X, sy = B.Y - A.Y, over = rx * sy - ry * sx; if (Math.Abs(over) < 1e-9) return false;
        double t = ((A.X - from.X) * sy - (A.Y - from.Y) * sx) / over, u = ((A.X - from.X) * ry - (A.Y - from.Y) * rx) / over; return t is >= 0 and <= 1 && u is >= 0 and <= 1;
    }
    // As tall as somebody is over what they can step on, as the game has it (Player).
    const double Steps = 0.6, Tall = 1.3;
    /// <summary>Whether it stops somebody whose feet are so high up.</summary>
    /// <param name="over">True for what goes over a fence.</param>
    public bool Stops(Point from, Point to, double up, bool over) => (!over || Top - Bottom > 2) && up + Steps < Top && up + Tall > Bottom && Crosses(from, to);
    public double Off(Point p) { double dx = B.X - A.X, dy = B.Y - A.Y, t = Math.Clamp(((p.X - A.X) * dx + (p.Y - A.Y) * dy) / Math.Max(1e-9, dx * dx + dy * dy), 0, 1); return Map.Distance(p, new(A.X + t * dx, A.Y + t * dy)); }
}

/// <summary>Everything the players have built, whose it is, and where its walls are.</summary>
sealed class Yards
{
    /// <summary>How far from their feet a player can build, as the game has it, and a little for the line between.</summary>
    public const double Reach = 14, Slack = 2;
    /// <summary>More than this one player cannot have standing: some pieces cost nothing.</summary>
    public const int MostPieces = 4000;
    // As the view stands and bends a hand-built house (Houses.Footing, Built.Bend).
    const float Footing = 0.16f, HalfWidth = 10, Eaves = 8 * Lots.Storey; const double Tall = 1.3;
    /// <summary>Walls give way this much at an end where nothing goes on, and at a corner, so that nobody who went round is taken to have gone through.</summary>
    const double FreeEnd = 0.35, Corner = 0.15;
    const int Square = 16;

    /// <summary>The names of the pieces, in an order both ends have.</summary>
    public static readonly string[] Names = Lots.Parts.Select(p => p.Piece).Concat(Lots.Parts.Select(p => p.Mirror).OfType<string>()).Distinct().ToArray();
    static readonly Dictionary<string, int> Numbers = Names.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => x.i);

    /// <summary>Goes up with every change, to what stands or to who may build.</summary>
    public int Version;
    readonly Dictionary<int, Yard> _all = new(); readonly Dictionary<Lot, List<BuiltWall>> _ofLot = new(); readonly Dictionary<Lot, List<(Laid Piece, BuiltWall Wall)>> _doors = new();
    /// <summary>Whether a door is shut to somebody who comes from a spot. The land knows; until it is asked, every door stands open.</summary>
    public Func<BuiltWall, Point, int, bool> Bars = (_, _, _) => false;
    readonly Dictionary<(int, int), List<BuiltWall>> _walls = new();
    public IEnumerable<Yard> All => _all.Values;
    public Yard Of(int keeper) => _all.TryGetValue(keeper, out var y) ? y : _all[keeper] = new Yard { Keeper = keeper };
    public Yard? Find(int keeper) => _all.GetValueOrDefault(keeper);
    /// <summary>The seats and beds among what players have built, near a spot.</summary>
    public IEnumerable<Perch> Perches(Point by)
    {
        foreach (var y in _all.Values) foreach (var lot in y.Lots.All)
        {
            var near = lot.Pieces.Where(p => p.Piece is "bench" or "bed" or "table" && Math.Abs(lot.X + p.X - by.X) < 4 && Math.Abs(lot.Z + p.Z + by.Y) < 4).ToList(); if (near.Count == 0) continue;
            var rooms = Rooms.Of(near, 0); var wonk = new Wonk(lot.Seed, HalfWidth, Eaves);
            foreach (var (kind, all) in new[] { (Rests.Seat, rooms.Seats), (Rests.Bed, rooms.Beds) })
                foreach (var s in all) { var at = wonk.Bend(new Vector3(s.X, s.Y, s.Z)); yield return new(kind, new(lot.X + at.X, -(lot.Z + at.Z)), at.Y + Footing, (float)((s.Face - 90) * Math.PI / 180), -1, y.Keeper); }
        }
    }

    /// <summary>The middles of the squares of ground a yard stands on, for the land to keep clear.</summary>
    public static Point[] Ground(Yard y)
    {
        var cells = new HashSet<(int X, int Z)>(); foreach (var lot in y.Lots.All) foreach (var p in lot.Pieces) if (Lots.FloorOf(p) == 0) cells.Add(((int)MathF.Floor((lot.X + p.X) / 2), (int)MathF.Floor((lot.Z + p.Z) / 2)));
        return cells.OrderBy(c => c).Select(c => new Point(c.X * 2 + 1, -(c.Z * 2 + 1))).ToArray();
    }

    // ---- walls ----

    /// <summary>A lot has changed: works out its walls anew. One that is gone has none.</summary>
    public void Changed(Lot lot)
    {
        if (_ofLot.Remove(lot, out var had)) foreach (var w in had) if (_walls.TryGetValue(In(w), out var here)) { here.Remove(w); if (here.Count == 0) _walls.Remove(In(w)); }
        var wonk = new Wonk(lot.Seed, HalfWidth, Eaves); var doors = new List<(Laid, BuiltWall)>(); var now = Standing(lot, lot.Pieces, v => { var bent = wonk.Bend(v); return new(lot.X + bent.X, -(lot.Z + bent.Z)); }, doors);
        if (doors.Count > 0) _doors[lot] = doors; else _doors.Remove(lot); if (now.Count == 0) return; _ofLot[lot] = now;
        foreach (var w in now) { if (!_walls.TryGetValue(In(w), out var here)) _walls[In(w)] = here = new(); here.Add(w); }
    }
    /// <summary>The walls among some pieces of one building, each a little shorter where somebody may pass its end.</summary>
    /// <param name="at">Where on the map a spot of the straight plan ends up.</param>
    /// <param name="doors">Filled with the doors at ground level, which are then among the walls too, each with what gives way beside it.</param>
    internal static List<BuiltWall> Standing(Lot? lot, IEnumerable<Laid> pieces, Func<Vector3, Point> at, List<(Laid Piece, BuiltWall Wall)>? doors = null)
    {
        var ends = new Dictionary<(int, int, int), List<Vector2>>(); var plan = new List<(Laid P, Vector2 A, Vector2 B)>(); var now = new List<BuiltWall>();
        foreach (var p in pieces) if (Lots.IsWall(p.Piece)) { var (a, b) = Line(p); plan.Add((p, a, b)); Ends(p, a).Add(b - a); Ends(p, b).Add(a - b); }
        foreach (var (p, a, b) in plan) { var way = Vector2.Normalize(b - a); now.Add(new BuiltWall(lot, At(a + way * Gives(p, a, b - a), p.Y), At(b - way * Gives(p, b, a - b), p.Y), Footing + p.Y, Footing + p.Y + (Lots.IsLow(p.Piece) ? 1.1 : Lots.Storey))); }
        if (lot != null && doors != null) foreach (var p in pieces) if (IsDoor(p))
        {
            var (a, b) = Line(p); var knows = new Point(lot.X + p.X, -(lot.Z + p.Z)); BuiltWall Shut(Vector2 from, Vector2 to, bool beside) => new(lot, At(from, p.Y), At(to, p.Y), Footing + p.Y, Footing + p.Y + Lots.Storey) { Door = knows, Beside = beside };
            var door = Shut(a, b, false); doors.Add((p, door)); now.Add(door);
            foreach (var (end, along) in new[] { (a, b - a), (b, a - b) }) if (ends.TryGetValue(Key(p, end), out var next)) foreach (var o in next) now.Add(Shut(end, end + Vector2.Normalize(o) * (float)FreeEnd, Vector2.Dot(Vector2.Normalize(o), Vector2.Normalize(along)) > -0.99f));
        }
        return now;
        static (int, int, int) Key(in Laid p, Vector2 at) => ((int)MathF.Round(at.X * 4), (int)MathF.Round(at.Y * 4), (int)MathF.Round(p.Y * 4));
        List<Vector2> Ends(in Laid p, Vector2 at) { var key = Key(p, at); return ends.TryGetValue(key, out var l) ? l : ends[key] = new(); }
        float Gives(in Laid p, Vector2 at, Vector2 away) { var there = Ends(p, at); return (float)(there.Count < 2 ? FreeEnd : there.Any(o => Vector2.Dot(Vector2.Normalize(o), Vector2.Normalize(away)) < -0.99f) ? 0 : Corner); }
        Point At(Vector2 v, float y) => at(new Vector3(v.X, y + 1, v.Y));
    }
    /// <summary>A door at ground level, as the land counts them (Realm.DoorsIn).</summary>
    public static bool IsDoor(in Laid p) => Lots.FloorOf(p) == 0 && p.Piece.Contains("_door") && !p.Piece.StartsWith("partition") && Lots.PartOf(p.Piece) is { Role: Role.Wall, Fit: Fit.Edge };
    public IReadOnlyList<(Laid Piece, BuiltWall Wall)> DoorsOf(Lot lot) => _doors.TryGetValue(lot, out var some) ? some : Array.Empty<(Laid, BuiltWall)>();
    /// <summary>A wall's two ends on its lot's straight plan.</summary>
    internal static (Vector2 A, Vector2 B) Line(in Laid p)
    {
        float t = p.Turn * MathF.PI / 180, c = MathF.Cos(t), s = MathF.Sin(t); var half = Lots.PartOf(p.Piece)!.Fit == Fit.Diagonal ? new Vector2(c - s, -s - c) : new Vector2(c, -s); var at = new Vector2(p.X, p.Z); return (at - half, at + half);
    }
    static (int, int) In(BuiltWall w) => ((int)Math.Floor((w.A.X + w.B.X) / 2 / Square), (int)Math.Floor((w.A.Y + w.B.Y) / 2 / Square));

    /// <summary>Whether a wall stands between two spots for somebody whose feet are so high up.</summary>
    /// <param name="over">True for what goes over a fence: a blow, or a troll.</param>
    /// <param name="who">Whose feet they are. Nobody's, for a blow or a hand held out.</param>
    /// <param name="bars">Which doors stop them, if not all that are shut.</param>
    public bool Between(Point a, Point b, double up, bool over, int who = -1, Func<BuiltWall, Point, int, bool>? bars = null)
    {
        bars ??= Bars;         if (_walls.Count == 0) return false; int x0 = (int)Math.Floor((Math.Min(a.X, b.X) - 2) / Square), x1 = (int)Math.Floor((Math.Max(a.X, b.X) + 2) / Square), y0 = (int)Math.Floor((Math.Min(a.Y, b.Y) - 2) / Square), y1 = (int)Math.Floor((Math.Max(a.Y, b.Y) + 2) / Square);
        for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) if (_walls.TryGetValue((x, y), out var here)) foreach (var w in here) if (w.Stops(a, b, up, over) && (w.Door == null || bars(w, a, who))) return true;
        return false;
    }
    /// <summary>Whether a piece put up here would go through somebody who stands there.</summary>
    public static bool Through(in Aim aim, Point who, double up)
    {
        if (aim.Part.Role is not (Role.Wall or Role.Thing or Role.Chimney or Role.Stairs) || up + Tall < Footing + aim.Y || up > Footing + aim.Y + 2.4) return false;
        if (aim.Part.Role != Role.Wall) return Map.Distance(who, new(aim.X, -aim.Z)) < 0.9;
        var (a, b) = Line(new Laid(aim.Part.Piece, aim.X, aim.Y, aim.Z, aim.Turn)); return new BuiltWall(null, new(a.X, -a.Y), new(b.X, -b.Y), 0, 0).Off(who) < 0.6;
    }

    // ---- over the line ----

    /// <summary>One lot as a player is told of it. With no pieces, it is gone.</summary>
    public static void Write(BinaryWriter to, int yard, bool may, Lot lot, bool gone, Func<Laid, DoorIs>? door = null)
    {
        to.Write(yard); to.Write(may); to.Write(lot.X); to.Write(lot.Z); to.Write((ushort)(gone ? 0 : lot.Pieces.Count)); if (gone) return;
        foreach (var p in lot.Pieces) { to.Write((ushort)Numbers[p.Piece]); to.Write((short)MathF.Round(p.X * 4)); to.Write(p.Y); to.Write((short)MathF.Round(p.Z * 4)); to.Write((byte)(p.Turn / 45 | (door != null && IsDoor(p) ? (int)door(p) : 0) << 4)); to.Write((byte)Lots.FloorOf(p)); }
    }
    public static (int Yard, bool May, Lot Lot, List<(Laid Piece, DoorIs Is)> Doors) Read(BinaryReader from)
    {
        int yard = from.ReadInt32(); bool may = from.ReadBoolean(); var lot = new Lot { X = from.ReadInt32(), Z = from.ReadInt32() }; int n = from.ReadUInt16(); var doors = new List<(Laid, DoorIs)>();
        for (int i = 0; i < n; i++) { string name = Names[from.ReadUInt16()]; float x = from.ReadInt16() / 4f, y = from.ReadSingle(), z = from.ReadInt16() / 4f; int turn = from.ReadByte(); lot.Pieces.Add(new Laid(name, x, y, z, (turn & 7) * 45, from.ReadByte(), true)); if (turn >> 4 != 0) doors.Add((lot.Pieces[^1], (DoorIs)(turn >> 4))); }
        return (yard, may, lot, doors);
    }

    internal static void WriteMark(BinaryWriter to, Marked m) { to.Write(m.Yard); to.Write(m.LotX); to.Write(m.LotZ); to.Write((ushort)Numbers[m.Piece.Piece]); to.Write(m.Piece.X); to.Write(m.Piece.Y); to.Write(m.Piece.Z); to.Write((ushort)m.Piece.Turn); to.Write((byte)Lots.FloorOf(m.Piece)); to.Write((byte)m.Planks); to.Write((byte)m.Blocks); to.Write((byte)m.Many); to.Write((byte)m.Of); }
    internal static Marked ReadMark(BinaryReader from) => new(from.ReadInt32(), from.ReadInt32(), from.ReadInt32(), new Laid(Names[from.ReadUInt16()], from.ReadSingle(), from.ReadSingle(), from.ReadSingle(), from.ReadUInt16(), from.ReadByte()), from.ReadByte(), from.ReadByte(), from.ReadByte(), (Ware)from.ReadByte());

    // ---- keeping ----

    sealed record KeptPiece(int X, int Z, Laid Piece, int By); sealed record KeptYard(int Keeper, int[] Helpers, string Lots, KeptPiece[] Others, string? Marks = null, KeptLoad[]? Brought = null); sealed record KeptLoad(int X, int Z, Laid Piece, int Planks, int Blocks, int Many = 0, Ware Of = default);
    public string Save() => JsonSerializer.Serialize(_all.Values.Where(y => y.Lots.All.Count > 0 || y.Marks.All.Count > 0 || y.Helpers.Count > 0).Select(y => new KeptYard(y.Keeper, y.Helpers.ToArray(), y.Lots.Save(), y.By.Select(b => new KeptPiece(b.Key.X, b.Key.Z, b.Key.Piece, b.Value)).ToArray(), y.Marks.All.Count > 0 ? y.Marks.Save() : null, y.Brought.Select(b => new KeptLoad(b.Key.X, b.Key.Z, b.Key.Piece, b.Value.Planks, b.Value.Blocks, b.Value.Many, b.Value.Of)).ToArray())));
    /// <exception cref="JsonException">That is not something this wrote.</exception>
    public void Load(string text, int settlers)
    {
        foreach (var k in JsonSerializer.Deserialize<KeptYard[]>(text)!)
        {
            if (k.Keeper < 0 || k.Keeper >= settlers) continue; var y = Of(k.Keeper); y.Lots = Lots.Load(k.Lots); y.Helpers.UnionWith(k.Helpers); foreach (var o in k.Others) y.By[(o.X, o.Z, o.Piece)] = o.By;
            if (k.Marks != null) y.Marks = Lots.Load(k.Marks); foreach (var b in k.Brought ?? Array.Empty<KeptLoad>()) y.Brought[(b.X, b.Z, b.Piece)] = new(b.Planks, b.Blocks, b.Many, b.Of);
            foreach (var lot in y.Lots.All) Changed(lot);
        }
    }
}
