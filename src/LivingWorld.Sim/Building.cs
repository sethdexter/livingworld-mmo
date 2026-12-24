using System.Text.Json;
using System.Text.Json.Serialization;
namespace LivingWorld.Sim;

/// <summary>How a piece of the building kit sits on the grid of 2 m cells.</summary>
public enum Fit
{
    /// <summary>In the middle of a cell: floors and roof slopes.</summary>
    Cell,
    /// <summary>On the line between two cells: walls, fences, beams, gables.</summary>
    Edge,
    /// <summary>Where four cells meet: posts.</summary>
    Corner,
    /// <summary>To half a metre, in quarter turns: stairs, which are a metre wide and go against a wall or beside a floor.</summary>
    Half,
    /// <summary>Anywhere, to a quarter of a metre: furniture and other loose things.</summary>
    Loose,
}

/// <summary>What a piece is to its building. Decides how high it sits and what it cannot share a place with.</summary>
public enum Role { Floor, Wall, Beam, Post, Stairs, Roof, Ridge, Gable, Chimney, Thing }

/// <summary>One kind of piece a builder can put up, and what it costs in sawn planks and cut stone.</summary>
public sealed record BuildPart(string Piece, string Label, string Group, Fit Fit, Role Role, int Planks = 0, int Blocks = 0);

/// <summary>
/// One piece put up by hand. Lengths are metres and the axes are the building kit's: x east, y up, z south.
/// Turn is in degrees about the upright, as the kit's plans give it.
/// </summary>
/// <param name="Floor">
/// The floor the builder was working on when the piece went up, from 0 for the ground. A roof that climbs several
/// steps is higher than the next floor's walls, so height alone does not say which floor a piece belongs to.
/// Null in a file written before floors were kept: <see cref="Lots.FloorOf"/> then goes by height.
/// </param>
public readonly record struct Laid(string Piece, float X, float Y, float Z, int Turn, int? Floor = null, bool Paid = false);

/// <summary>
/// One building put up by hand: pieces on the grid, measured from the spot where its first piece went.
/// A lot leans and sags as one, like a house of the town, so its pieces must stay near its middle.
/// </summary>
public sealed class Lot
{
    /// <summary>No piece stands further than this from the lot's middle, east-west or north-south.</summary>
    public const float Reach = 10;

    /// <summary>The lot's middle in the world. Always on a corner of the grid.</summary>
    public int X { get; init; }
    public int Z { get; init; }
    public List<Laid> Pieces { get; init; } = new();

    /// <summary>Which crooked shape the lot takes. Depends only on where it is, so it is the same every time the game is opened.</summary>
    [JsonIgnore] public int Seed => SeedAt(X, Z);
    public static int SeedAt(int x, int z) => (int)((uint)(x * 73856093 ^ z * 19349663) % Wonk.Seeds);

    /// <summary>The corner of the grid a new lot is measured from, if its first piece goes at this spot.</summary>
    public static (int X, int Z) MiddleFor(float x, float z) => ((int)MathF.Round(x / Lots.Cell) * (int)Lots.Cell, (int)MathF.Round(z / Lots.Cell) * (int)Lots.Cell);
    /// <summary>Goes up by one whenever a piece is added or taken away.</summary>
    [JsonIgnore] public int Version { get; internal set; }
}

/// <summary>Where a piece would go if the builder put it up now, and the lot it would join.</summary>
/// <param name="Lot">The lot it joins, or null if it would start a new one.</param>
/// <param name="X">World position, like <paramref name="Y"/> and <paramref name="Z"/>.</param>
/// <param name="Floor">The floor the builder is working on, from 0 for the ground.</param>
public readonly record struct Aim(BuildPart Part, Lot? Lot, float X, float Y, float Z, int Turn, int Floor = 0);

