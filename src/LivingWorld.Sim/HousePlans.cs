namespace LivingWorld.Sim;

/// <summary>One piece of a plan: where it goes, measured in metres from the middle of the building, on which floor and turned how.</summary>
public readonly record struct Planned(string Piece, float X, float Z, int Floor = 0, int Turns = 0);

/// <summary>
/// A small house laid out beforehand, for whoever would sooner swing a hammer than draw. It is made of the same pieces, by the same rules and at the
/// same cost as anything put up piece by piece, and can be added to or taken apart like that. The pieces are in the order they go up.
/// </summary>
/// <param name="Half">How far it reaches from its middle, in metres. The door is on the side toward +z.</param>
public sealed record HousePlan(string Id, string Label, float Half, IReadOnlyList<Planned> Pieces)
{
    public int Planks => Pieces.Sum(p => Lots.PartOf(p.Piece)!.Planks);
    public int Blocks => Pieces.Sum(p => Lots.PartOf(p.Piece)!.Blocks);

    /// <summary>Where its middle would be if somebody pointed here: in the middle of a square, or on a corner between four.</summary>
    public (float X, float Z) MiddleAt(float x, float z) => Half < Lots.Cell ? (MathF.Floor(x / Lots.Cell) * Lots.Cell + 1, MathF.Floor(z / Lots.Cell) * Lots.Cell + 1) : (MathF.Round(x / Lots.Cell) * Lots.Cell, MathF.Round(z / Lots.Cell) * Lots.Cell);

    /// <summary>The pieces where they would stand with the house's middle here, turned so many quarters.</summary>
    public IEnumerable<Planned> At(float x, float z, int turns)
    {
        turns = (turns % 4 + 4) % 4;
        foreach (var p in Pieces) { float px = p.X, pz = p.Z; for (int i = 0; i < turns; i++) (px, pz) = (pz, -px); yield return p with { X = x + px, Z = z + pz, Turns = p.Turns + turns }; }
    }

    public static readonly HousePlan Hut = new("hut", "A hut", 1, new Planned[]
    {
        new("floor_plank", 0, 0), new("wall_timber_window_small", 0, -1.2f), new("wall_timber", -1.2f, 0), new("wall_timber", 1.2f, 0), new("wall_timber_door", 0, 1.2f), new("roof_thatch_spire", 0, 0, 1),
    });

    public static readonly HousePlan House = new("house", "A small house", 2, new Planned[]
    {
        new("floor_plank", -1, -1), new("floor_plank", 1, -1), new("floor_plank", -1, 1), new("floor_plank", 1, 1),
        new("wall_timber", -1, -2.2f), new("wall_timber_window", 1, -2.2f), new("wall_timber", -2.2f, -1), new("wall_timber_window", -2.2f, 1), new("wall_timber", 2.2f, -1), new("wall_timber_window", 2.2f, 1), new("wall_timber_door", -1, 2.2f), new("wall_timber_window", 1, 2.2f),
        new("gable_timber", -2.1f, 1, 1), new("gable_timber", -2.1f, -1, 1), new("gable_timber", 2.1f, 1, 1), new("gable_timber", 2.1f, -1, 1),
        new("roof_thatch_slope_end_l", -1, 1, 1), new("roof_thatch_slope_end_r", 1, 1, 1), new("roof_thatch_slope_end_r", -1, -1, 1, 2), new("roof_thatch_slope_end_l", 1, -1, 1, 2),
        new("roof_ridge_thatch", -1, 0.1f, 1), new("roof_ridge_thatch", 1, 0.1f, 1),
    });

    public static readonly IReadOnlyList<HousePlan> All = new[] { Hut, House };
}
