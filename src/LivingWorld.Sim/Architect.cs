namespace LivingWorld.Sim;

public enum Walling : byte { Timber, Stone, Brick }
/// <summary>What stands behind a house: nothing, a low lean-to one cell deep, or a gabled wing two cells deep.</summary>
public enum Behind : byte { Nothing, LeanTo, Wing }

/// <summary>What a household wants of a house, and what it can spend.</summary>
public readonly record struct Needs(int Seed, int People, Job Trade, long Purse, bool Stony = false);

/// <summary>
/// What a house is meant to be, in a few numbers. Every piece follows from it, so two houses with the same numbers are
/// the same house, and a house that is added to keeps every piece the old and the new drawing share.
/// </summary>
/// <param name="Left">The left wall, in cells from the middle of the plot.</param>
/// <param name="Sign">The trade whose sign hangs over the street, or none. Not always the one whose bench is drawn: a household can follow several.</param>
/// <param name="Comfort">0 for the bare shell of a hut, 1 for a decent home, 2 for a fine one.</param>
public readonly record struct Design(int Seed, int Left, int Wide, int Storeys, Behind Behind, int BackWide, Walling Ground, bool Slate, bool Hipped, int Comfort, Job Trade, int Beds, Job Sign = Job.None)
{
    public bool Drawn => Wide > 0;
}

/// <summary>
/// Draws up houses for the townsfolk from the same pieces a player builds with. Each piece is aimed and put up through
/// <see cref="Lots"/>, so what a player may not build, they may not either.
/// </summary>
public static class Architect
{
    /// <summary>The most a house may take of its plot, in cells of 2 m: across the front, and storeys.</summary>
    public const int Widest = 4, Tallest = 3;
    /// <summary>The front wall stands forward on the plot, so that there is room behind for whatever is added later.</summary>
    const float Cell = Lots.Cell, Front = 4, Middle = Front - Cell, Back = Middle - Cell;

    static double Roll(in Design d, int a, int b = 0) => World.Own(d.Seed, a, b);

    // ---- what to build ----

    /// <summary>
    /// The house a household would choose: of the shapes that fit the plot and hold everyone, the one that costs least
    /// to their own way of thinking. Nobody draws what they cannot pay for; those with little make do with less room.
    /// </summary>
    public static Design For(in Needs who, in Pitch on)
    {
        int beds = Math.Max(1, (who.People + 1) / 2);
        double each = who.Purse / (double)Math.Max(1, who.People);
        int comfort = each < 2500 ? 0 : each < 7000 ? 1 : 2;
        int room = beds + comfort;          // those who can pay for it like room to spare
        Design best = default; double bestCost = double.MaxValue; int bestBeds = 0;
        int least = Math.Min(3, on.Wide);       // two cells are too cramped to live in, unless there is no ground for more
        for (int wide = least; wide <= on.Wide; wide++)
            for (int storeys = 1; storeys <= Tallest; storeys++)
                foreach (var behind in new[] { Behind.Nothing, Behind.LeanTo, Behind.Wing })
                {
                    var d = Shape(who, on, wide, storeys, behind, comfort);
                    if (!Allowed(d) || !Fits(d, on)) continue;
                    double cost = Cost(d);
                    if (cost > who.Purse && !(wide == least && storeys == 1 && behind == Behind.Nothing)) continue;
                    int holds = Math.Min(room, Sleeps(d));
                    cost += (on.Wide - wide) * GapCosts;         // a gap in the row is a wall in the weather
                    double felt = cost * (0.6 + 0.4 * World.Own(who.Seed, wide, 31) + 0.4 * World.Own(who.Seed, storeys, 32) + 0.3 * World.Own(who.Seed, (int)behind, 33));       // tastes differ
                    if (holds > bestBeds || holds == bestBeds && felt < bestCost) { best = d with { Beds = Math.Min(beds, holds) }; bestCost = felt; bestBeds = holds; }
                }
        return best;
    }

