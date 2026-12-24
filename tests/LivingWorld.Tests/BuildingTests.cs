using LivingWorld.Sim;

namespace LivingWorld.Tests;

public class BuildingByHand
{
    static BuildPart Part(string piece) => Lots.PartOf(piece) ?? throw new InvalidOperationException(piece);

    static Aim Put(Lots lots, string piece, float x, float z, int floor = 0, int turns = 0)
    {
        var aim = lots.AimAt(Part(piece), x, z, floor, turns);
        Assert.True(lots.Put(aim), $"{piece} at {x}, {z} was refused: {lots.Refusal(aim)}");
        return aim;
    }

    [Fact]
    public void Pieces_jump_to_the_grid_each_in_its_own_way()
    {
        var lots = new Lots();
        var floor = lots.AimAt(Part("floor_plank"), 0.3f, 1.9f, 0, 0);
        Assert.Equal((1f, 0f, 1f), (floor.X, floor.Y, floor.Z));
        var post = lots.AimAt(Part("post_oak"), 0.9f, 1.2f, 1, 0);
        Assert.Equal((0f, 3f, 2f), (post.X, post.Y, post.Z));
        var south = lots.AimAt(Part("wall_timber"), 1.1f, 2.2f, 0, 0);       // just south of the line z = 2
        Assert.Equal((1f, 2f, 0), (south.X, south.Z, south.Turn));
        var north = lots.AimAt(Part("wall_timber"), 1.1f, 1.8f, 0, 0);
        Assert.Equal((1f, 2f, 180), (north.X, north.Z, north.Turn));
        var east = lots.AimAt(Part("wall_timber"), 2.2f, 1.0f, 0, 0);
        Assert.Equal((2f, 1f, 90), (east.X, east.Z, east.Turn));
        Assert.Equal(270, lots.AimAt(Part("wall_timber"), 2.2f, 1.0f, 0, 1).Turn);      // turned to show its other face
        var table = lots.AimAt(Part("table"), 0.4f, -0.6f, 0, 3);
        Assert.Equal((0.5f, -0.5f, 135), (table.X, table.Z, table.Turn));
        var beam = lots.AimAt(Part("beam_oak"), 1.1f, 2.2f, 0, 0);
        Assert.Equal(3f, beam.Y);
        var stairs = lots.AimAt(Part("stairs_plank_steep"), -0.6f, -0.4f, 0, 1);
        Assert.Equal((-0.5f, -0.5f, 90), (stairs.X, stairs.Z, stairs.Turn));
    }

    [Fact]
    public void A_wall_turns_its_face_away_from_the_room()
    {
        var lots = new Lots();
        Put(lots, "floor_plank", 1, 1);
        // Pointing from inside the room at each of its four sides: the wall still faces outward.
        Assert.Equal(0, lots.AimAt(Part("wall_timber_window"), 1, 1.9f, 0, 0).Turn);
        Assert.Equal(180, lots.AimAt(Part("wall_timber_window"), 1, 0.1f, 0, 0).Turn);
        Assert.Equal(90, lots.AimAt(Part("wall_timber_window"), 1.9f, 1, 0, 0).Turn);
        Assert.Equal(270, lots.AimAt(Part("wall_timber_window"), 0.1f, 1, 0, 0).Turn);
        var wall = Put(lots, "wall_timber", 1, 1.9f);
        Assert.Equal(wall.Turn, lots.AimAt(Part("beam_oak"), 1, 2.3f, 0, 0).Turn);
        Assert.Equal(wall.Turn, lots.AimAt(Part("beam_oak"), 1, 1.7f, 0, 0).Turn);
    }

