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
    public void Walls_shut_the_way_between_two_squares_and_doors_do_not()
    {
        // A room of two squares by two with a door to the south, and a floor before it. Aimed at from inside or outside, a wall shuts the same way.
        var lots = new Lots(); foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1, 3 }) Put(lots, "floor_plank", x, z);
        Put(lots, "wall_timber", -1, 2.2f); Put(lots, "wall_timber_door", 1, 2.2f); Put(lots, "wall_timber", -1, -1.8f); Put(lots, "wall_stone_window", 1, -2.2f);
        Put(lots, "wall_timber", -2.2f, 1); Put(lots, "wall_timber", -1.8f, -1); Put(lots, "wall_timber", 2.2f, 1); Put(lots, "wall_timber", 2.2f, -1); Put(lots, "wall_timber", 2.2f, 1, 1);
        var shut = Lots.Shut(lots.All); Assert.Equal(7, shut.Length); bool Between(double ax, double ay, double bx, double by) => shut.Contains((new Point(ax, ay), new Point(bx, by)));
        Assert.True(Between(-1, -3, -1, -1)); Assert.False(Between(1, -3, 1, -1));       // the wall and the door to the south, y being north
        Assert.True(Between(1, 1, 1, 3)); Assert.True(Between(-3, 1, -1, 1)); Assert.True(Between(1, -1, 3, -1)); Assert.False(Between(-1, -1, 1, -1)); Assert.False(Between(-1, -1, -1, 1));
        Assert.All(shut, s => Assert.Equal(2, Map.Distance(s.A, s.B)));
    }

    [Theory, InlineData(0.8f, 0.8f), InlineData(0.8f, -0.8f), InlineData(-0.8f, 0.8f), InlineData(-0.8f, -0.8f)]
    public void A_corner_cut_off_joins_the_walls_on_either_side(float dx, float dz)
    {
        // One square closed by an angled wall and the two sides behind it: nothing leads out of it.
        var lots = new Lots(); Put(lots, "wall_timber_diagonal", 1 + dx, 1 + dz); Put(lots, "wall_timber", 1 - Math.Sign(dx) * 1.2f, 1); Put(lots, "wall_timber", 1, 1 - Math.Sign(dz) * 1.2f);
        var here = new Point(1, -1); var shut = Lots.Shut(lots.All); Assert.Equal(4, shut.Length); Assert.All(shut, s => Assert.True(s.A == here || s.B == here));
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
        Assert.Null(lots.Near(1, 1, 1));
        Assert.Equal("beam_oak", lots.Near(1, 2, 0)?.Piece.Piece);
        Assert.True(lots.Undo());       // the beam
        Assert.Equal("floor_plank", lots.Near(1, 2, 0)?.Piece.Piece);
        Assert.True(lots.Undo());       // the wall is gone already, so the ground floor goes
        Assert.False(lots.Undo());
        Assert.Empty(lots.All);
    }

    [Fact]
    public void Putting_up_and_taking_down_many_times_does_not_forget_what_still_stands()
    {
        var lots = new Lots();
        Put(lots, "floor_plank", 1, 1);
        for (int i = 0; i < 600; i++)
        {
            Put(lots, "floor_plank", 3, 1);
            var found = lots.Near(3, 1, 0)!.Value;
            Assert.True(lots.Take(found.Lot, found.Piece));
        }
        Assert.True(lots.Undo());
        Assert.Empty(lots.All);
    }

    [Fact]
    public void A_piece_aimed_at_a_building_that_has_since_come_down_still_counts()
    {
        var lots = new Lots();
        Put(lots, "floor_plank", 1, 1);
        var aim = lots.AimAt(Part("floor_plank"), 3, 1, 0, 0);
        Assert.NotNull(aim.Lot);
        var first = lots.Near(1, 1, 0)!.Value;
        Assert.True(lots.Take(first.Lot, first.Piece));
        Assert.Empty(lots.All);
        Assert.True(lots.Put(aim));
        Assert.Equal(1, lots.Count);
        Assert.Equal("floor_plank", lots.Near(3, 1, 0)?.Piece.Piece);
        Assert.Equal(1, Lots.Load(lots.Save()).Count);
    }

    [Fact]
    public void A_roof_rests_only_on_the_roof_of_its_own_floor()
    {
        var lots = new Lots();
        Put(lots, "roof_slate_slope", 1, 3, floor: 1);
        // The floor below starts its own roof from its own height, whatever is overhead.
        Assert.Equal(0f, lots.AimAt(Part("roof_slate_slope"), 1, 1, 0, 0).Y);
        Assert.True(lots.AimAt(Part("chimney_stone"), 1, 3, 0, 0).Y < Lots.Storey);
        // A roof two steps up is higher than the next floor's walls, and still belongs to the floor it was built on.
        Put(lots, "roof_slate_slope", 11, 5);
        Put(lots, "roof_slate_slope", 11, 3);
        var top = Put(lots, "roof_slate_slope", 11, 1);
        Assert.Equal(2 * Lots.RoofRise, top.Y, 3);
        Assert.Equal("roof_slate_slope", lots.Near(11, 1, 0)?.Piece.Piece);
        Assert.Null(lots.Near(11, 1, 1));
    }

    [Fact]
    public void A_ridge_sits_on_the_slope_that_climbs_to_it()
    {
        var lots = new Lots();
        Put(lots, "roof_slate_slope", 1, -1, turns: 2);      // eave to the north, climbing south
        Put(lots, "roof_slate_slope", 1, 1, turns: 2);       // one step higher, its top edge on the line z = 2
        Put(lots, "roof_slate_slope", 1, 3, turns: 1);       // south of that line, but running the other way
        var ridge = lots.AimAt(Part("roof_ridge"), 1, 2.1f, 0, 0);
        Assert.Equal((1f, 2f), (ridge.X, ridge.Z));
        Assert.Equal(2 * Lots.RoofRise, ridge.Y, 3);
    }

    [Fact]
    public void Two_loose_things_cannot_share_a_spot_however_they_are_turned()
    {
        var lots = new Lots();
        Put(lots, "crate", 1, 1);
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("crate"), 1, 1, 0, 2)));
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("barrel"), 1, 1, 0, 0)));
        Assert.Null(lots.Refusal(lots.AimAt(Part("barrel"), 1, 1, 1, 0)));      // upstairs is another matter
        Assert.Null(lots.Refusal(lots.AimAt(Part("barrel"), 2, 1, 0, 0)));
    }

    [Fact]
    public void What_is_built_can_be_written_down_and_read_back()
    {
        var lots = new Lots();
        Put(lots, "floor_plank", -7, 13);
        Put(lots, "wall_brick", -7, 14.2f);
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
        var odd = Lots.Load(lots.Save().Replace("wall_brick", "wall_of_cheese"));
        Assert.Equal(lots.Count - 1, odd.Count);
        Assert.Empty(Lots.Load("{}").All);
        // A file that is damaged but still well formed loads as far as it can; one cut short says so.
        Assert.Empty(Lots.Load("{\"All\":null}").All);
        Assert.Empty(Lots.Load("{\"All\":[{\"X\":0,\"Z\":0,\"Pieces\":null},null]}").All);
        Assert.Throws<System.Text.Json.JsonException>(() => Lots.Load("{\"All\":[{\"X\":0"));
        // A file from before floors were kept still reads, and goes by height.
        var old = Lots.Load("{\"All\":[{\"X\":0,\"Z\":0,\"Pieces\":[{\"Piece\":\"floor_plank\",\"X\":1,\"Y\":3,\"Z\":1,\"Turn\":0}]}]}");
        Assert.Equal("floor_plank", old.Near(1, 1, 1)?.Piece.Piece);
    }

    [Fact]
    public void A_piece_remembers_whether_it_was_paid_for()
    {
        var lots = new Lots();
        Assert.True(lots.Put(lots.AimAt(Part("floor_plank"), 1, 1, 0, 0), paid: true));
        Assert.True(lots.Put(lots.AimAt(Part("floor_plank"), 3, 1, 0, 0)));
        // It is kept with the piece, so the file knows too, and a file from before pieces had a price reads as built for nothing.
        var back = Lots.Load(lots.Save());
        Assert.Equal(new[] { true, false }, back.All.SelectMany(lot => lot.Pieces).Select(piece => piece.Paid));
        Assert.False(Lots.Load("{\"All\":[{\"X\":0,\"Z\":0,\"Pieces\":[{\"Piece\":\"floor_plank\",\"X\":1,\"Y\":0,\"Z\":1,\"Turn\":0}]}]}").All[0].Pieces[0].Paid);
        // Whoever takes it down is told, whether by hand or by taking back the last piece.
        Assert.True(lots.Undo(out var last) && !last.Paid);
        Assert.True(lots.Near(1, 1, 0) is { } first && first.Piece.Paid && lots.Take(first.Lot, first.Piece));
        Assert.Equal(0, lots.Count);
    }

    [Fact]
    public void A_diagonal_wall_cuts_off_the_corner_pointed_at_and_what_goes_with_it_lines_up()
    {
        var lots = new Lots();
        // The wall goes across the middle of the cell, its outside toward the quarter the builder points into.
        var first = lots.AimAt(Part("wall_timber_diagonal"), 1.6f, 1.7f, 0, 0);
        Assert.Equal((1f, 0f, 1f, 0), (first.X, first.Y, first.Z, first.Turn));
        Assert.Equal(90, lots.AimAt(Part("wall_timber_diagonal"), 1.6f, 0.3f, 0, 0).Turn);
        Assert.Equal(180, lots.AimAt(Part("wall_timber_diagonal"), 0.4f, 0.3f, 0, 0).Turn);
        Assert.Equal(270, lots.AimAt(Part("wall_timber_diagonal"), 0.4f, 1.7f, 0, 0).Turn);
        Assert.Equal(90, lots.AimAt(Part("wall_timber_diagonal"), 1.6f, 1.7f, 0, 1).Turn);      // and a turn moves it on a quarter
        // Once one piece is up, the rest of the corner takes its turn wherever in the cell the builder points.
        var wall = Put(lots, "wall_stone_diagonal_window", 1.6f, 0.3f);
        var floor = Put(lots, "floor_plank_corner", 0.2f, 1.9f);
        Assert.Equal((1f, 0f, 1f, wall.Turn), (floor.X, floor.Y, floor.Z, floor.Turn));
        var beam = Put(lots, "beam_oak_diagonal", 0.2f, 0.2f);
        Assert.Equal((Lots.Storey, 90), (beam.Y, beam.Turn));
        var gable = Put(lots, "gable_timber_diagonal", 1.9f, 1.9f, floor: 1);
        Assert.Equal((Lots.Storey, 90), (gable.Y, gable.Turn));
        var roof = Put(lots, "roof_slate_hip_chamfer", 0.1f, 1.0f, floor: 1);
        Assert.Equal((Lots.Storey, 90), (roof.Y, roof.Turn));
        Assert.Equal(90, lots.AimAt(Part("wall_timber_diagonal"), 0.4f, 1.7f, 1, 0).Turn);      // the storey above follows too
        // A whole floor cannot share the cell with the corner floor, nor a second diagonal wall with the first.
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("floor_plank"), 1, 1, 0, 0)));
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("wall_timber_diagonal"), 1, 1, 0, 1)));
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("roof_slate_slope"), 1, 1, 1, 0)));
        // The straight walls on the cell's edges are other places.
        Assert.Null(lots.Refusal(lots.AimAt(Part("wall_timber"), 1, 0.1f, 0, 0)));
        // Taking down: the wall first, then what went up last, so the floor is not pulled from under the rest.
        foreach (string next in new[] { "wall_stone_diagonal_window", "beam_oak_diagonal", "floor_plank_corner" })
        {
            Assert.True(lots.Near(1.2f, 0.9f, 0) is { } found && found.Piece.Piece == next && lots.Take(found.Lot, found.Piece), next);
        }
        Assert.Null(lots.Near(1, 1, 0));
        Assert.Equal("roof_slate_hip_chamfer", lots.Near(1, 1, 1)?.Piece.Piece);
    }

    [Theory]
    [InlineData(3, 3, 0)]       // the south-east cell of the house: floor to its west and north
    [InlineData(3, 1, 90)]      // north-east
    [InlineData(1, 1, 180)]     // north-west
    [InlineData(1, 3, 270)]     // south-west
    public void A_corner_piece_at_the_corner_of_a_floor_cuts_that_corner_off(float x, float z, int turn)
    {
        var lots = new Lots();
        foreach (var (fx, fz) in new[] { (1f, 1f), (3f, 1f), (1f, 3f), (3f, 3f) })
            if ((fx, fz) != (x, z)) Put(lots, "floor_plank", fx, fz);
        // Wherever in the cell the builder points, it is the house's own corner that goes.
        foreach (var (dx, dz) in new[] { (-0.7f, -0.7f), (0.7f, -0.7f), (0.7f, 0.7f), (-0.7f, 0.7f) })
            Assert.Equal(turn, lots.AimAt(Part("floor_plank_corner"), x + dx, z + dz, 0, 0).Turn);
        Assert.Equal(turn, lots.AimAt(Part("wall_timber_diagonal"), x, z, 0, 0).Turn);
        Assert.Equal((turn + 180) % 360, lots.AimAt(Part("floor_plank_corner"), x, z, 0, 2).Turn);       // unless the builder turns it
    }

    [Theory]
    [InlineData("roof_slate_hip", 3, 3, 0)]         // the hip at the corner of the eaves, one cell out on the diagonal
    [InlineData("roof_slate_hip_chamfer", 3, 3, 0)] // or a cut corner in its place
    [InlineData("roof_slate_slope", 1, 3, 0)]       // the slope of the south side below it
    [InlineData("roof_thatch_slope", 3, 1, 1)]      // the slope of the east side below it
    public void A_hip_further_in_sits_a_step_above_the_eaves_it_climbs_from(string piece, float x, float z, int turns)
    {
        var lots = new Lots();
        var eave = Put(lots, piece, x + 0.4f, z + 0.4f, floor: 1, turns: turns);
        Assert.Equal((x, Lots.Storey, z, turns * 90), (eave.X, eave.Y, eave.Z, eave.Turn));
        // A hip that falls away to the south and east, one cell in from both.
        var inner = lots.AimAt(Part("roof_slate_hip"), 1, 1, 1, 0);
        Assert.Equal(eave.Y + Lots.RoofRise, inner.Y, 3);
        // One that falls away to the north and west has nothing to do with those eaves.
        Assert.Equal(Lots.Storey, lots.AimAt(Part("roof_slate_hip"), 1, 1, 1, 2).Y);
    }

    [Fact]
    public void Where_two_roofs_meet_in_an_L_the_valley_and_both_roofs_climb_together()
    {
        var lots = new Lots();
        // The inner corner of an L: one roof with its eave to the south, one with its eave to the east, and the valley
        // between them with its low point at the corner of the yard.
        var valley = Put(lots, "roof_thatch_valley", -1, -1, floor: 1);
        var south = Put(lots, "roof_thatch_slope", 1, -1, floor: 1);
        var east = Put(lots, "roof_thatch_slope", -1, 1, floor: 1, turns: 1);
        Assert.Equal((Lots.Storey, 0), (valley.Y, valley.Turn));
        Assert.Equal((Lots.Storey, 0, Lots.Storey, 90), (south.Y, south.Turn, east.Y, east.Turn));
        // One cell further in, both roofs and the valley are a step higher: each roof climbs on from the valley's own side.
        float up = Lots.Storey + Lots.RoofRise;
        Assert.Equal(up, Put(lots, "roof_thatch_slope", -1, -3, floor: 1).Y, 3);
        Assert.Equal(up, Put(lots, "roof_thatch_slope", -3, -1, floor: 1, turns: 1).Y, 3);
        Assert.Equal(up, Put(lots, "roof_thatch_valley", -3, -3, floor: 1).Y, 3);
        Assert.Equal(up, Put(lots, "roof_thatch_slope", 1, -3, floor: 1).Y, 3);
        // A slope that runs away from the valley does not climb on it, and a valley turned another way is its own.
        Assert.Equal(Lots.Storey, lots.AimAt(Part("roof_thatch_slope"), -1, -3, 2, 2).Y - Lots.Storey, 3);
        Assert.Equal(Lots.Storey, lots.AimAt(Part("roof_thatch_valley"), -5, -5, 1, 1).Y, 3);
        // The ridge over the valley's high side is as high as the one over the slopes beside it.
        Put(lots, "roof_thatch_slope", 1, -5, floor: 1, turns: 2);
        Put(lots, "roof_thatch_slope", 1, -7, floor: 1, turns: 2);
        Assert.Equal(up + Lots.RoofRise, lots.AimAt(Part("roof_ridge"), 1, -3.9f, 1, 0).Y, 3);
    }

    [Fact]
    public void A_low_roof_climbs_half_as_fast_and_its_gable_shows_its_face_at_either_end()
    {
        var lots = new Lots();
        var low = Put(lots, "roof_thatch_slope_low", 1, 3, floor: 1);        // eave to the south
        var next = Put(lots, "roof_thatch_slope_low", 1, 1, floor: 1);
        Assert.Equal(low.Y + Lots.LowRise, next.Y, 3);
        Assert.Equal(low.Y + 2 * Lots.LowRise, lots.AimAt(Part("roof_ridge"), 1, 0.1f, 1, 0).Y, 3);
        // A steep slope behind a low one starts where the low one stops.
        Assert.Equal(next.Y + Lots.LowRise, lots.AimAt(Part("roof_thatch_slope"), 1, -1, 1, 0).Y, 3);
        // The low gable has a face. At the east end it is the piece chosen; at the west end the game takes its
        // other-handed twin, so that both look outward and both slant with the roof.
        var eastEnd = lots.AimAt(Part("gable_timber_low"), 1.9f, 3, 1, 0);
        Assert.Equal(("gable_timber_low", 2f, 3f, 90), (eastEnd.Part.Piece, eastEnd.X, eastEnd.Z, eastEnd.Turn));
        var westEnd = lots.AimAt(Part("gable_timber_low"), 0.1f, 3, 1, 0);
        Assert.Equal(("gable_timber_low_r", 0f, 3f, 270), (westEnd.Part.Piece, westEnd.X, westEnd.Z, westEnd.Turn));
        Assert.Equal((low.Y, low.Y), (eastEnd.Y, westEnd.Y));
        Assert.Equal(next.Y, lots.AimAt(Part("gable_timber_low"), -0.1f, 1, 1, 1).Y, 3);
        // The same for a roof that faces north, where the hands change over.
        var north = new Lots();
        Put(north, "roof_slate_slope_low", 1, 1, floor: 1, turns: 2);
        Assert.Equal(("gable_timber_low", 270), (north.AimAt(Part("gable_timber_low"), 0.1f, 1, 1, 0).Part.Piece, north.AimAt(Part("gable_timber_low"), 0.1f, 1, 1, 0).Turn));
        Assert.Equal(("gable_timber_low_r", 90), (north.AimAt(Part("gable_timber_low"), 1.9f, 1, 1, 0).Part.Piece, north.AimAt(Part("gable_timber_low"), 1.9f, 1, 1, 0).Turn));
        // The twin is a piece like any other once it is up: it is kept, and comes down again.
        Assert.True(lots.Put(westEnd));
        var back = Lots.Load(lots.Save());
        Assert.Equal(lots.Count, back.Count);
        Assert.Equal("gable_timber_low_r", back.Near(0, 3, 1, 0.5f)?.Piece.Piece);
        // The plain gable has no face and no twin.
        Assert.Equal("gable_timber", lots.AimAt(Part("gable_timber"), 0.1f, 3, 1, 0).Part.Piece);
        // Asked for by its other hand, the low gable still goes up as the hand that end needs.
        var asked = lots.AimAt(Part("gable_timber_low_r"), 1.9f, 3, 1, 0);
        Assert.Equal(("gable_timber_low", 90, eastEnd.Y), (asked.Part.Piece, asked.Turn, asked.Y));
        // A spire across the line is no roof to close: the gable takes its slant from the slope on the other side.
        Put(lots, "roof_slate_spire", 3, 1, floor: 1);
        var bySpire = lots.AimAt(Part("gable_timber_low"), 1.9f, 1, 1, 0);
        Assert.Equal(("gable_timber_low", 90), (bySpire.Part.Piece, bySpire.Turn));
        Assert.Equal(next.Y, bySpire.Y, 3);
    }

    [Fact]
    public void A_hip_and_a_ridge_find_their_height_from_the_high_sides_of_a_valley()
    {
        var lots = new Lots();
        // A narrow wing meets the end of a deeper house: the valley in the angle, low at its south-east corner, is
        // level along its north and west sides, a step up from the eaves.
        var valley = Put(lots, "roof_thatch_valley", 3, 7, floor: 1);
        float up = valley.Y + Lots.RoofRise;
        // The deeper roof's corner comes round over it: a hip that falls away to the south sits on the valley's north side,
        Assert.Equal(up, lots.AimAt(Part("roof_thatch_hip"), 3, 5, 1, 3).Y, 3);      // falling south and west
        Assert.Equal(up, lots.AimAt(Part("roof_thatch_hip"), 3, 5, 1, 0).Y, 3);      // or south and east
        Assert.Equal(up, lots.AimAt(Part("roof_thatch_hip"), 1, 7, 1, 1).Y, 3);      // and one that falls east sits on its west side
        // but not one that turns its back on the valley, and not one beside a side where the valley is still falling.
        Assert.Equal(valley.Y, lots.AimAt(Part("roof_thatch_hip"), 3, 5, 1, 2).Y, 3);
        Assert.Equal(valley.Y, lots.AimAt(Part("roof_thatch_hip"), 5, 7, 1, 3).Y, 3);
        // One step further in on the diagonal, the next valley is higher, and a ridge caps it on both its high sides alike.
        var inner = Put(lots, "roof_thatch_valley", 1, 5, floor: 1);
        Assert.Equal(up, inner.Y, 3);
        Assert.Equal(up + Lots.RoofRise, lots.AimAt(Part("roof_ridge_thatch"), 1, 4.1f, 1, 0).Y, 3);     // along its north side
        Assert.Equal(up + Lots.RoofRise, lots.AimAt(Part("roof_ridge_thatch"), 0.1f, 5, 1, 0).Y, 3);     // along its west side
        // A hip comes to a point, so a ridge takes no height from one.
        var corner = Put(lots, "roof_slate_hip", 13, 5, floor: 1);
        var above = Put(lots, "roof_slate_hip", 11, 3, floor: 1);
        Assert.Equal(corner.Y + Lots.RoofRise, above.Y, 3);
        Assert.Equal(corner.Y + Lots.RoofRise, lots.AimAt(Part("roof_ridge"), 11, 2.1f, 1, 0).Y, 3);
    }

    [Fact]
    public void A_very_deep_roof_keeps_climbing()
    {
        var lots = new Lots();
        Aim last = default!;
        for (int step = 0; step < 10; step++)
        {
            last = Put(lots, "roof_slate_slope", 1, 19 - 2 * step, floor: 1);
            Assert.Equal(Lots.Storey + step * Lots.RoofRise, last.Y, 3);
        }
        Assert.True(lots.AimAt(Part("chimney_stone"), 1, 1, 1, 0).Y > last.Y);
        Assert.Equal(last.Y + Lots.RoofRise, lots.AimAt(Part("roof_ridge"), 1, 0.1f, 1, 0).Y, 3);
    }

    [Fact]
    public void A_storey_that_cuts_a_different_corner_from_the_one_below_keeps_to_its_own_wall()
    {
        var lots = new Lots();
        var below = Put(lots, "wall_timber_diagonal", 1.6f, 1.7f);
        var beam = Put(lots, "beam_oak_diagonal", 1, 1);
        Assert.Equal((0, 0, Lots.Storey), (below.Turn, beam.Turn, beam.Y));
        // The upper storey follows the one below unless the builder turns it; here it is turned a quarter on.
        var above = Put(lots, "wall_timber_diagonal", 1, 1, floor: 1, turns: 1);
        Assert.Equal((90, Lots.Storey), (above.Turn, above.Y));
        // Its floor is as high as the beam under it, but belongs with its own wall.
        Assert.Equal(90, lots.AimAt(Part("floor_plank_corner"), 1, 1, 1, 0).Turn);
        // The ground floor's corner still goes with the ground floor's wall.
        Assert.Equal(0, lots.AimAt(Part("floor_plank_corner"), 1, 1, 0, 0).Turn);
    }

    [Fact]
    public void Nothing_out_of_reach_is_picked_because_something_in_reach_is_as_far()
    {
        var lots = new Lots();
        Put(lots, "floor_plank_corner", 1, 1);
        Put(lots, "wall_timber", 1.9f, 1);
        // The floor's middle is a hair inside reach of this spot and the wall's a hair outside it.
        Assert.Equal("floor_plank_corner", lots.Near(1.49999f, 2.2f, 0)?.Piece.Piece);
        Assert.Equal("wall_timber", lots.Near(1.6f, 2.1f, 0)?.Piece.Piece);
    }

    [Fact]
    public void A_spire_stands_on_its_own_and_tall_chimneys_sit_in_the_roof_like_the_short_one()
    {
        var lots = new Lots();
        var spire = Put(lots, "roof_slate_spire", 1, 1, floor: 2);
        Assert.Equal(2 * Lots.Storey, spire.Y);
        // Nothing climbs on from a spire, and a spire does not climb on from a slope.
        Assert.Equal(spire.Y, lots.AimAt(Part("roof_slate_slope"), 1, -1, 2, 0).Y);
        Put(lots, "roof_slate_slope", 5, 3, floor: 2);
        Assert.Equal(spire.Y, lots.AimAt(Part("roof_slate_spire"), 5, 1, 2, 0).Y);
        Assert.Equal(spire.Y + Lots.RoofRise, lots.AimAt(Part("roof_ridge"), 5, 2.1f, 2, 0).Y, 3);
        float sunk = lots.AimAt(Part("chimney_stone"), 5, 3, 2, 0).Y;
        Assert.Equal(sunk, lots.AimAt(Part("chimney_stone_tall"), 5, 3, 2, 0).Y);
        Assert.Equal(sunk, lots.AimAt(Part("chimney_brick_crooked"), 5, 3, 2, 0).Y);
        // A dormer is a slope with a window in it: the roof behind it climbs on as usual.
        var dormer = Put(lots, "dormer_slate", 7, 3, floor: 2);
        Assert.Equal(dormer.Y + Lots.RoofRise, lots.AimAt(Part("roof_slate_slope"), 7, 1, 2, 0).Y, 3);
    }

    [Fact]
    public void A_balcony_hangs_outside_the_wall_it_shares_a_place_with_and_outside_stairs_go_on_a_grid_corner()
    {
        var lots = new Lots();
        Put(lots, "floor_plank", 1, 1, floor: 1);
        var wall = Put(lots, "wall_timber_door", 1, 2.1f, floor: 1);        // the south wall of an upper room
        Assert.Equal(0, wall.Turn);
        // Pointed at from inside the room, it still hangs on the outside, and the wall does not refuse it.
        var balcony = Put(lots, "balcony_plank", 1, 1.8f, floor: 1);
        Assert.Equal((1f, Lots.Storey, 2f, 0), (balcony.X, balcony.Y, balcony.Z, balcony.Turn));
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("balcony_plank"), 1, 2.2f, 1, 0)));          // one to a face
        Assert.Null(lots.Refusal(lots.AimAt(Part("balcony_plank"), 1, 2.2f, 1, 1)));
        // A shop sign hangs from the same wall, above head height, and comes down with the rest of that floor.
        var sign = Put(lots, "hanging_sign", 1, 2.2f, floor: 1);
        Assert.Equal((1f, Lots.Storey + 2.5f, 2f, 0), (sign.X, sign.Y, sign.Z, sign.Turn));
        Assert.Equal(1, Lots.FloorOf(lots.Near(1, 2, 1, 0.3f)!.Value.Piece));
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("hanging_sign"), 1, 2.2f, 1, 0)));
        // With no wall there yet it faces away from the floor, as the wall will.
        Put(lots, "floor_plank", 5, 1, floor: 1);
        Assert.Equal(270, lots.AimAt(Part("balcony_plank"), 4.2f, 1, 1, 0).Turn);
        // Outside stairs are two cells long, with their middle on a corner of the grid on the wall's line, and turn by quarters.
        var stairs = lots.AimAt(Part("stairs_outside"), 1.9f, 0.3f, 0, 1);
        Assert.Equal((2f, 0f, 0f, 90), (stairs.X, stairs.Y, stairs.Z, stairs.Turn));
        // The ones that climb the other way go in the same place, and the two cannot share it.
        Assert.True(lots.Put(stairs));
        var other = lots.AimAt(Part("stairs_outside_r"), 1.9f, 0.3f, 0, 1);
        Assert.Equal((stairs.X, stairs.Y, stairs.Z, stairs.Turn), (other.X, other.Y, other.Z, other.Turn));
        Assert.NotNull(lots.Refusal(other));
        // Knee braces hang under the beam of the storey below, on the same face as the wall, and belong to that storey:
        // the beam over them and the balcony of the floor above share the place with them.
        Put(lots, "floor_plank", 1, 1);
        var under = Put(lots, "wall_timber", 1, 2.1f);
        var beam = Put(lots, "beam_oak", 1, 2.1f);
        var braces = Put(lots, "brace_oak_knee", 1, 1.9f);
        Assert.Equal((beam.X, beam.Y, beam.Z, under.Turn), (braces.X, braces.Y, braces.Z, braces.Turn));
        Assert.Equal((Lots.Storey, balcony.Y), (braces.Y, braces.Y));
        Assert.Equal(0, Lots.FloorOf(lots.Near(1, 2, 0, 0.3f)!.Value.Piece));
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("brace_oak_knee"), 1, 2.1f, 0, 0)));
        // Under an open floor with no wall, they face away from it like the wall would.
        Put(lots, "floor_plank", 9, 1, floor: 1);
        Put(lots, "floor_plank", 9, 1);
        Assert.Equal(180, lots.AimAt(Part("brace_oak_knee"), 9, 0.2f, 0, 0).Turn);
    }

    [Fact]
    public void A_ladder_and_the_hatch_over_it_face_the_same_way_whichever_goes_in_first()
    {
        var lots = new Lots();
        // The ladder first, turned a quarter: the hatch pointed at the cell over it takes that turn without being turned.
        Put(lots, "floor_plank", 1, 1);
        var ladder = Put(lots, "ladder_plank", 1.3f, 0.6f, turns: 1);
        Assert.Equal((1f, 0f, 1f, 90), (ladder.X, ladder.Y, ladder.Z, ladder.Turn));
        var hatch = Put(lots, "floor_plank_hatch", 0.5f, 1.5f, floor: 1);
        Assert.Equal((1f, Lots.Storey, 1f, 90), (hatch.X, hatch.Y, hatch.Z, hatch.Turn));
        Assert.Equal(Role.Floor, Part("floor_plank_hatch").Role);                   // it is a floor: a plain one cannot share its cell
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("floor_plank"), 1, 1, 1, 0)));
        // The hatch first: the next ladder up lines up with the hatch over it, and the builder's own turns count on from there.
        var higher = Put(lots, "floor_plank_hatch", 1, 1, floor: 2, turns: 2);
        Assert.Equal(180, higher.Turn);
        Assert.Equal(180, lots.AimAt(Part("ladder_plank"), 1, 1, 1, 0).Turn);
        Assert.Equal(270, lots.AimAt(Part("ladder_plank"), 1, 1, 1, 1).Turn);
        // A ladder with nothing over it, and a hatch with nothing under it, turn by quarters as the builder likes.
        Put(lots, "floor_plank", 5, 1);
        Assert.Equal(270, lots.AimAt(Part("ladder_plank"), 5, 1, 0, 3).Turn);
        Assert.Equal(90, lots.AimAt(Part("floor_plank_hatch"), 5, 1, 1, 1).Turn);
        // A ladder is its own storey's, and a second one cannot go in the same cell.
        Assert.Equal(0, Lots.FloorOf(lots.All.SelectMany(lot => lot.Pieces).First(p => p.Piece == "ladder_plank")));
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("ladder_plank"), 1, 1, 0, 2)));
    }

    [Fact]
    public void Inside_walls_stand_on_the_lines_between_cells_and_a_fireplace_backs_onto_its_wall()
    {
        var lots = new Lots();
        Put(lots, "floor_plank", 1, 1); Put(lots, "floor_plank", 3, 1);
        var outer = Put(lots, "wall_stone", 1, 2.1f);                                 // the south wall of the room
        Assert.Equal(0, outer.Turn);
        // A fireplace is pointed at from the room and shares the wall's place and turn, so its hearth is indoors.
        var hearth = Put(lots, "fireplace_stone", 1, 1.7f);
        Assert.Equal((outer.X, outer.Y, outer.Z, outer.Turn), (hearth.X, hearth.Y, hearth.Z, hearth.Turn));
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("fireplace_stone"), 1, 1.8f, 0, 0)));
        // An inside wall goes on the line between two floored cells, and nothing else can share that line.
        var inner = Put(lots, "partition_timber", 2.1f, 1);
        Assert.Equal((2f, 0f, 1f), (inner.X, inner.Y, inner.Z));
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("partition_plank"), 1.9f, 1, 0, 0)));
        Assert.NotNull(lots.Refusal(lots.AimAt(Part("wall_timber"), 2.1f, 1, 0, 0)));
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
        // So is the twin a part names, which is a part too though nobody chooses it, and names its twin back.
        foreach (var part in Lots.Parts.Where(p => p.Mirror != null))
        {
            Assert.Contains(part.Mirror, known);
            Assert.Equal(part.Piece, Lots.PartOf(part.Mirror!)?.Mirror);
            Assert.DoesNotContain(Lots.Parts, p => p.Piece == part.Mirror);
        }
        // What only a roof piece can have is not set on anything else.
        Assert.All(Lots.Parts.Where(p => p.Role != Role.Roof), p => Assert.True(p.Rise < 0 && p.Corner == RoofCorner.None && p.Climbs == 0));
        Assert.All(Lots.Parts.Where(p => p.Lift != 0), p => Assert.Equal(Role.Ledge, p.Role));
        Assert.All(Lots.Parts.Where(p => p.Mirror != null), p => Assert.Equal(Role.Gable, p.Role));
    }

    /// <summary>What the build menu says a thing of a home takes is what the land takes for it.</summary>
    [Fact]
    public void ThePartsListAgreesWithTheLandOnWhatFurnitureTakes()
    {
        var bar = Lots.PartOf("bar_counter")!; Assert.Equal((Realm.PlanksForABar, Realm.PotsForABar, Ware.Pot), (bar.Planks, bar.Many, bar.Of));
        var bed = Lots.PartOf("bed")!; Assert.Equal((Realm.PlanksForABed, Realm.ClothForABed, Ware.Cloth), (bed.Planks, bed.Many, bed.Of));
        foreach (var h in Holder.All) if (h.Piece != "") { var p = Lots.PartOf(h.Piece)!; Assert.Equal((h.Planks, h.Cloth), (p.Planks, p.Many)); }
        Assert.Equal(Realm.PlanksForACart, Lots.PartOf("cart")!.Planks); var fire = Lots.PartOf("fireplace_stone")!; Assert.Equal((Realm.PlanksForAHearth, Realm.BlocksForAHearth), (fire.Planks, fire.Blocks));
    }
}