    /// <summary>
    /// The next thing a household would add to the house it has: a storey, more width, or something behind. The old
    /// walls stay where they are. Null if nothing helps, or nothing they can pay for.
    /// </summary>
    public static Design? Larger(Design now, Needs who, Pitch on)
    {
        int beds = Math.Max(1, (who.People + 1) / 2);
        Design? best = null; double bestCost = double.MaxValue;
        void Try(Design d)
        {
            if (!Allowed(d) || !Fits(d, on)) return;
            d = d with { Beds = Math.Min(beds, Sleeps(d)) };
            if (d.Beds <= now.Beds) return;
            double extra = Math.Max(500, Cost(d) - Cost(now));
            if (extra * 1.2 > who.Purse) return;
            double felt = extra / (d.Beds - now.Beds) * (0.7 + 0.6 * World.Own(who.Seed, d.Wide * 16 + d.Storeys * 4 + (int)d.Behind, 37));
            if (felt < bestCost) { best = d; bestCost = felt; }
        }
        Try(now);
        Try(now with { Storeys = now.Storeys + 1 });
        Try(now with { Wide = now.Wide + 1 });
        Try(now with { Wide = now.Wide + 1, Left = now.Left - 1 });
        if (now.Behind == Behind.Nothing) { Try(now with { Behind = Behind.LeanTo, BackWide = BackFor(now) }); Try(now with { Behind = Behind.Wing, BackWide = 2 }); }
        // Where no one step makes room for a bed (a low house with a bench in it gains none from a floor or a bay alone), two at once.
        if (best == null)
        {
            var up = now with { Storeys = now.Storeys + 1 };
            Try(up with { Wide = now.Wide + 1 }); Try(up with { Wide = now.Wide + 1, Left = now.Left - 1 });
            if (now.Behind == Behind.Nothing) { Try(up with { Behind = Behind.LeanTo, BackWide = BackFor(up) }); Try(up with { Behind = Behind.Wing, BackWide = 2 }); }
        }
        return best;
    }

    /// <summary>What leaving a cell of the front unbuilt counts for, in coins.</summary>
    const double GapCosts = 5000;
    static bool Fits(in Design d, in Pitch on) => d.Left >= on.Left && d.Left + d.Wide <= on.Left + on.Wide && 2 + (d.Behind == Behind.Wing ? 2 : d.Behind == Behind.LeanTo ? 1 : 0) <= on.Deep;

    /// <summary>How wide a front a household asks for, in cells: all a house may have. How much of it they build on is a matter of what they can pay (For).</summary>
    public static int FrontFor(in Needs who) => Widest;
    /// <summary>What the first families of a walled town took, where ground is short.</summary>
    internal static int FrontFor(int people, double means) => Math.Clamp(2 + (people > 4 ? 1 : 0) + (int)(means * 0.75), 2, Widest);

    static int BackFor(in Design d) => 1 + (int)(Roll(d, 41) * Math.Min(d.Wide, 3));

    static Design Shape(Needs who, in Pitch on, int wide, int storeys, Behind behind, int comfort)
    {
        double R(int n) => World.Own(who.Seed, n, 0);
        var d = new Design(who.Seed, on.Left + (int)(R(1) * (on.Wide - wide + 1)), wide, storeys, behind, 0,
            comfort == 0 || R(2) < (who.Stony ? 0.1 : 0.7) ? Walling.Timber : who.Stony ? Walling.Stone : Walling.Brick, comfort > 0 && R(4) < 0.2 + 0.3 * comfort, R(5) < 0.2, comfort, who.Trade, 1);
        return d with { BackWide = behind == Behind.LeanTo ? BackFor(d) : behind == Behind.Wing ? 2 : 0 };
    }

    /// <summary>A lean-to and a wing rest against the wall of an upper storey, so there has to be one.</summary>
    static bool Allowed(in Design d) => d.Wide is >= 2 and <= Widest && d.Storeys is >= 1 and <= Tallest && d.Left >= -2 && d.Left + d.Wide <= 2
        && (d.Behind == Behind.Nothing || d.Storeys >= 2) && d.BackWide <= d.Wide;

    // ---- rooms ----

    /// <summary>The columns behind the house that something stands on: the last ones, clear of the stairs.</summary>
    static int BackFrom(in Design d) => d.Wide - d.BackWide;

    /// <summary>The column the front door is in: never the last, where the hearth and the table are.</summary>
    /// <summary>Where the front door of a design is and the middle of the cell behind it, measured as its pieces are.</summary>
    public static (float X, float Front, float Inside) WayIn(in Design d) => ((d.Left + DoorAt(d)) * Cell + 1, Front, Front - 1);
    static int DoorAt(in Design d) => d.Wide == 2 ? 0 : (int)(Roll(d, 51) * 2);