/// <summary>
/// Everything built by hand, anywhere in the world, and the rules for adding to it. Plain data and sums: the
/// view draws it and a server could keep it. One grid of 2 m cells covers the whole world, so buildings started
/// apart still line up when they meet.
/// </summary>
public sealed class Lots
{
    public const float Cell = 2, Storey = 3, RoofRise = 2.6f;
    /// <summary>The highest floor anything can be put on. The ground is floor 0.</summary>
    public const int TopFloor = 4;
    const float ChimneySunk = 0.79f;
    /// <summary>How far above its floor the top step of a roof may start: six steps is a building twelve cells deep.</summary>
    const float RoofTop = 6 * RoofRise + 0.1f;

    /// <summary>Every piece a builder can choose, in the order the build panel shows them.</summary>
    public static readonly BuildPart[] Parts =
    {
        new("wall_timber", "Timber wall", "Walls", Fit.Edge, Role.Wall, Planks: 4),
        new("wall_timber_window", "Timber, window", "Walls", Fit.Edge, Role.Wall, Planks: 4),
        new("wall_timber_door", "Timber, door", "Walls", Fit.Edge, Role.Wall, Planks: 5),
        new("wall_stone", "Stone wall", "Walls", Fit.Edge, Role.Wall, Blocks: 6),
        new("wall_stone_window", "Stone, window", "Walls", Fit.Edge, Role.Wall, Blocks: 5, Planks: 1),
        new("wall_stone_door", "Stone, door", "Walls", Fit.Edge, Role.Wall, Blocks: 4, Planks: 2),
        new("wall_brick", "Brick wall", "Walls", Fit.Edge, Role.Wall, Blocks: 6),
        new("wall_brick_window", "Brick, window", "Walls", Fit.Edge, Role.Wall, Blocks: 5, Planks: 1),
        new("wall_brick_door", "Brick, door", "Walls", Fit.Edge, Role.Wall, Blocks: 4, Planks: 2),
        new("wall_timber_shopfront_red", "Shop front, red", "Walls", Fit.Edge, Role.Wall, Planks: 8),
        new("wall_timber_shopfront_green", "Shop front, green", "Walls", Fit.Edge, Role.Wall, Planks: 8),

        new("floor_plank", "Floor", "Frame", Fit.Cell, Role.Floor, Planks: 3),
        new("post_oak", "Corner post", "Frame", Fit.Corner, Role.Post, Planks: 2),
        new("beam_oak", "Beam", "Frame", Fit.Edge, Role.Beam, Planks: 2),
        new("stairs_plank_steep", "Steep stairs", "Frame", Fit.Half, Role.Stairs, Planks: 6),
        new("stairs_plank", "Long stairs", "Frame", Fit.Half, Role.Stairs, Planks: 10),

        new("roof_thatch_slope", "Thatch", "Roof", Fit.Cell, Role.Roof, Planks: 2),
        new("roof_thatch_slope_end_l", "Thatch, left end", "Roof", Fit.Cell, Role.Roof, Planks: 2),
        new("roof_thatch_slope_end_r", "Thatch, right end", "Roof", Fit.Cell, Role.Roof, Planks: 2),
        new("roof_slate_slope", "Slate", "Roof", Fit.Cell, Role.Roof, Planks: 1, Blocks: 2),
        new("roof_slate_slope_end_l", "Slate, left end", "Roof", Fit.Cell, Role.Roof, Planks: 1, Blocks: 2),
        new("roof_slate_slope_end_r", "Slate, right end", "Roof", Fit.Cell, Role.Roof, Planks: 1, Blocks: 2),
        new("roof_ridge", "Ridge", "Roof", Fit.Edge, Role.Ridge, Planks: 1),
        new("gable_timber", "Gable", "Roof", Fit.Edge, Role.Gable, Planks: 3),
        new("gable_timber_block", "Gable block", "Roof", Fit.Edge, Role.Wall, Planks: 3),
        new("chimney_stone", "Chimney", "Roof", Fit.Cell, Role.Chimney, Blocks: 5),

        new("fence_plank", "Fence", "Yard", Fit.Edge, Role.Wall, Planks: 2),
        new("palisade_log", "Palisade", "Yard", Fit.Edge, Role.Wall, Planks: 6),
        new("well", "Well", "Yard", Fit.Loose, Role.Thing, Blocks: 10, Planks: 2),
        new("lantern_post", "Lantern", "Yard", Fit.Loose, Role.Thing, Planks: 2),
        new("signpost", "Signpost", "Yard", Fit.Loose, Role.Thing, Planks: 2),
        new("market_stall_red", "Stall, red", "Yard", Fit.Loose, Role.Thing, Planks: 8),
        new("market_stall_green", "Stall, green", "Yard", Fit.Loose, Role.Thing, Planks: 8),
        new("cart", "Cart", "Yard", Fit.Loose, Role.Thing, Planks: 8),
        new("wagon_covered", "Covered wagon", "Yard", Fit.Loose, Role.Thing, Planks: 14),
        new("boat_rowing", "Rowing boat", "Yard", Fit.Loose, Role.Thing, Planks: 10),
        new("notice_board", "Notice board", "Yard", Fit.Loose, Role.Thing, Planks: 3),

        new("table", "Table", "Indoors", Fit.Loose, Role.Thing, Planks: 3),
        new("bench", "Bench", "Indoors", Fit.Loose, Role.Thing, Planks: 2),
        new("bed", "Bed", "Indoors", Fit.Loose, Role.Thing, Planks: 4),
        new("barrel", "Barrel", "Indoors", Fit.Loose, Role.Thing, Planks: 2),
        new("crate", "Crate", "Indoors", Fit.Loose, Role.Thing, Planks: 2),
        new("sack", "Sack", "Indoors", Fit.Loose, Role.Thing),
        new("hay_bale", "Hay bale", "Indoors", Fit.Loose, Role.Thing),

        new("sawhorse", "Sawhorse", "Work", Fit.Loose, Role.Thing, Planks: 3),
        new("workbench", "Workbench", "Work", Fit.Loose, Role.Thing, Planks: 5),
        new("mason_bench", "Mason's bench", "Work", Fit.Loose, Role.Thing, Planks: 3, Blocks: 2),
        new("anvil", "Anvil", "Work", Fit.Loose, Role.Thing, Planks: 1, Blocks: 4),
        new("forge", "Forge", "Work", Fit.Loose, Role.Thing, Blocks: 8),
        new("loom", "Loom", "Work", Fit.Loose, Role.Thing, Planks: 6),
        new("herb_rack", "Herb rack", "Work", Fit.Loose, Role.Thing, Planks: 3),
        new("market_scales", "Scales", "Work", Fit.Loose, Role.Thing, Planks: 2, Blocks: 1),
        new("log_pile", "Log pile", "Work", Fit.Loose, Role.Thing),
        new("stone_pile", "Stone pile", "Work", Fit.Loose, Role.Thing),
        // A stack is made of what it shows, and gives it back when taken down: a way to lay by more than a pack holds.
        new("plank_stack", "Stack of planks", "Work", Fit.Loose, Role.Thing, Planks: 12),
        new("block_stack", "Stack of blocks", "Work", Fit.Loose, Role.Thing, Blocks: 5),
        new("ore_lump", "Heap of ore", "Work", Fit.Loose, Role.Thing),
    };

