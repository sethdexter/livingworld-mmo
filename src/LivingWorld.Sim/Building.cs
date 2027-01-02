using System.Numerics;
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
    /// <summary>
    /// Across a cell from corner to corner, at 45 degrees: a diagonal wall, and the corner floor, beam, gable and roof
    /// that go with it. It stands at the middle of the cell and cuts one corner of it off.
    /// </summary>
    Diagonal,
}

/// <summary>What a piece is to its building. Decides how high it sits and what it cannot share a place with.</summary>
public enum Role { Floor, Wall, Beam, Post, Stairs, Roof, Ridge, Gable, Chimney, Thing, Ledge, Brace, Ladder }

/// <summary>
/// Where two roofs meet at a right angle. A hip is the outer corner: it falls away to two sides and is highest at the
/// corner between the other two. A valley is the inner corner of an L: lowest at one corner, climbing to the two far sides.
/// </summary>
public enum RoofCorner { None, Hip, Valley }

/// <summary>Planks, blocks and so many of one other ware: what a piece is made of, what lies by an outline, or what it still lacks.</summary>
public readonly record struct Makings(int Planks, int Blocks, int Many = 0, Ware Of = default)
{
    public bool None => Planks <= 0 && Blocks <= 0 && Many <= 0;
    public string Said
    {
        get
        {
            var all = new List<string>(); if (Planks > 0) all.Add(Labour.Count(Stuff.Plank, Planks)); if (Blocks > 0) all.Add(Labour.Count(Stuff.Block, Blocks)); if (Many > 0) all.Add(Realm.Counted(Many, Of));
            return all.Count == 0 ? "nothing" : all.Count == 1 ? all[0] : $"{string.Join(", ", all.SkipLast(1))} and {all[^1]}";
        }
    }
}