    /// <summary>
    /// Cells with room for a bed, best first. A cell is (column, row, storey), rows counted from the front. Kept clear:
    /// the stairs and the way off them, the hearth, the way in from the door, and the table.
    /// </summary>
    static List<(int C, int R, int S)> BedCells(in Design d)
    {
        var cells = new List<(int, int, int)>();
        for (int s = d.Storeys - 1; s >= 1; s--)
            for (int c = d.Wide - 1; c >= 1; c--) { cells.Add((c, 1, s)); if (c > 1 || d.Wide == 2) cells.Add((c, 0, s)); }
        for (int r = 2; r < 2 + (d.Behind == Behind.Wing ? 2 : d.Behind == Behind.LeanTo ? 1 : 0); r++)
            for (int c = BackFrom(d); c < d.Wide; c++) if (r > 2 || c != LinkAt(d) || d.BackWide == 1) cells.Add((c, r, 0));
        if (d.Storeys == 1) { cells.Add((0, 1, 0)); for (int c = 1; c < d.Wide - 1; c++) cells.Add((c, 1, 0)); }
        return cells;
    }
    static int Sleeps(in Design d) => BedCells(d).Count - (NeedsBench(d) ? 1 : 0) is var n && n < 1 ? 1 : n;
    /// <summary>The column with the doorway through to what stands behind.</summary>
    static int LinkAt(in Design d) => Math.Max(1, BackFrom(d));

    static string? BenchFor(Job trade) => trade switch
    {
        Job.Carter or Job.Builder or Job.Woodcutter => "workbench", Job.Healer => "herb_rack", Job.Miner => "mason_bench", Job.Baker => "bread_oven", _ => Callings.Of(trade)?.Bench
    };
    /// <summary>The sign a trade hangs out, or null for one that has nothing to sell at its own door. A trade the kit has no picture for hangs a plain board.</summary>
    public static string? SignFor(Job trade) => trade switch
    {
        Job.Baker or Job.Miller => "sign_loaf", Job.Smith or Job.Joiner => "sign_hammer", Job.Shoemaker => "sign_boot", Job.Tailor or Job.Weaver => "sign_shears",
        Job.Innkeeper or Job.Brewer => "sign_cup", Job.Scribe => "sign_book", Job.Butcher or Job.Potter or Job.Tanner or Job.Chandler or Job.Healer or Job.Grocer or Job.Sawyer => "hanging_sign", _ => null
    };
    static bool NeedsBench(in Design d) => BenchFor(d.Trade) != null && BedCells(d).Count > 1;

    // ---- every piece ----

    /// <summary>What a piece asks of a builder, counted in planks laid. Stone they cut and dress themselves, which takes longer.</summary>
    public static double Effort(string piece) => Lots.PartOf(piece) is { } p ? Math.Max(0.5, p.Planks + p.Blocks * Carpentry.BlockEffort) : 0.5;

    static readonly System.Collections.Concurrent.ConcurrentDictionary<Design, double> Costs = new();
    /// <summary>What a design would cost in timber and builders' fees at ordinary prices.</summary>
    public static double Cost(in Design d)
    {
        // Its look changes little, so houses of one shape share a price.
        var shape = d with { Seed = 0, Left = 0, Hipped = false, Trade = Job.None, Beds = 1, Sign = Job.None };
        if (shape.Wide + shape.Left > 2) shape = shape with { Left = -2 };
        return Costs.GetOrAdd(shape, s =>
        {
            double cost = 0;
            var plan = Draw(s, out int shell);
            for (int i = 0; i < shell; i++) cost += (Lots.PartOf(plan[i].Piece)!.Planks / (double)Labour.PlanksPerLog) * Carpentry.LogPrice + Effort(plan[i].Piece) / Carpentry.PlanksPerDay * Carpentry.Fee;
            return cost;
        });
    }