    static readonly Dictionary<string, BuildPart> ByPiece = Parts.ToDictionary(p => p.Piece);
    public static BuildPart? PartOf(string piece) => ByPiece.GetValueOrDefault(piece);

    public List<Lot> All { get; init; } = new();
    /// <summary>Goes up by one whenever anything is added or taken away anywhere.</summary>
    [JsonIgnore] public int Version { get; private set; }
    readonly List<(Lot Lot, Laid Piece)> _lately = new();

    // ---- where a piece goes ----

    /// <summary>
    /// Works out where a piece would go for a builder pointing at a spot on a floor. Grid pieces jump to the nearest
    /// place of their kind; roofs, ridges, gables and chimneys also find their height from the roof already there.
    /// </summary>
    /// <param name="x">Where the builder points, in world metres east.</param>
    /// <param name="z">Where the builder points, in world metres south.</param>
    /// <param name="floor">The floor being built on, from 0 for the ground.</param>
    /// <param name="turns">How many times the builder has turned the piece. Each turn is a quarter for grid pieces, an eighth for loose things, and the other face for a wall.</param>
    public Aim AimAt(BuildPart part, float x, float z, int floor, int turns)
    {
        floor = Math.Clamp(floor, 0, TopFloor);
        turns = (turns % 8 + 8) % 8;
        float y = floor * Storey, px, pz;
        int turn = turns % 4 * 90;
        switch (part.Fit)
        {
            case Fit.Cell:
                px = Middle(x); pz = Middle(z);
                break;
            case Fit.Corner:
                px = Line(x); pz = Line(z);
                break;
            case Fit.Half:
                px = MathF.Round(x * 2) / 2; pz = MathF.Round(z * 2) / 2;
                break;
            case Fit.Edge:
                // The nearer kind of line wins: one running east-west, or one running north-south.
                bool eastWest = Math.Abs(z - Line(z)) <= Math.Abs(x - Line(x));
                if (eastWest) { px = Middle(x); pz = Line(z); turn = z >= pz ? 0 : 180; }
                else { px = Line(x); pz = Middle(z); turn = x >= px ? 90 : 270; }
                if (part.Role == Role.Ridge) turn = eastWest ? 0 : 90;
                else
                {
                    if (part.Role == Role.Wall && InsideIs(px, y, pz, turn) is { } inside) turn = (inside + 180) % 360;     // a wall's face looks away from the room
                    if (part.Role == Role.Beam && Find(Role.Wall, px, pz, y - 0.1f, y + 0.1f, null) is { } wall) turn = wall.Turn;    // a beam goes on the outside of its wall
                    if (turns % 2 == 1) turn = (turn + 180) % 360;
                }
                break;
            default:
                px = MathF.Round(x * 4) / 4; pz = MathF.Round(z * 4) / 4;
                turn = turns * 45;
                break;
        }

        switch (part.Role)
        {
            case Role.Beam:
                y += Storey;        // a beam runs along the top of the wall under it
                break;
            case Role.Roof:
                // A slope one cell further in than another sits one rise higher, so a deep roof climbs in steps.
                var (dx, dz) = Ahead(turn);
                if (Find(Role.Roof, px + dx * Cell, pz + dz * Cell, y, y + RoofTop, turn, floor) is { } lower) y = lower.Y + RoofRise;
                break;
            case Role.Ridge:
                // A ridge caps the slopes that climb to its line: one whose eave is on the far side, to either hand.
                float highest = y;
                foreach (int side in turn == 0 ? new[] { 0, 180 } : new[] { 90, 270 })
                {
                    var (sx, sz) = Ahead(side);
                    if (Find(Role.Roof, px + sx, pz + sz, floor * Storey, floor * Storey + RoofTop, side, floor) is { } slope) highest = Math.Max(highest, slope.Y);
                }
                y = highest + RoofRise;
                break;
            case Role.Gable:
                // A gable is low at one end and high at the other: it takes its slant and its height from the roof slope beside it.
                foreach (var (sx, sz) in turn % 180 == 0 ? new[] { (0f, 1f), (0f, -1f) } : new[] { (1f, 0f), (-1f, 0f) })
                    if (Find(Role.Roof, px + sx, pz + sz, floor * Storey, floor * Storey + RoofTop, null, floor) is { } slope && slope.Turn % 180 != turn % 180)
                    { y = slope.Y; turn = (slope.Turn + 90) % 360; break; }
                break;
            case Role.Chimney:
                y = (Find(Role.Roof, px, pz, y, y + RoofTop, null, floor)?.Y ?? y) + ChimneySunk;
                break;
        }
        return new Aim(part, LotFor(px, pz), px, y, pz, turn, floor);
    }