    [Fact]
    public void Two_things_cannot_stand_in_one_place_but_different_things_can_share_a_cell()
    {
        var lots = new Lots();
        Put(lots, "floor_plank", 1, 1);
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("floor_plank"), 1.5f, 0.5f, 0, 0)));
        Put(lots, "wall_timber", 1, 2.1f);
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("wall_stone_door"), 1, 1.9f, 0, 1)));
        Put(lots, "stairs_plank_steep", 0.5f, 0.5f);
        Put(lots, "floor_plank", 1, 1, floor: 1);
        Put(lots, "roof_thatch_slope", 1, 1, floor: 1);
        Assert.Equal(5, lots.Count);
        Assert.Single(lots.All);
    }

    [Fact]
    public void A_deep_roof_climbs_in_steps_and_its_ridge_gable_and_chimney_find_their_height()
    {
        var lots = new Lots();
        // Two slopes on the south side, the second one cell further in, both with their eaves to the south.
        var low = Put(lots, "roof_slate_slope", 1, 5, floor: 1);
        var high = Put(lots, "roof_slate_slope", 1, 3, floor: 1);
        Assert.Equal(3f, low.Y);
        Assert.Equal(3f + Lots.RoofRise, high.Y, 3);
        // The matching pair on the north side, eaves to the north.
        var lowNorth = Put(lots, "roof_slate_slope", 1, -1, floor: 1, turns: 2);
        var highNorth = Put(lots, "roof_slate_slope", 1, 1, floor: 1, turns: 2);
        Assert.Equal(180, lowNorth.Turn);
        Assert.Equal(high.Y, highNorth.Y, 3);
        var ridge = lots.AimAt(Part("roof_ridge"), 1, 2.1f, 1, 0);
        Assert.Equal((1f, 2f, 0), (ridge.X, ridge.Z, ridge.Turn));
        Assert.Equal(high.Y + Lots.RoofRise, ridge.Y, 3);
        // Gables on the west side: low toward the eave, and as high up as the slope they close off.
        var gableLow = lots.AimAt(Part("gable_timber"), 0.1f, 5, 1, 0);
        Assert.Equal((0f, 5f, 90), (gableLow.X, gableLow.Z, gableLow.Turn));
        Assert.Equal(low.Y, gableLow.Y, 3);
        var gableHigh = lots.AimAt(Part("gable_timber"), -0.1f, 3, 1, 1);
        Assert.Equal(90, gableHigh.Turn);
        Assert.Equal(high.Y, gableHigh.Y, 3);
        Assert.Equal(270, lots.AimAt(Part("gable_timber"), 0.1f, -1, 1, 0).Turn);
        var chimney = lots.AimAt(Part("chimney_stone"), 1.2f, 3.3f, 1, 0);
        Assert.True(chimney.Y > high.Y && chimney.Y < high.Y + 1);
    }

    [Fact]
    public void A_piece_joins_the_building_beside_it_and_a_far_one_starts_another()
    {
        var lots = new Lots();
        var first = Put(lots, "floor_plank", 101, 41);
        Assert.Null(first.Lot);
        Assert.Equal((100, 40), (lots.All[0].X, lots.All[0].Z));
        Assert.Same(lots.All[0], Put(lots, "floor_plank", 103, 41).Lot);
        Put(lots, "floor_plank", 100 + Lot.Reach + 3, 41);
        Assert.Equal(2, lots.All.Count);
        // Between the two, a piece joins whichever has a piece nearer.
        Assert.Same(lots.All[1], lots.AimAt(Part("floor_plank"), 100 + Lot.Reach - 1, 41, 0, 0).Lot);
        Assert.Same(lots.All[0], lots.AimAt(Part("floor_plank"), 105, 41, 0, 0).Lot);
        foreach (var lot in lots.All)
            foreach (var p in lot.Pieces) Assert.True(Math.Abs(p.X) <= Lot.Reach && Math.Abs(p.Z) <= Lot.Reach);
    }

    [Fact]
    public void Pieces_come_down_again_one_by_one_or_the_latest_first()
    {
        var lots = new Lots();
        Put(lots, "floor_plank", 1, 1);
        Put(lots, "wall_timber", 1, 2.1f);
        Put(lots, "beam_oak", 1, 2.1f);
        Put(lots, "floor_plank", 1, 1, floor: 1);
        int before = lots.Version;
        // On the ground floor, nearest the wall line: the wall, not the beam above it or the floor overhead.
        var found = lots.Near(1, 1.9f, 0);
        Assert.Equal("wall_timber", found?.Piece.Piece);
        Assert.True(lots.Take(found!.Value.Lot, found.Value.Piece));
        Assert.True(lots.Version > before);
        Assert.Equal("beam_oak", lots.Near(1, 2, 0)?.Piece.Piece);
        Assert.Equal("floor_plank", lots.Near(1, 1, 1)?.Piece.Piece);
        Assert.Null(lots.Near(7, 7, 0));
        Assert.True(lots.Undo());       // the upper floor
        Assert.True(lots.Undo());       // the beam
        Assert.True(lots.Undo());       // the wall is gone already, so the ground floor goes
        Assert.False(lots.Undo());
        Assert.Empty(lots.All);
    }

    [Fact]
    public void What_is_built_can_be_written_down_and_read_back()
    {
        var lots = new Lots();
        Put(lots, "floor_plank", -7, 13);
        Put(lots, "wall_brick_door", -7, 14.2f);
        Put(lots, "bed", -7.3f, 13.4f, turns: 3);
        Put(lots, "roof_thatch_slope_end_l", 61, -9, floor: 2, turns: 1);
        var back = Lots.Load(lots.Save());
        Assert.Equal(lots.All.Count, back.All.Count);
        for (int i = 0; i < lots.All.Count; i++)
        {
            Assert.Equal((lots.All[i].X, lots.All[i].Z, lots.All[i].Seed), (back.All[i].X, back.All[i].Z, back.All[i].Seed));
            Assert.Equal(lots.All[i].Pieces, back.All[i].Pieces);
        }
        // A piece from a kit this game no longer has is dropped, not fatal.
        var odd = Lots.Load(lots.Save().Replace("wall_brick_door", "wall_of_cheese"));
        Assert.Equal(lots.Count - 1, odd.Count);
        Assert.Empty(Lots.Load("{}").All);
    }

    [Fact]
    public void Every_part_has_a_name_and_no_piece_is_listed_twice()
    {
        Assert.Equal(Lots.Parts.Length, Lots.Parts.Select(p => p.Piece).Distinct().Count());
        Assert.All(Lots.Parts, p => Assert.False(string.IsNullOrWhiteSpace(p.Label) || string.IsNullOrWhiteSpace(p.Group)));
        // Every piece the builder can choose is one the art kit has.
        string kit = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "godot", "kit", "kit.json"));
        using var doc = System.Text.Json.JsonDocument.Parse(kit);
        var known = doc.RootElement.GetProperty("pieces").EnumerateObject().Select(p => p.Name).Concat(doc.RootElement.GetProperty("props").EnumerateObject().Select(p => p.Name)).ToHashSet();
        Assert.All(Lots.Parts, p => Assert.Contains(p.Piece, known));
    }
}