    /// <summary>
    /// Every piece of a house in the order it goes up: each storey's floor, posts, stairs, walls and beams, then the
    /// roof and the hearth, and last the furniture. Measured from the middle of the plot, the front toward +z.
    /// </summary>
    /// <param name="shell">How many of them make the house. The rest is furniture, which can wait until they live there.</param>
    public static Laid[] Draw(Design d, out int shell)
    {
        var lots = new Lots();
        float left = d.Left * Cell, right = left + d.Wide * Cell;
        float X(int c) => left + c * Cell + 1;
        float Z(int r) => Front - r * Cell - 1;
        bool Put(string piece, float x, float z, int floor, int turns = 0) => lots.Put(lots.AimAt(Lots.PartOf(piece)!, x, z, floor, turns), true, true);
        bool fine = d.Comfort > 0;
        int door = DoorAt(d), backFrom = BackFrom(d), deep = d.Behind == Behind.Wing ? 2 : d.Behind == Behind.LeanTo ? 1 : 0;
        float backLeft = left + backFrom * Cell, backEnd = Back - deep * Cell;
        string stone = d.Ground == Walling.Brick ? "wall_brick" : "wall_stone";
        bool shop = d.Trade is Job.Baker or Job.Smith && fine;

        // One wall, chosen by where it is, so that it stays the same when the rest of the house changes.
        string Wall(int storey, int key, bool open, bool behind)
        {
            bool timber = storey > 0 || behind || d.Ground == Walling.Timber;
            string plain = timber ? "wall_timber" : stone;
            if (!open || Roll(d, 100 + storey, key) > 0.62) return plain;
            double kind = Roll(d, 200 + storey, key);
            if (timber) return kind < 0.4 ? "wall_timber_window" : kind < 0.6 ? "wall_timber_window_small" : kind < 0.75 ? "wall_timber_window_tall" : kind < 0.88 ? "wall_timber_window_shuttered" : "wall_timber_window_wide";
            return d.Ground == Walling.Brick ? "wall_brick_window" : kind < 0.5 ? "wall_stone_window" : kind < 0.75 ? "wall_stone_window_small" : "wall_stone_window_shuttered";
        }
        // Walls are aimed at from a little outside, which is the way they then face.
        const float Out = 0.2f;

        for (int s = 0; s < d.Storeys; s++)
        {
            for (int c = 0; c < d.Wide; c++)
                for (int r = 0; r < 2; r++)
                    if (s == 0 || c > 0 || r == 0) Put("floor_plank", X(c), Z(r), s);        // open above the stairs
            for (int i = 0; i <= d.Wide; i++)
            {
                bool end = i == 0 || i == d.Wide;
                if (end || fine) { Put("post_oak", left + i * Cell, Front, s); Put("post_oak", left + i * Cell, Back, s); }
                if (end && fine) Put("post_oak", left + i * Cell, Middle, s);
            }
            if (s + 1 < d.Storeys) Put("stairs_plank_steep", left + 1.5f, Middle - 0.5f, s, 1);
            for (int c = 0; c < d.Wide; c++)
            {
                bool link = s == 0 && deep > 0 && c == LinkAt(d), hidden = s == 0 && c >= backFrom && deep > 0;
                string front = s == 0 && c == door ? (d.Ground == Walling.Timber ? fine && Roll(d, 52) < 0.4 ? "wall_timber_door_porch" : "wall_timber_door" : d.Ground == Walling.Brick ? "wall_brick_door" : Roll(d, 52) < 0.4 ? "wall_stone_door_porch" : "wall_stone_door")
                    : s == 0 && shop && c == 1 - door ? Roll(d, 53) < 0.5 ? "wall_timber_shopfront_red" : "wall_timber_shopfront_green"
                    : Wall(s, d.Left + c, true, false);
                Put(front, X(c), Front + Out, s);
                bool covered = s == 1 && deep > 0 && c >= backFrom;
                Put(link ? "partition_timber_door" : Wall(s, 20 + d.Left + c, fine && !hidden && !covered, false), X(c), Back - Out, s);
            }
            for (int r = 0; r < 2; r++)
            {
                Put(Wall(s, 40 + r, fine, false), left - Out, Z(r), s);
                Put(Wall(s, 50 + r, r == 0, false), right + Out, Z(r), s);        // the hearth is on the right, at the back
            }
            for (int c = 0; c < d.Wide; c++) { Put("beam_oak", X(c), Front + Out, s); Put("beam_oak", X(c), Back - Out, s); }
            for (int r = 0; r < 2; r++) { Put("beam_oak", left - Out, Z(r), s); Put("beam_oak", right + Out, Z(r), s); }
            if (s > 0 && d.Comfort == 2 && d.Wide > 2) { Put("partition_timber", left + 4, Z(1), s); Put("partition_timber_door", left + 4, Z(0), s); }
        }

        string thatch = d.Slate ? "roof_slate" : "roof_thatch";
        if (deep > 0)
        {
            float edge = backLeft;
            for (int r = 2; r < 2 + deep; r++) for (int c = backFrom; c < d.Wide; c++) Put("floor_plank", X(c), Z(r), 0);
            foreach (float x in new[] { edge, right }) Put("post_oak", x, backEnd, 0);
            for (int c = backFrom; c < d.Wide; c++) { Put(Wall(0, 60 + d.Left + c, true, true), X(c), backEnd - Out, 0); Put("beam_oak", X(c), backEnd - Out, 0); }
            for (int r = 2; r < 2 + deep; r++)
            {
                Put(Wall(0, 70 + r, true, true), edge - Out, Z(r), 0); Put(Wall(0, 80 + r, true, true), right + Out, Z(r), 0);
                if (deep == 2) { Put("beam_oak", edge - Out, Z(r), 0); Put("beam_oak", right + Out, Z(r), 0); }
            }
            if (deep == 1)
            {
                for (int c = backFrom; c < d.Wide; c++) Put(thatch + "_slope_low", X(c), Z(2), 1, 2);
                Put("gable_timber_low", edge, Z(2), 1); Put("gable_timber_low", right, Z(2), 1);
            }
            else
            {
                for (int r = 2; r < 4; r++) { Put(thatch + (r == 3 ? "_slope_end_l" : "_slope"), X(backFrom), Z(r), 1, 3); Put(thatch + (r == 3 ? "_slope_end_r" : "_slope"), X(backFrom + 1), Z(r), 1, 1); }
                for (int c = backFrom; c < d.Wide; c++) Put("gable_timber", X(c), backEnd, 1);
                for (int r = 2; r < 4; r++) Put(d.Slate ? "roof_ridge" : "roof_ridge_thatch", edge + Cell, Z(r), 1);
            }
        }

        int top = d.Storeys;
        if (fine) for (int c = 0; c < d.Wide; c++) for (int r = 0; r < 2; r++) Put("floor_plank", X(c), Z(r), top);
        for (int c = 0; c < d.Wide; c++)
        {
            bool first = c == 0, last = c == d.Wide - 1;
            if (d.Hipped && (first || last)) { Put(thatch + "_hip", X(c), Z(0), top, first ? 3 : 0); Put(thatch + "_hip", X(c), Z(1), top, first ? 2 : 1); continue; }
            bool dormer = d.Comfort == 2 && !first && !last && Roll(d, 90, d.Left + c) < 0.5;
            Put(dormer ? d.Slate ? "dormer_slate" : "dormer_thatch" : thatch + (first ? "_slope_end_l" : last ? "_slope_end_r" : "_slope"), X(c), Z(0), top);
            Put(thatch + (first ? "_slope_end_r" : last ? "_slope_end_l" : "_slope"), X(c), Z(1), top, 2);
        }
        if (!d.Hipped) foreach (float x in new[] { left, right }) { Put("gable_timber", x, Z(0), top); Put("gable_timber", x, Z(1), top); }
        for (int c = d.Hipped ? 1 : 0; c < d.Wide - (d.Hipped ? 1 : 0); c++) Put(d.Slate ? "roof_ridge" : "roof_ridge_thatch", X(c), Middle, top);
        Put("fireplace_stone", right - Out, Z(1), 0);
        Put(d.Comfort == 2 && Roll(d, 91) < 0.4 ? "chimney_brick_crooked" : "chimney_stone", right - 1, Z(1), top);
        shell = lots.Count;

        // The table stands in the front corner by the hearth. The cell inside the door is left clear.
        Put("table", right - 1, Middle + 1, 0); Put("bench", right - 1, Middle + 0.25f, 0); if (fine) Put("bench", right - 1, Middle + 1.75f, 0);
        var cells = BedCells(d); int next = 0;
        for (int i = 0; i < d.Beds && next < cells.Count;) { var (c, r, s) = cells[next++]; float x = X(c) + (r == 1 ? 0.25f : 0); int t = r % 2 == 0 ? 4 : 0; if (new (float, float, int)[] { (0, 0, t), (0.4f, 0, 2), (-0.4f, 0, 2), (0, 0.4f, 2), (0, -0.4f, 2) }.Any(k => Put("bed", x + k.Item1, Z(r) + k.Item2, s, k.Item3))) i++; }       // clear of the door, or turned along the wall
        if (BenchFor(d.Trade) is { } bench) for (int k = cells.Count - 1; k >= next; k--)
        {
            var (c, r, s) = cells[k];
            // Leave room behind the anvil for the forge. Keep the anvil as the worker's first work spot.
            if (d.Trade == Job.Smith && Put(bench, X(c), Z(r) + 0.65f, s)) { Put("forge", X(c), Z(r) - 0.3f, s); break; }
            if (Put(bench, X(c), Z(r) - (d.Trade == Job.Baker ? 0 : 0.25f), s)) break;
        }
        if (d.Storeys > 1 && door != 0) { Put("barrel", left + 0.5f, Middle + 0.5f, 0); Put("sack", left + 0.5f, Middle + 1.25f, 0); if (fine) Put("crate", left + 1.25f, Middle + 1.5f, 0); }
        if (SignFor(d.Sign) is { } sign) Put(sign, X(1 - door), Front + Out, 0);        // beside the door, clear of a porch
        // The first piece staked out a lot of its own, wherever it fell; a house is measured from the middle of its plot.
        return lots.All.SelectMany(lot => lot.Pieces.Select(p => p with { X = p.X + lot.X, Z = p.Z + lot.Z })).ToArray();
    }
}