    /// <summary>The middle of the cell a length falls in, and the nearest line between cells.</summary>
    static float Middle(float v) => MathF.Floor(v / Cell) * Cell + Cell / 2;
    static float Line(float v) => MathF.Round(v / Cell) * Cell;

    /// <summary>One step the way a piece turned so many degrees faces: its own +z.</summary>
    static (float X, float Z) Ahead(int turn) => ((turn % 360 + 360) % 360) switch { 0 => (0, 1), 90 => (1, 0), 180 => (0, -1), _ => (-1, 0) };

    /// <summary>For a wall line with a floor on just one side: the turn that faces that side. Null if both sides or neither have one.</summary>
    int? InsideIs(float x, float y, float z, int turn)
    {
        var (dx, dz) = Ahead(turn);
        bool front = Find(Role.Floor, x + dx, z + dz, y - 0.1f, y + 0.1f, null) != null, back = Find(Role.Floor, x - dx, z - dz, y - 0.1f, y + 0.1f, null) != null;
        return front == back ? null : front ? turn : (turn + 180) % 360;
    }

    /// <summary>A piece of a given role at a spot, between two heights, in world measure. The lowest if there are several.</summary>
    /// <param name="turn">If given, only a piece turned this way.</param>
    /// <param name="floor">If given, only a piece of this floor: a roof never rests on the roof of another storey.</param>
    Laid? Find(Role role, float x, float z, float from, float to, int? turn, int? floor = null)
    {
        Laid? found = null;
        foreach (var lot in All)
        {
            if (Math.Abs(x - lot.X) > Lot.Reach + Cell || Math.Abs(z - lot.Z) > Lot.Reach + Cell) continue;
            foreach (var p in lot.Pieces)
            {
                if (Math.Abs(lot.X + p.X - x) > 0.1f || Math.Abs(lot.Z + p.Z - z) > 0.1f || p.Y < from || p.Y > to) continue;
                if (turn is { } t && p.Turn != t) continue;
                if (PartOf(p.Piece)?.Role != role) continue;
                if (floor is { } f && FloorOf(p) != f) continue;
                if (found == null || p.Y < found.Value.Y) found = p with { X = lot.X + p.X, Z = lot.Z + p.Z };
            }
        }
        return found;
    }