/// <summary>One kind of piece a builder can put up, and what it costs in sawn planks and cut stone.</summary>
/// <param name="Rise">
/// For a roof piece, how far it climbs across its cell, in metres: the piece one cell further in sits that much
/// higher. Nothing for a piece no roof steps up from, such as a spire. Left out, it is the kit's usual rise.
/// </param>
/// <param name="Mirror">
/// For a gable that shows a face to the street: the piece that takes its place at the other end of the roof, where
/// this one would have its back to the outside.
/// </param>
/// <param name="Corner">For a roof piece, whether it turns a corner, and which kind.</param>
/// <param name="Lift">How far above its floor the piece hangs, in metres: a shop sign is out of reach of heads.</param>
/// <param name="Hole">For a floor, true if it has a hole for the ladder in the cell below to come up through.</param>
public sealed record BuildPart(string Piece, string Label, string Group, Fit Fit, Role Role, int Planks = 0, int Blocks = 0, float Rise = -1, string? Mirror = null, RoofCorner Corner = RoofCorner.None, float Lift = 0, bool Hole = false, Ware Of = default, int Many = 0)
{
    /// <summary>What it is made of, in words.</summary>
    public string Takes => new Makings(Planks, Blocks, Many, Of).Said;
    /// <summary>How far a roof piece climbs across its cell. Nothing for anything that is not a roof.</summary>
    public float Climbs => Role != Role.Roof ? 0 : Rise >= 0 ? Rise : Lots.RoofRise;
}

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
    /// <summary>What a roof at half pitch climbs across a cell: lean-tos, sheds and porches.</summary>
    public const float LowRise = 1.3f;
    /// <summary>The highest floor anything can be put on. The ground is floor 0.</summary>
    public const int TopFloor = 4;
    const float ChimneySunk = 0.79f;
    /// <summary>How far above its floor the top step of a roof may start: twelve steps is a building twenty-six cells deep, more than two lots.</summary>
    const float RoofTop = 12 * RoofRise + 0.1f;

    /// <summary>Every piece a builder can choose, in the order the build panel shows them.</summary>
    public static readonly BuildPart[] Parts =
    {
        new("wall_timber", "Timber wall", "Timber", Fit.Edge, Role.Wall, Planks: 4),
        new("wall_timber_window", "Timber, window", "Timber", Fit.Edge, Role.Wall, Planks: 4),
        new("wall_timber_door", "Timber, door", "Timber", Fit.Edge, Role.Wall, Planks: 5),
        new("wall_stone", "Stone wall", "Stone", Fit.Edge, Role.Wall, Blocks: 6),
        new("wall_stone_window", "Stone, window", "Stone", Fit.Edge, Role.Wall, Blocks: 5, Planks: 1),
        new("wall_stone_door", "Stone, door", "Stone", Fit.Edge, Role.Wall, Blocks: 4, Planks: 2),
        new("wall_brick", "Brick wall", "Stone", Fit.Edge, Role.Wall, Blocks: 6),
        new("wall_brick_window", "Brick, window", "Stone", Fit.Edge, Role.Wall, Blocks: 5, Planks: 1),
        new("wall_brick_door", "Brick, door", "Stone", Fit.Edge, Role.Wall, Blocks: 4, Planks: 2),
        new("wall_timber_shopfront_red", "Shop front, red", "Timber", Fit.Edge, Role.Wall, Planks: 8),
        new("wall_timber_shopfront_green", "Shop front, green", "Timber", Fit.Edge, Role.Wall, Planks: 8),
        new("wall_timber_window_small", "Timber, small window", "Timber", Fit.Edge, Role.Wall, Planks: 4),
        new("wall_timber_window_tall", "Timber, tall window", "Timber", Fit.Edge, Role.Wall, Planks: 4),
        new("wall_timber_window_wide", "Timber, wide window", "Timber", Fit.Edge, Role.Wall, Planks: 4),
        new("wall_timber_window_shuttered", "Timber, shutters", "Timber", Fit.Edge, Role.Wall, Planks: 5),
        new("wall_timber_door_porch", "Timber, porch door", "Timber", Fit.Edge, Role.Wall, Planks: 7),
        new("wall_timber_door_wide", "Timber, wide door", "Timber", Fit.Edge, Role.Wall, Planks: 5),
        new("wall_stone_window_small", "Stone, small window", "Stone", Fit.Edge, Role.Wall, Blocks: 5, Planks: 1),
        new("wall_stone_window_shuttered", "Stone, shutters", "Stone", Fit.Edge, Role.Wall, Blocks: 5, Planks: 2),
        new("wall_stone_door_porch", "Stone, porch door", "Stone", Fit.Edge, Role.Wall, Blocks: 4, Planks: 4),

        // A corner cut off at 45 degrees: the wall across the cell, the half floor behind it, and what goes above.
        new("wall_timber_diagonal", "Diagonal, timber", "Angles", Fit.Diagonal, Role.Wall, Planks: 6),
        new("wall_timber_diagonal_window", "Diagonal, timber window", "Angles", Fit.Diagonal, Role.Wall, Planks: 6),
        new("wall_stone_diagonal", "Diagonal, stone", "Angles", Fit.Diagonal, Role.Wall, Blocks: 8),
        new("wall_stone_diagonal_window", "Diagonal, stone window", "Angles", Fit.Diagonal, Role.Wall, Blocks: 7, Planks: 1),
        new("floor_plank_corner", "Corner floor", "Angles", Fit.Diagonal, Role.Floor, Planks: 2),
        new("beam_oak_diagonal", "Diagonal beam", "Angles", Fit.Diagonal, Role.Beam, Planks: 3),
        new("gable_timber_diagonal", "Diagonal gable", "Angles", Fit.Diagonal, Role.Gable, Planks: 2),
        new("roof_thatch_hip_chamfer", "Thatch, cut corner", "Angles", Fit.Diagonal, Role.Roof, Planks: 2, Corner: RoofCorner.Hip),
        new("roof_slate_hip_chamfer", "Slate, cut corner", "Angles", Fit.Diagonal, Role.Roof, Planks: 1, Blocks: 2, Corner: RoofCorner.Hip),

        new("floor_plank", "Floor", "Frame", Fit.Cell, Role.Floor, Planks: 3),
        new("floor_plank_hatch", "Floor with a hatch", "Frame", Fit.Cell, Role.Floor, Planks: 3, Hole: true),
        new("ladder_plank", "Ladder", "Frame", Fit.Cell, Role.Ladder, Planks: 2),
        new("post_oak", "Corner post", "Frame", Fit.Corner, Role.Post, Planks: 2),
        new("beam_oak", "Beam", "Frame", Fit.Edge, Role.Beam, Planks: 2),
        new("stairs_plank_steep", "Steep stairs", "Frame", Fit.Half, Role.Stairs, Planks: 6),
        new("stairs_plank", "Long stairs", "Frame", Fit.Half, Role.Stairs, Planks: 10),
        new("stairs_outside", "Outside stairs", "Frame", Fit.Corner, Role.Stairs, Planks: 14),
        new("stairs_outside_r", "Outside stairs, other hand", "Frame", Fit.Corner, Role.Stairs, Planks: 14),
        new("balcony_plank", "Balcony", "Frame", Fit.Edge, Role.Ledge, Planks: 6),
        new("brace_oak_knee", "Knee braces", "Frame", Fit.Edge, Role.Brace, Planks: 1),

        new("roof_thatch_slope", "Thatch", "Thatch", Fit.Cell, Role.Roof, Planks: 2),
        new("roof_thatch_slope_end_l", "Thatch, left end", "Thatch", Fit.Cell, Role.Roof, Planks: 2),
        new("roof_thatch_slope_end_r", "Thatch, right end", "Thatch", Fit.Cell, Role.Roof, Planks: 2),
        new("roof_thatch_hip", "Thatch, outer corner", "Thatch", Fit.Cell, Role.Roof, Planks: 2, Corner: RoofCorner.Hip),
        new("roof_thatch_valley", "Thatch, inner corner", "Thatch", Fit.Cell, Role.Roof, Planks: 2, Corner: RoofCorner.Valley),
        new("dormer_thatch", "Thatch, dormer", "Thatch", Fit.Cell, Role.Roof, Planks: 4),
        new("roof_thatch_slope_low", "Thatch, low pitch", "Thatch", Fit.Cell, Role.Roof, Planks: 2, Rise: LowRise),
        new("roof_thatch_spire", "Thatch spire", "Thatch", Fit.Cell, Role.Roof, Planks: 5, Rise: 0),
        new("roof_ridge_thatch", "Thatch ridge", "Thatch", Fit.Edge, Role.Ridge, Planks: 1),

        new("roof_slate_slope", "Slate", "Slate", Fit.Cell, Role.Roof, Planks: 1, Blocks: 2),
        new("roof_slate_slope_end_l", "Slate, left end", "Slate", Fit.Cell, Role.Roof, Planks: 1, Blocks: 2),
        new("roof_slate_slope_end_r", "Slate, right end", "Slate", Fit.Cell, Role.Roof, Planks: 1, Blocks: 2),
        new("roof_slate_hip", "Slate, outer corner", "Slate", Fit.Cell, Role.Roof, Planks: 1, Blocks: 2, Corner: RoofCorner.Hip),
        new("roof_slate_valley", "Slate, inner corner", "Slate", Fit.Cell, Role.Roof, Planks: 1, Blocks: 2, Corner: RoofCorner.Valley),
        new("dormer_slate", "Slate, dormer", "Slate", Fit.Cell, Role.Roof, Planks: 3, Blocks: 2),
        new("roof_slate_slope_low", "Slate, low pitch", "Slate", Fit.Cell, Role.Roof, Planks: 1, Blocks: 2, Rise: LowRise),
        new("roof_slate_spire", "Slate spire", "Slate", Fit.Cell, Role.Roof, Planks: 3, Blocks: 4, Rise: 0),
        new("roof_ridge", "Slate ridge", "Slate", Fit.Edge, Role.Ridge, Planks: 1),

        new("gable_timber", "Gable", "Roof", Fit.Edge, Role.Gable, Planks: 3),
        new("gable_timber_block", "Gable block", "Roof", Fit.Edge, Role.Wall, Planks: 3),
        new("gable_timber_low", "Low gable", "Roof", Fit.Edge, Role.Gable, Planks: 2, Mirror: "gable_timber_low_r"),
        new("chimney_stone", "Chimney", "Roof", Fit.Cell, Role.Chimney, Blocks: 5),
        new("chimney_stone_tall", "Tall chimney", "Roof", Fit.Cell, Role.Chimney, Blocks: 8),
        new("chimney_brick_crooked", "Crooked chimney", "Roof", Fit.Cell, Role.Chimney, Blocks: 7),

        new("fence_plank", "Plank fence", "Yard", Fit.Edge, Role.Wall, Planks: 2),
        new("fence_rail", "Rail fence", "Yard", Fit.Edge, Role.Wall, Planks: 1),
        new("fence_wattle", "Wattle fence", "Yard", Fit.Edge, Role.Wall, Planks: 1),
        new("fence_gate", "Gate", "Yard", Fit.Edge, Role.Wall, Planks: 2),
        new("palisade_log", "Palisade", "Yard", Fit.Edge, Role.Wall, Planks: 6),
        new("wall_drystone", "Drystone wall", "Yard", Fit.Edge, Role.Wall, Blocks: 3),
        new("wall_drystone_gap", "Drystone, gap", "Yard", Fit.Edge, Role.Wall, Blocks: 2),
        new("hedge", "Hedge", "Yard", Fit.Edge, Role.Wall, Planks: 1),
        new("hitching_post", "Hitching rail", "Yard", Fit.Edge, Role.Wall, Planks: 2),
        new("washing_line", "Washing line", "Yard", Fit.Edge, Role.Wall, Planks: 1),
        new("gravestone", "Gravestone", "Yard", Fit.Loose, Role.Thing, Blocks: 1),
        new("grave_cross", "Grave cross", "Yard", Fit.Loose, Role.Thing, Planks: 1),
        new("well", "Well", "Street", Fit.Loose, Role.Thing, Blocks: 10, Planks: 2),
        new("lantern_post", "Lantern", "Street", Fit.Loose, Role.Thing, Planks: 2),
        new("signpost", "Signpost", "Street", Fit.Loose, Role.Thing, Planks: 2),
        new("market_stall_red", "Stall, red", "Work", Fit.Loose, Role.Thing, Planks: 8),
        new("market_stall_green", "Stall, green", "Work", Fit.Loose, Role.Thing, Planks: 8),
        new("cart", "Cart", "Street", Fit.Loose, Role.Thing, Planks: 10),
        new("wagon_covered", "Covered wagon", "Street", Fit.Loose, Role.Thing, Planks: 14),
        new("boat_rowing", "Rowing boat", "Street", Fit.Loose, Role.Thing, Planks: 10),
        new("notice_board", "Notice board", "Street", Fit.Loose, Role.Thing, Planks: 3),
        new("camp_tent", "Tent", "Street", Fit.Loose, Role.Thing, Of: Ware.Cloth, Many: 3),      // of cloth or hides and poles, by the realm's own rule
        new("hanging_sign", "Hanging sign", "Street", Fit.Edge, Role.Ledge, Planks: 1, Lift: 2.5f),
        new("sign_loaf", "Sign with a loaf", "Street", Fit.Edge, Role.Ledge, Planks: 1, Lift: 2.5f),
        new("sign_hammer", "Sign with a hammer", "Street", Fit.Edge, Role.Ledge, Planks: 1, Lift: 2.5f),
        new("sign_boot", "Sign with a boot", "Street", Fit.Edge, Role.Ledge, Planks: 1, Lift: 2.5f),
        new("sign_shears", "Sign with shears", "Street", Fit.Edge, Role.Ledge, Planks: 1, Lift: 2.5f),
        new("sign_cup", "Sign with a cup", "Street", Fit.Edge, Role.Ledge, Planks: 1, Lift: 2.5f),
        new("sign_book", "Sign with a book", "Street", Fit.Edge, Role.Ledge, Planks: 1, Lift: 2.5f),

        new("partition_timber", "Inside wall", "Indoors", Fit.Edge, Role.Wall, Planks: 3),
        new("partition_timber_door", "Inside wall, doorway", "Indoors", Fit.Edge, Role.Wall, Planks: 3),
        new("partition_plank", "Plank wall", "Indoors", Fit.Edge, Role.Wall, Planks: 2),
        new("fireplace_stone", "Fireplace", "Indoors", Fit.Edge, Role.Ledge, Planks: 1, Blocks: 8),
        new("table", "Table", "Indoors", Fit.Loose, Role.Thing, Planks: 3),
        new("bench", "Bench", "Indoors", Fit.Loose, Role.Thing, Planks: 2),
        new("bed", "Bed", "Indoors", Fit.Loose, Role.Thing, Planks: 4, Of: Ware.Cloth, Many: 1),
        new("barrel", "Barrel", "Indoors", Fit.Loose, Role.Thing, Planks: 2),
        new("crate", "Crate", "Indoors", Fit.Loose, Role.Thing, Planks: 2),
        new("sack", "Sack", "Indoors", Fit.Loose, Role.Thing, Of: Ware.Cloth, Many: 1),
        new("cupboard", "Cupboard", "Indoors", Fit.Loose, Role.Thing, Planks: 3),
        new("trunk_travel", "Trunk", "Indoors", Fit.Loose, Role.Thing, Planks: 3),
        new("pack_basket", "Basket", "Indoors", Fit.Loose, Role.Thing),
        new("cloth_shelf", "Shelf", "Indoors", Fit.Loose, Role.Thing, Planks: 2),
        new("hay_bale", "Hay bale", "Indoors", Fit.Loose, Role.Thing, Of: Ware.Grain, Many: 5),

        new("sawhorse", "Sawhorse", "Work", Fit.Loose, Role.Thing, Planks: 3),
        new("workbench", "Workbench", "Work", Fit.Loose, Role.Thing, Planks: 5),
        new("mason_bench", "Mason's bench", "Work", Fit.Loose, Role.Thing, Planks: 3, Blocks: 2),
        new("anvil", "Anvil", "Work", Fit.Loose, Role.Thing, Planks: 1, Blocks: 4),
        new("forge", "Forge", "Work", Fit.Loose, Role.Thing, Blocks: 8),
        new("bread_oven", "Bread oven", "Work", Fit.Loose, Role.Thing, Blocks: 8),
        new("loom", "Loom", "Work", Fit.Loose, Role.Thing, Planks: 6),
        new("herb_rack", "Herb rack", "Work", Fit.Loose, Role.Thing, Planks: 3),
        new("butcher_block", "Butcher's block", "Work", Fit.Loose, Role.Thing, Planks: 4),
        new("tailor_table", "Cutting table", "Work", Fit.Loose, Role.Thing, Planks: 4),
        new("brewing_vat", "Brewing vat", "Work", Fit.Loose, Role.Thing, Planks: 6),
        new("tanning_vat", "Tanning vat", "Work", Fit.Loose, Role.Thing, Planks: 5),
        new("bar_counter", "Bar", "Work", Fit.Loose, Role.Thing, Planks: 14, Of: Ware.Pot, Many: 8),      // as an innkeeper's kit (Callings); written out, for the two must not wait on each other as the game starts
        new("writing_desk", "Writing desk", "Work", Fit.Loose, Role.Thing, Planks: 4),
        new("candle_table", "Candle table", "Work", Fit.Loose, Role.Thing, Planks: 3),
        new("trough", "Water trough", "Work", Fit.Loose, Role.Thing, Planks: 3),
        new("chest_ironbound", "Ironbound chest", "Work", Fit.Loose, Role.Thing, Planks: 4),
        new("market_scales", "Scales", "Work", Fit.Loose, Role.Thing, Planks: 2, Blocks: 1),
        new("log_pile", "Log pile", "Work", Fit.Loose, Role.Thing, Of: Ware.Log, Many: 6),
        new("stone_pile", "Stone pile", "Work", Fit.Loose, Role.Thing, Of: Ware.Stone, Many: 6),
        // A pile or a stack is made of what it shows, and gives it back when taken down: a way to lay by more than a pack holds.
        new("plank_stack", "Stack of planks", "Work", Fit.Loose, Role.Thing, Planks: 12),
        new("block_stack", "Stack of blocks", "Work", Fit.Loose, Role.Thing, Blocks: 5),
        new("ore_lump", "Heap of ore", "Work", Fit.Loose, Role.Thing, Of: Ware.Ore, Many: 6),
    };

    /// <summary>Pieces that go up without being chosen: the other-handed twin of a gable, which the game picks when it is needed.</summary>
    static readonly BuildPart[] Twins =
    {
        new("gable_timber_low_r", "Low gable", "Roof", Fit.Edge, Role.Gable, Planks: 2, Mirror: "gable_timber_low"),
    };

    static readonly Dictionary<string, BuildPart> ByPiece = Parts.Concat(Twins).ToDictionary(p => p.Piece);
    public static BuildPart? PartOf(string piece) => ByPiece.GetValueOrDefault(piece);

    public List<Lot> All { get; init; } = new();
    /// <summary>Goes up by one whenever anything is added or taken away anywhere.</summary>
    [JsonIgnore] public int Version { get; private set; }
    readonly List<(Lot Lot, Laid Piece)> _lately = new();

    // Half sizes in the kit's local x and z, and the centre where the mesh is off its origin.
    static readonly Dictionary<string, Foot> Feet = new()
    {
        ["gravestone"] = new(.5f, 1.033f, 0, .867f), ["grave_cross"] = new(.45f, .925f, 0, .875f),
        ["well"] = new(1.2f, 1), ["lantern_post"] = new(.15f, .37f, 0, .3f), ["signpost"] = new(.85f, .07f, .05f),
        ["market_stall_red"] = new(1.38f, .945f, 0, .105f), ["market_stall_green"] = new(1.38f, .945f, 0, .105f),
        ["cart"] = new(1.116f, 2.354f, 0, 1.001f), ["wagon_covered"] = new(1.246f, 3.342f, 0, 1.183f),
        ["boat_rowing"] = new(.8f, 2.05f, 0, .05f), ["notice_board"] = new(.9f, .2f), ["camp_tent"] = new(1.1f, 1.3f),
        ["table"] = new(.9f, .45f), ["bench"] = new(.8f, .18f), ["bed"] = new(.5f, 1.06f),
        ["barrel"] = new(.38f, .38f), ["crate"] = new(.35f, .35f), ["sack"] = new(.3f, .25f),
        ["cupboard"] = new(.553f, .275f, .055f, -.005f), ["trunk_travel"] = new(.47f, .305f, 0, .005f),
        ["pack_basket"] = new(.29f, .29f, 0, -.27f), ["cloth_shelf"] = new(.8f, .2f), ["hay_bale"] = new(.6f, .35f),
        ["sawhorse"] = new(.85f, .3f, -.05f), ["workbench"] = new(.9f, .45f), ["mason_bench"] = new(.85f, .4f),
        ["anvil"] = new(.4f, .26f, .1f), ["forge"] = new(.85f, .6f), ["bread_oven"] = new(.9f, .9f),
        ["loom"] = new(.7f, .4f), ["herb_rack"] = new(.6f, .05f), ["butcher_block"] = new(.428f, .439f, .022f),
        ["tailor_table"] = new(1, .45f), ["brewing_vat"] = new(.82f, .78f), ["tanning_vat"] = new(.952f, .906f),
        ["bar_counter"] = new(1.55f, .925f, 0, -.425f), ["writing_desk"] = new(.55f, .671f, 0, .321f),
        ["candle_table"] = new(.32f, .32f), ["chest_ironbound"] = new(.47f, .32f, 0, .01f),
        ["market_scales"] = new(.68f, .2f), ["log_pile"] = new(1, .584f), ["stone_pile"] = new(.35f, .62f),
        ["plank_stack"] = new(1, .49f, 0, -.01f), ["block_stack"] = new(.77f, .22f, .15f),
        ["ore_lump"] = new(.544f, .42f, .07f, .131f), ["fireplace_stone"] = new(.85f, .5f, 0, -.6f),
    };

    static Vector2 Facing(int turn)
    {
        var (s, c) = MathF.SinCos(turn * (MathF.PI / 180));
        return new(s, c);
    }
    static Vector2 Right(Vector2 face) => new(face.Y, -face.X);
    readonly record struct Foot(float Width, float Depth, float X = 0, float Z = 0)
    {
        public Vector2 Centre(Vector2 face) => X * Right(face) + Z * face;
        public float Reach(Vector2 face, Vector2 axis) => Width * Math.Abs(Vector2.Dot(Right(face), axis)) + Depth * Math.Abs(Vector2.Dot(face, axis));
    }

    /// <summary>A piece set down a hand's breadth into a wall is shoved clear of it, by half a metre at most.</summary>
    (float X, float Z) OutOfWalls(Foot foot, Vector2 spot, int floor, int turn)
    {
        var face = Facing(turn); var first = spot;
        for (int i = 0; i < 3; i++)
        {
            bool moved = false;
            foreach (var lot in All) if (Math.Abs(lot.X - spot.X) < Lot.Reach + 6 && Math.Abs(lot.Z - spot.Y) < Lot.Reach + 6) foreach (var p in lot.Pieces)
            {
                var gap = spot - new Vector2(lot.X + p.X, lot.Z + p.Z); if (gap.LengthSquared() > 25 || FloorOf(p) != floor || PartOf(p.Piece) is not { Role: Role.Wall } wall) continue;
                bool diagonal = wall.Fit == Fit.Diagonal; int across = p.Turn + (diagonal ? 45 : 0); if (!Overlap(foot, turn, new(diagonal ? MathF.Sqrt(2) : 1, .1f), across, gap.X, gap.Y)) continue;
                var normal = Facing(across); float off = Vector2.Dot(gap + foot.Centre(face), normal); if (off < 0) { normal = -normal; off = -off; }
                spot += normal * (.1002f + foot.Reach(face, normal) - off); moved = true;
            }
            if (!moved) break;
        }
        return Vector2.DistanceSquared(first, spot) > .25f ? (first.X, first.Y) : (spot.X, spot.Y);
    }

    // Look for a place already flush first. A deep piece can end up well beyond the snapping distance.
    (float X, float Z, int Turn) AgainstWall(Foot foot, Vector2 spot, int floor, int extra)
    {
        const float Near = .75f, HalfWall = .1f;
        var walls = new List<(Vector2 At, int Turn, float Half)>();
        foreach (var lot in All)
        {
            if (Math.Abs(lot.X - spot.X) > Lot.Reach + 6 || Math.Abs(lot.Z - spot.Y) > Lot.Reach + 6) continue;
            foreach (var p in lot.Pieces)
            {
                var at = new Vector2(lot.X + p.X, lot.Z + p.Z);
                if (Vector2.DistanceSquared(at, spot) > 36 || FloorOf(p) != floor || PartOf(p.Piece) is not { Role: Role.Wall } wall) continue;
                bool diagonal = wall.Fit == Fit.Diagonal;
                walls.Add((at, p.Turn + (diagonal ? 45 : 0), diagonal ? MathF.Sqrt(2) : 1));
            }
        }
        static float Quarter(float x) => MathF.Round(x * 4) / 4;
        Vector2 free = new(Quarter(spot.X), Quarter(spot.Y));
        if (walls.Count == 0) return (free.X, free.Y, extra);

        // A square piece can fit the same corner either way. Use the same wall to break ties on both hands.
        (Vector2 Place, int Turn) Snap(Vector2 from)
        {
            Vector2 best = free;
            int turn = extra;
            float nearest = float.MaxValue;
            foreach (var (at, angle, half) in walls)
            {
                var normal = Facing(angle);
                float away = Vector2.Dot(from - at, normal);
                int facing = (angle + (away > .0001f ? 0 : 180) + extra + 360) % 360;
                if (away <= .0001f) normal = -normal;
                var side = Right(normal);
                var face = Facing(facing);
                float Flush(Vector2 axis) => HalfWall + foot.Reach(face, axis) - Vector2.Dot(foot.Centre(face), axis);
                float along = Vector2.Dot(from - at, side);
                var back = at + normal * Flush(normal);
                var place = back + side * Quarter(along);
                bool close = Math.Abs(away) <= Near && Math.Abs(along) <= half + .0001f;
                if (!close && Math.Abs(Math.Abs(away) - Flush(normal)) > .001f) continue;
                if (Math.Abs(along) <= half + .126f && Vector2.DistanceSquared(place, from) < .000001f) return (from, facing);
                foreach (var (other, across, length) in walls)
                {
                    if ((angle - across) % 180 == 0 || Vector2.DistanceSquared(at, other) > 4.01f) continue;
                    var n = Facing(across);
                    float off = Vector2.Dot(from - other, n);
                    if (off <= .0001f) n = -n;
                    var corner = back + side * ((Flush(n) - Vector2.Dot(back - other, n)) / Vector2.Dot(side, n));
                    if (Vector2.DistanceSquared(corner, from) < .000001f) return (from, facing);
                    if (close && Math.Abs(off) <= Near && Math.Abs(Vector2.Dot(from - other, Right(n))) <= length + .0001f)
                        place = corner;
                }
                if (close && Math.Abs(away) < nearest) { nearest = Math.Abs(away); best = place; turn = facing; }
            }
            return (best, turn);
        }
        var aim = Snap(spot);
        if (aim.Place == free) aim = Snap(free);
        var settled = Snap(aim.Place);
        return (settled.Place.X, settled.Place.Y, settled.Turn);
    }

    // ---- where a piece goes ----

    /// <summary>
    /// Works out where a piece would go for a builder pointing at a spot on a floor. Grid pieces jump to the nearest
    /// place of their kind; roofs, ridges, gables and chimneys also find their height from the roof already there.
    /// </summary>
    /// <param name="x">Where the builder points, in world metres east.</param>
    /// <param name="z">Where the builder points, in world metres south.</param>
    /// <param name="floor">The floor being built on, from 0 for the ground.</param>
    /// <param name="turns">How many times the builder has turned the piece. Each turn is a quarter for grid pieces, an eighth for loose things, and the other face for a wall.</param>
    /// <returns>Where it goes. The part is the one asked for, or its other-handed twin where only that one would face outward.</returns>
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
                // A ladder and the hatch over it face the same way: whichever goes in second lines up with the
                // first, and the builder's own turns count on from there.
                if (part.Role == Role.Ladder && Find(Role.Floor, px, pz, y + Storey - 0.1f, y + Storey + 0.1f, null, null, (p, _) => p.Hole) is { } hatch) turn = (hatch.Turn + turn) % 360;
                else if (part.Hole && Find(Role.Ladder, px, pz, y - Storey - 0.1f, y - Storey + 0.1f, null) is { } ladder) turn = (ladder.Turn + turn) % 360;
                break;
            case Fit.Corner:
                px = Line(x); pz = Line(z);
                break;
            case Fit.Half:
                px = MathF.Round(x * 2) / 2; pz = MathF.Round(z * 2) / 2;
                break;
            case Fit.Diagonal:
                // If the cell has a piece at 45 degrees already, on this storey or the next, it lines up with that one:
                // a wall, its floor, its beam and the roof over it then agree without the builder turning each. If
                // not, it cuts off the corner of the house the cell is at, and failing that the corner pointed at.
                px = Middle(x); pz = Middle(z);
                turn = DiagonalAt(px, pz, y, floor) ?? OuterCorner(px, pz, y) ?? (x >= px ? z >= pz ? 0 : 90 : z >= pz ? 270 : 180);
                turn = (turn + turns % 4 * 90) % 360;
                break;
            case Fit.Edge:
                // The nearer kind of line wins: one running east-west, or one running north-south.
                bool eastWest = Math.Abs(z - Line(z)) <= Math.Abs(x - Line(x));
                if (eastWest) { px = Middle(x); pz = Line(z); turn = z >= pz ? 0 : 180; }
                else { px = Line(x); pz = Middle(z); turn = x >= px ? 90 : 270; }
                if (part.Role == Role.Ridge) turn = eastWest ? 0 : 90;
                else
                {
                    if (part.Role is Role.Wall or Role.Ledge or Role.Brace && InsideIs(px, y, pz, turn) is { } inside) turn = (inside + 180) % 360;     // a wall's face looks away from the room, and a balcony hangs outside it
                    if (part.Role is Role.Beam or Role.Ledge or Role.Brace && Find(Role.Wall, px, pz, y - 0.1f, y + 0.1f, null) is { } wall) turn = wall.Turn;    // a beam goes on the outside of its wall
                    if (turns % 2 == 1) turn = (turn + 180) % 360;
                }
                break;
            default:
                px = MathF.Round(x * 4) / 4; pz = MathF.Round(z * 4) / 4;
                turn = turns * 45;
                if (Feet.TryGetValue(part.Piece, out var foot)) { (px, pz, turn) = AgainstWall(foot, new(x, z), floor, turn); (px, pz) = OutOfWalls(foot, new(px, pz), floor, turn); }
                break;
        }

        switch (part.Role)
        {
            case Role.Beam or Role.Brace:
                y += Storey;        // a beam runs along the top of the wall under it, and its braces hang from there
                break;
            case Role.Roof when part.Fit == Fit.Cell && part.Climbs > 0:
                // A piece one cell further in than another sits higher by what that one climbs, so a deep roof goes up in steps.
                if (Below(part, px, y, pz, turn, floor) is { } lower) y = lower.Y + (PartOf(lower.Piece)?.Climbs ?? RoofRise);
                break;
            case Role.Ridge:
                // A ridge caps the slopes that climb to its line: one whose eave is on the far side, to either hand.
                float top = y + RoofRise;
                bool capped = false;
                foreach (int side in turn == 0 ? new[] { 0, 180 } : new[] { 90, 270 })
                {
                    var (sx, sz) = Ahead(side);
                    if (Find(Role.Roof, px + sx, pz + sz, floor * Storey, floor * Storey + RoofTop, null, floor, (p, t) => TopsOutAwayFrom(p, t, side)) is not { } slope) continue;
                    float reaches = slope.Y + (PartOf(slope.Piece)?.Climbs ?? RoofRise);
                    top = capped ? Math.Max(top, reaches) : reaches;
                    capped = true;
                }
                y = top;
                break;
            case Role.Gable when part.Fit == Fit.Edge:
                // A gable is low at one end and high at the other: it takes its slant and its height from the roof slope beside it.
                // Asked for by its other hand, it is still the game that says which end gets which.
                if (part.Mirror != null && Array.IndexOf(Twins, part) >= 0 && PartOf(part.Mirror) is { } plain) part = plain;
                int along = turn % 180;
                foreach (var (sx, sz) in along == 0 ? new[] { (0f, 1f), (0f, -1f) } : new[] { (1f, 0f), (-1f, 0f) })
                    if (Find(Role.Roof, px + sx, pz + sz, floor * Storey, floor * Storey + RoofTop, null, floor, (p, t) => p.Climbs > 0 && p.Corner == RoofCorner.None && t % 180 != along) is { } slope)
                    {
                        y = slope.Y; turn = (slope.Turn + 90) % 360;
                        // One that has a face shows it to the outside, away from the roof it closes: at the other end its twin does.
                        var (fx, fz) = Ahead(turn);
                        if (fx * sx + fz * sz > 0 && part.Mirror != null && PartOf(part.Mirror) is { } twin) { part = twin; turn = (slope.Turn + 270) % 360; }
                        break;
                    }
                break;
            case Role.Chimney:
                y = (Find(Role.Roof, px, pz, y, y + RoofTop, null, floor)?.Y ?? y) + ChimneySunk;
                break;
        }
        return new Aim(part, LotFor(px, pz), px, y + part.Lift, pz, turn, floor);
    }

    /// <summary>The middle of the cell a length falls in, and the nearest line between cells.</summary>
    static float Middle(float v) => MathF.Floor(v / Cell) * Cell + Cell / 2;
    static float Line(float v) => MathF.Round(v / Cell) * Cell;

    /// <summary>One step the way a piece turned so many degrees faces: its own +z.</summary>
    static (float X, float Z) Ahead(int turn) => ((turn % 360 + 360) % 360) switch { 0 => (0, 1), 90 => (1, 0), 180 => (0, -1), _ => (-1, 0) };

    /// <summary>
    /// The roof piece a new one steps up from: the one beside its low edge that climbs towards it. Null for a piece
    /// at the eaves.
    /// </summary>
    Laid? Below(BuildPart part, float x, float y, float z, int turn, int floor)
    {
        var (ax, az) = Ahead(turn);             // the side its eave is on
        var (bx, bz) = Ahead(turn + 90);        // for a corner piece, the other side it falls away to
        int right = (turn + 90) % 360;
        Laid? At(float dx, float dz, Func<BuildPart, int, bool> climbsThisWay) =>
            Find(Role.Roof, x + dx * Cell, z + dz * Cell, y, y + RoofTop, null, floor, (p, t) => p.Climbs > 0 && climbsThisWay(p, t));
        return part.Corner switch
        {
            // A hip falls away two ways: it climbs on from what tops out on either of those sides, or from the hip below it on the diagonal.
            RoofCorner.Hip => At(ax, az, (p, t) => TopsOutAwayFrom(p, t, turn))
                ?? At(bx, bz, (p, t) => TopsOutAwayFrom(p, t, right))
                ?? At(ax + bx, az + bz, (p, t) => p.Corner == RoofCorner.Hip && t == turn),
            // A valley is the low line between two roofs: only the valley piece below it on the diagonal is lower.
            RoofCorner.Valley => At(ax + bx, az + bz, (p, t) => p.Corner == RoofCorner.Valley && t == turn),
            // A slope climbs on from what tops out on the side its eave is on.
            _ => At(ax, az, (p, t) => TopsOutAwayFrom(p, t, turn)),
        };
    }

    /// <summary>
    /// Whether a roof piece has a level top edge on the side away from a direction, for the next piece or a ridge to
    /// sit on: a slope whose eave faces that way, or a valley, which rises to two sides. A hip comes to a point and a
    /// spire stands alone, so neither has one.
    /// </summary>
    /// <param name="eave">The way the piece lies from the line in question, as a turn.</param>
    static bool TopsOutAwayFrom(BuildPart piece, int turn, int eave) => piece.Climbs > 0 && piece.Corner switch
    {
        RoofCorner.None => turn == eave,
        RoofCorner.Valley => turn == eave || turn == (eave + 270) % 360,
        _ => false,
    };

    /// <summary>
    /// For a cell at the corner of a floor, the turn that cuts that corner off: the one with open ground on both its
    /// sides and floor on both the others. Null for a cell that is not at such a corner.
    /// </summary>
    int? OuterCorner(float x, float z, float y)
    {
        bool Floored(int dx, int dz) => Find(Role.Floor, x + dx * Cell, z + dz * Cell, y - 0.1f, y + 0.1f, null) != null;
        bool east = Floored(1, 0), west = Floored(-1, 0), south = Floored(0, 1), north = Floored(0, -1);
        if (west && north && !east && !south) return 0;
        if (west && south && !east && !north) return 90;
        if (east && south && !west && !north) return 180;
        if (east && north && !west && !south) return 270;
        return null;
    }

    /// <summary>
    /// How a piece at 45 degrees already in a cell is turned: the one nearest in height, on this storey or the next
    /// one up or down. Of two as near, the one that belongs to this storey: the beam on the walls below is as high
    /// as this storey's own wall, and a storey may cut a different corner from the one under it. Null if the cell has none.
    /// </summary>
    int? DiagonalAt(float x, float z, float y, int floor)
    {
        int? turn = null;
        float nearest = Storey + 0.1f;
        bool own = false;
        foreach (var lot in All)
        {
            if (Math.Abs(x - lot.X) > Lot.Reach + Cell || Math.Abs(z - lot.Z) > Lot.Reach + Cell) continue;
            foreach (var p in lot.Pieces)
            {
                if (Math.Abs(lot.X + p.X - x) > 0.1f || Math.Abs(lot.Z + p.Z - z) > 0.1f || PartOf(p.Piece)?.Fit != Fit.Diagonal) continue;
                float apart = Math.Abs(p.Y - y);
                bool same = FloorOf(p) == floor;
                if (apart < nearest - 0.05f || Math.Abs(apart - nearest) <= 0.05f && same && !own) { nearest = apart; turn = p.Turn; own = same; }
            }
        }
        return turn;
    }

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
    /// <param name="fits">If given, only a piece whose kind and turn pass this.</param>
    Laid? Find(Role role, float x, float z, float from, float to, int? turn, int? floor = null, Func<BuildPart, int, bool>? fits = null)
    {
        Laid? found = null;
        foreach (var lot in All)
        {
            if (Math.Abs(x - lot.X) > Lot.Reach + Cell || Math.Abs(z - lot.Z) > Lot.Reach + Cell) continue;
            foreach (var p in lot.Pieces)
            {
                if (Math.Abs(lot.X + p.X - x) > 0.1f || Math.Abs(lot.Z + p.Z - z) > 0.1f || p.Y < from || p.Y > to) continue;
                if (turn is { } t && p.Turn != t) continue;
                if (PartOf(p.Piece) is not { } kind || kind.Role != role) continue;
                if (floor is { } f && FloorOf(p) != f) continue;
                if (fits != null && !fits(kind, p.Turn)) continue;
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

    // Two rectangles can miss along either piece's axes, even when their world bounds overlap.
    static bool Overlap(Foot a, int turn, Foot b, int other, float dx, float dz, float give = 0)
    {
        var u = Facing(turn); var v = Facing(other);
        var gap = new Vector2(dx, dz) + a.Centre(u) - b.Centre(v);
        bool Meets(Vector2 axis) => Math.Abs(Vector2.Dot(gap, axis)) + give + .0001f < a.Reach(u, axis) + b.Reach(v, axis);
        return Meets(u) && Meets(Right(u)) && Meets(v) && Meets(Right(v));
    }

    public const float WayClear = 1.2f;
    public static bool Doorway(string piece) => piece.Contains("_door") && !piece.StartsWith("door_");
    public static bool InWay(string piece, int turn, float dx, float dz, string door, int across)
    {
        float half = door.EndsWith("_wide") ? .9f : door.StartsWith("partition_") ? .45f : .5f;
        return Overlap(Feet.GetValueOrDefault(piece), turn, new(half, door.StartsWith("partition_") ? .7f : WayClear), across, dx, dz);
    }

    internal static string? Obstacle(string piece, int turn, float dx, float dz, string other, int across, bool putting, bool snug = false)
    {
        if (!Feet.TryGetValue(piece, out var foot)) return null;
        if (Feet.TryGetValue(other, out var there))
            return Overlap(foot, turn, there, across, dx, dz, .05f) ? "Something stands there already." : null;
        if (PartOf(other) is not { Role: Role.Wall } wall) return null;
        if (Doorway(other) && InWay(piece, turn, dx, dz, other, across))
            return putting ? "That would stand in a doorway. The way in is kept clear." : "Something stands where the way in would be. Move it first.";
        if (snug) return null; bool diagonal = wall.Fit == Fit.Diagonal;
        return Overlap(foot, turn, new(diagonal ? MathF.Sqrt(2) : 1, .1f), across + (diagonal ? 45 : 0), dx, dz)
            ? "That would put a wall through something." : null;
    }


    /// <param name="snug">True for what villagers draw up for their small rooms: a bed may touch the wall at its head and its foot.</param>
    /// <summary>Why a piece cannot go where it is aimed, in words for the builder, or null if it can.</summary>
    public string? Refusal(in Aim aim, bool snug = false)
    {
        foreach (var lot in All)
        {
            if (Math.Abs(aim.X - lot.X) > Lot.Reach + 10 || Math.Abs(aim.Z - lot.Z) > Lot.Reach + 10) continue;
            foreach (var p in lot.Pieces)
            {
                float dx = aim.X - (lot.X + p.X), dz = aim.Z - (lot.Z + p.Z);
                if (Math.Abs(dx) > 10 || Math.Abs(dz) > 10 || Math.Abs(p.Y - aim.Y) > 0.1f) continue;
                if (aim.Part.Role == Role.Thing && Obstacle(aim.Part.Piece, aim.Turn, dx, dz, p.Piece, p.Turn, true, snug) is { } no) return no;
                if (aim.Part.Role == Role.Wall && Obstacle(p.Piece, p.Turn, -dx, -dz, aim.Part.Piece, aim.Turn, false) is { } why) return why;
                if (Math.Abs(dx) > 0.1f || Math.Abs(dz) > 0.1f) continue;
                if (PartOf(p.Piece) is not { } there) continue;
                bool same = there.Role == aim.Part.Role && aim.Part.Role switch
                {
                    Role.Thing => true,                     // two loose things on one spot stand in each other, whichever way they are turned
                    Role.Beam or Role.Ledge or Role.Brace => p.Turn == aim.Turn,        // one beam, one pair of braces and one balcony for each face of a wall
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
    public bool Put(in Aim aim, bool paid = false, bool snug = false)
    {
        if (Refusal(aim, snug) != null) return false;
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
                if (far >= within * within) continue;
                if (found is { } best && Math.Abs(far - nearest) <= 1e-4f)
                {
                    // Of several at one spot, the wall goes before what hangs on it or lies under it, and otherwise the one put up last.
                    if (PartOf(best.Item2.Piece)?.Role == Role.Wall && PartOf(p.Piece)?.Role != Role.Wall) continue;
                }
                else if (far >= nearest) continue;
                nearest = far; found = (lot, p);
            }
        }
        return found;
    }

    /// <summary>A piece that nobody walks through. Doors, gates, shop fronts and gaps let people by, and so do the things that only stand on a wall's line.</summary>
    public static bool IsWall(string piece) => PartOf(piece)?.Role == Role.Wall && !piece.Contains("_door") && !piece.Contains("shopfront") && !piece.EndsWith("_gap") && piece is not ("fence_gate" or "hitching_post" or "washing_line");
    /// <summary>A wall that stops feet but not a blow, nor a look.</summary>
    public static bool IsLow(string piece) => piece.StartsWith("fence_") || piece is "hedge" or "wall_drystone";

    /// <summary>
    /// Where walls stand at ground level, as pairs of neighbouring squares nobody can step between: the middles of both, on the map (y north).
    /// Each pair comes once, the western or southern square first, in the same order whatever order the pieces went up in.
    /// A wall across a square from corner to corner shuts the two sides of it that lie before the wall.
    /// </summary>
    public static (Point A, Point B)[] Shut(IEnumerable<Lot> lots)
    {
        var shut = new HashSet<(int X, int Y, bool East)>();        // by the western or southern square, and whether the other lies east or north of it
        foreach (var lot in lots) foreach (var p in lot.Pieces)
        {
            if (FloorOf(p) != 0 || !IsWall(p.Piece)) continue; int turn = (p.Turn % 360 + 360) % 360; float x = (lot.X + p.X) / Cell, y = -(lot.Z + p.Z) / Cell;
            if (PartOf(p.Piece)!.Fit != Fit.Diagonal) { if (turn % 180 == 0) shut.Add(((int)MathF.Floor(x), (int)MathF.Round(y) - 1, false)); else shut.Add(((int)MathF.Round(x) - 1, (int)MathF.Floor(y), true)); continue; }
            int cx = (int)MathF.Floor(x), cy = (int)MathF.Floor(y); bool east = turn is 0 or 90, south = turn is 0 or 270; shut.Add((east ? cx : cx - 1, cy, true)); shut.Add((cx, south ? cy - 1 : cy, false));
        }
        return shut.OrderBy(s => s).Select(s => (Middle(s.X, s.Y), s.East ? Middle(s.X + 1, s.Y) : Middle(s.X, s.Y + 1))).ToArray();
        static Point Middle(int x, int y) => new(x * Cell + Cell / 2, y * Cell + Cell / 2);
    }

    /// <summary>The floor a piece belongs to. A beam belongs to the floor whose walls it tops.</summary>
    public static int FloorOf(in Laid piece)
    {
        if (piece.Floor is { } kept) return kept;
        float y = PartOf(piece.Piece)?.Role is Role.Beam or Role.Brace ? piece.Y - Storey : piece.Y;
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