    /// <summary>The lot a piece at a spot would join: the one with a piece nearest to it, if any lot reaches that far.</summary>
    Lot? LotFor(float x, float z)
    {
        Lot? best = null;
        float nearest = float.MaxValue;
        foreach (var lot in All)
        {
            if (Math.Abs(x - lot.X) > Lot.Reach || Math.Abs(z - lot.Z) > Lot.Reach) continue;
            foreach (var p in lot.Pieces)
            {
                float dx = lot.X + p.X - x, dz = lot.Z + p.Z - z, far = dx * dx + dz * dz;
                if (far < nearest) { nearest = far; best = lot; }
            }
        }
        return best;
    }

    /// <summary>Why a piece cannot go where it is aimed, in words for the builder, or null if it can.</summary>
    public string? Refusal(in Aim aim)
    {
        foreach (var lot in All)
        {
            if (Math.Abs(aim.X - lot.X) > Lot.Reach + Cell || Math.Abs(aim.Z - lot.Z) > Lot.Reach + Cell) continue;
            foreach (var p in lot.Pieces)
            {
                if (Math.Abs(lot.X + p.X - aim.X) > 0.1f || Math.Abs(lot.Z + p.Z - aim.Z) > 0.1f || Math.Abs(p.Y - aim.Y) > 0.1f) continue;
                if (PartOf(p.Piece) is not { } there) continue;
                bool same = there.Role == aim.Part.Role && aim.Part.Role switch
                {
                    Role.Thing => true,                     // two loose things on one spot stand in each other, whichever way they are turned
                    Role.Beam => p.Turn == aim.Turn,        // one beam for each face of a wall
                    _ => true,
                };
                if (same) return "Something stands there already.";
            }
        }
        return null;
    }

    // ---- putting up and taking down ----

    /// <summary>Puts a piece where it is aimed. False if something is in the way.</summary>
    /// <param name="paid">Whether its planks and blocks were paid for, which is what decides if they come back when it is taken down.</param>
    public bool Put(in Aim aim, bool paid = false)
    {
        if (Refusal(aim) != null) return false;
        // The lot is looked up afresh if the one the aim was worked out with has been taken down since.
        var lot = aim.Lot != null && All.Contains(aim.Lot) ? aim.Lot : LotFor(aim.X, aim.Z);
        if (lot == null)
        {
            var (x, z) = Lot.MiddleFor(aim.X, aim.Z);
            All.Add(lot = new Lot { X = x, Z = z });
        }
        var piece = new Laid(aim.Part.Piece, aim.X - lot.X, aim.Y, aim.Z - lot.Z, aim.Turn, aim.Floor, paid);
        lot.Pieces.Add(piece);
        _lately.Add((lot, piece));
        if (_lately.Count > 500) _lately.RemoveAt(0);
        lot.Version++; Version++;
        return true;
    }

    /// <summary>The piece on a floor nearest to a spot, if one is within reach of it.</summary>
    public (Lot Lot, Laid Piece)? Near(float x, float z, int floor, float within = 1.3f)
    {
        (Lot, Laid)? found = null;
        float nearest = within * within;
        foreach (var lot in All)
        {
            if (Math.Abs(x - lot.X) > Lot.Reach + Cell || Math.Abs(z - lot.Z) > Lot.Reach + Cell) continue;
            foreach (var p in lot.Pieces)
            {
                if (FloorOf(p) != floor) continue;
                float dx = lot.X + p.X - x, dz = lot.Z + p.Z - z, far = dx * dx + dz * dz;
                if (far < nearest) { nearest = far; found = (lot, p); }
            }
        }
        return found;
    }

    /// <summary>The floor a piece belongs to. A beam belongs to the floor whose walls it tops.</summary>
    public static int FloorOf(in Laid piece)
    {
        if (piece.Floor is { } kept) return kept;
        float y = PartOf(piece.Piece)?.Role == Role.Beam ? piece.Y - Storey : piece.Y;
        return (int)MathF.Floor((y + 0.05f) / Storey);
    }

    /// <summary>Takes a piece down. An emptied lot is forgotten.</summary>
    public bool Take(Lot lot, in Laid piece)
    {
        if (!lot.Pieces.Remove(piece)) return false;
        // It leaves the list of what can be taken back too, so that pieces long gone do not crowd out ones still standing.
        var taken = piece;
        int at = _lately.FindLastIndex(e => ReferenceEquals(e.Lot, lot) && e.Piece == taken);
        if (at >= 0) _lately.RemoveAt(at);
        if (lot.Pieces.Count == 0) All.Remove(lot);
        lot.Version++; Version++;
        return true;
    }

    /// <summary>Takes down the piece put up last that is still standing. False if there is none.</summary>
    public bool Undo() => Undo(out _);

    /// <summary>Takes down the piece put up last that is still standing, and says which it was.</summary>
    public bool Undo(out Laid taken)
    {
        while (_lately.Count > 0)
        {
            var (lot, piece) = _lately[^1];
            _lately.RemoveAt(_lately.Count - 1);
            if (Take(lot, piece)) { taken = piece; return true; }
        }
        taken = default;
        return false;
    }

    [JsonIgnore] public int Count => All.Sum(lot => lot.Pieces.Count);

    // ---- keeping ----

    static readonly JsonSerializerOptions Format = new() { WriteIndented = false, IncludeFields = false };

    public string Save() => JsonSerializer.Serialize(this, Format);

    /// <summary>Reads back what <see cref="Save"/> wrote. Pieces the game no longer knows, and lots left empty, are dropped.</summary>
    /// <exception cref="JsonException">The text is not a file this game wrote, or was cut short. Nothing is read from it.</exception>
    public static Lots Load(string text)
    {
        var lots = JsonSerializer.Deserialize<Lots>(text, Format);
        if (lots?.All == null) return new Lots();
        lots.All.RemoveAll(lot => lot?.Pieces == null);
        foreach (var lot in lots.All) lot.Pieces.RemoveAll(p => p.Piece == null || PartOf(p.Piece) == null);
        lots.All.RemoveAll(lot => lot.Pieces.Count == 0);
        return lots;
    }
}
