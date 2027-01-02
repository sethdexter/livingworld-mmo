using System.IO.Compression;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>A piece marked out and not yet up, as everybody near sees it: how it will stand, what it takes and what lies there for it.</summary>
public readonly record struct Marked(int Yard, int LotX, int LotZ, Laid Piece, int Planks, int Blocks, int Many = 0, Ware Of = default)
{
    public BuildPart Part => Lots.PartOf(Piece.Piece)!;
    public Point At => new(LotX + Piece.X, -(LotZ + Piece.Z));
}

// White outlines. A piece that somebody has not the planks for is marked out where it will stand, for all to see. Whoever comes by may bring to it what
// they can carry, as often as it takes; what is brought lies there and is counted, and the last of it puts the piece up.
public sealed partial class Host
{
    /// <summary>How near an outline somebody stands to lay a load down for it, how many one yard may have, and how far off they are seen.</summary>
    const double LaysWithin = 3.2, SeesMarks = 300; const int MostMarks = 600;
    double _marksAt, _portersAt;
    /// <summary>Somebody of the land who was paid to bring a load: by way of whoever sold it, and then to the outline. What they carry counts as brought from the start, so that it is never lost.</summary>
    sealed class Porter { public required Yard Yard; public required Lot Lot; public required Laid Piece; public required List<Point> Way; public required double Empty, Length; public double Gone, Facing; public required int Planks; public Point At; }
    readonly Dictionary<int, Porter> _porters = new();
    /// <summary>Metres a second somebody makes with a load.</summary>
    const double UnderLoad = 2;

    static Makings Lacking(Yard yard, Lot lot, in Laid piece) { var part = Lots.PartOf(piece.Piece)!; var had = yard.Brought.GetValueOrDefault((lot.X, lot.Z, piece)); return new(part.Planks - had.Planks, part.Blocks - had.Blocks, part.Many - had.Many, had.Many > 0 ? had.Of : part.Of); }
    /// <summary>What somebody has with them of what is lacking. A hide does for the tick of a bed.</summary>
    internal static Makings With(Settler me, in Makings lacks, string piece)
    {
        var of = lacks.Of; if (piece == "bed" && of == Ware.Cloth && lacks.Many > 0 && me.Has(of) == 0 && me.Has(Ware.Hide) > 0) of = Ware.Hide;
        return new(Math.Clamp(lacks.Planks, 0, me.Has(Stuff.Plank)), Math.Clamp(lacks.Blocks, 0, me.Has(Stuff.Block)), lacks.Many > 0 ? Math.Min(lacks.Many, me.Has(of)) : 0, of);
    }
    int Coming(Yard yard, Lot lot, Laid piece) => _porters.Values.Where(p => p.Yard == yard && p.Lot == lot && p.Piece == piece).Sum(p => p.Planks);
    static Aim AimOf(Yard yard, Lot lot, in Laid p) => new(Lots.PartOf(p.Piece)!, yard.Lots.All.Find(l => l.X == lot.X && l.Z == lot.Z), lot.X + p.X, p.Y, lot.Z + p.Z, p.Turn, Lots.FloorOf(p));
    static (Lot Lot, Laid Piece)? MarkAt(Yard yard, Aim aim)
    {
        foreach (var lot in yard.Marks.All) foreach (var p in lot.Pieces) if (Math.Abs(lot.X + p.X - aim.X) < 0.1f && Math.Abs(lot.Z + p.Z - aim.Z) < 0.1f && Math.Abs(p.Y - aim.Y) < 0.1f && p.Piece == aim.Part.Piece) return (lot, p); return null;
    }

    (Lot Lot, Laid Piece) Mark(Guest g, Yard yard, in Aim aim)
    {
        var (x, z) = aim.Lot is { } joins ? (joins.X, joins.Z) : Lot.MiddleFor(aim.X, aim.Z); var lot = yard.Marks.All.Find(l => l.X == x && l.Z == z); if (lot == null) yard.Marks.All.Add(lot = new Lot { X = x, Z = z });
        var piece = new Laid(aim.Part.Piece, aim.X - x, aim.Y, aim.Z - z, aim.Turn, aim.Floor); lot.Pieces.Add(piece); if (g.Who != yard.Keeper) yard.By[(x, z, piece)] = g.Who; g.Built.Add((yard, lot, piece)); if (g.Built.Count > 200) g.Built.RemoveAt(0); _yards.Version++; return (lot, piece);
    }
    static void Unmark(Yard yard, Lot lot, in Laid piece) { lot.Pieces.Remove(piece); if (lot.Pieces.Count == 0) yard.Marks.All.Remove(lot); yard.Brought.Remove((lot.X, lot.Z, piece)); yard.By.Remove((lot.X, lot.Z, piece)); }
    /// <summary>Takes an outline away. What was brought for it stays lying there, and is the keeper's.</summary>
    string? RubOut(Guest g, Yard yard, Lot lot, Laid piece)
    {
        var key = (lot.X, lot.Z, piece); if (g.Who != yard.Keeper && yard.By.GetValueOrDefault(key, -1) != g.Who) return "You did not mark that out.";
        var had = yard.Brought.GetValueOrDefault(key); Unmark(yard, lot, piece); Realm.LeaveLying(Realm.Settlers[yard.Keeper], new(lot.X + piece.X, -(lot.Z + piece.Z)), had.Planks, had.Blocks, had.Many, had.Of); _yards.Version++; return null;
    }

    /// <summary>Lays down for one outline what somebody has with them of what it lacks. Null if they had nothing for it.</summary>
    string? Bring(Guest g, Yard yard, Lot lot, Laid piece)
    {
        var me = g.Deals.Me; var gives = With(me, Lacking(yard, lot, piece), piece.Piece); if (gives.None) return null;
        if (gives.Planks > 0) me.Spend(Stuff.Plank, gives.Planks); if (gives.Blocks > 0) me.Spend(Stuff.Block, gives.Blocks); if (gives.Many > 0) me.Spend(gives.Of, gives.Many);
        var had = yard.Brought.GetValueOrDefault((lot.X, lot.Z, piece)); yard.Brought[(lot.X, lot.Z, piece)] = new(had.Planks + gives.Planks, had.Blocks + gives.Blocks, had.Many + gives.Many, gives.Many > 0 ? gives.Of : had.Of); _yards.Version++; _marksAt = 0;
        return Finish(yard, lot, piece) ?? $"You lay down {gives.Said}. {Still(yard, lot, piece)}";
    }
    static string Still(Yard yard, Lot lot, in Laid piece) { return $"{Lots.PartOf(piece.Piece)!.Label}: {Lacking(yard, lot, piece).Said} still to bring."; }

    /// <summary>Why one of the things of a home may not stand there, whatever it is made of.</summary>
    string? WhyNot(Own own, Settler keeper, Point at, int turn) => own switch { Own.Hearth => Realm.WhyNoHearth(keeper, at, true, turn), Own.Bed => Realm.WhyNoBed(keeper, at, true, turn), Own.Bar => Realm.WhyNoBar(keeper, at, true, turn), _ => Realm.WhyNoChest(keeper, at, Thing.Holds(own) ?? Vessel.Chest, true, turn) };

    /// <summary>Puts a piece up once all it takes lies there, and says what there is to say of it. Null while something is still lacking.</summary>
    string? Finish(Yard yard, Lot lot, Laid piece)
    {
        if (!Lacking(yard, lot, piece).None || Coming(yard, lot, piece) > 0) return null; var aim = AimOf(yard, lot, piece); var keeper = Realm.Settlers[yard.Keeper]; var at = new Point(aim.X, -aim.Z);
        if (Homely(piece.Piece) == Own.Hearth) { if (Realm.WhyNoHearth(keeper, at, true, piece.Turn) is { } not) return not; Realm.MakeHearth(keeper, at, true, piece.Turn); Unmark(yard, lot, piece); _yards.Version++; _marksAt = 0; return "The hearth is laid."; }
        int by = yard.By.GetValueOrDefault((lot.X, lot.Z, piece), yard.Keeper);
        if (piece.Piece == "cart") { var whose = Realm.Settlers[by]; if (whose.HasCart) return "It is all there, but whoever marked it out has a cart already."; Realm.CartBuilt(whose); Realm.StandCart(whose, at, piece.Turn * Math.PI / 180); Unmark(yard, lot, piece); _yards.Version++; _marksAt = 0; return "The cart stands. F by it opens it."; }
        if (Homely(piece.Piece) is not Own.None and var own)
        {
            if (WhyNot(own, keeper, at, piece.Turn) is { } not) return not; var of = yard.Brought.GetValueOrDefault((lot.X, lot.Z, piece)).Of;
            if (own == Own.Bed) Realm.MakeBed(keeper, at, of, piece.Turn); else if (own == Own.Bar) Realm.MakeBar(keeper, at, true, piece.Turn); else Realm.MakeChest(keeper, at, Thing.Holds(own) ?? Vessel.Chest, true, piece.Turn);
            Unmark(yard, lot, piece); _yards.Version++; _marksAt = 0; return own == Own.Bar ? "The bar is laid out. Some days of work are still to do." : $"{aim.Part.Label} is up.";
        }
        if (Realm.IsWorkPiece(piece.Piece) && FinishWork(yard, lot, piece, keeper, at) is { } worked) return worked;
        if (_guests.Values.Any(o => Yards.Through(aim, o.At, o.Up))) return "All of it is there. Stand clear, and it goes up.";
        if ((yard.Lots.Refusal(aim) ?? Realm.InTheWay(aim) ?? Realm.WhyNotBuild(keeper, at)) is { } why) return why;
        Unmark(yard, lot, piece);
        if (aim.Lot == null) { var fresh = new Lot { X = lot.X, Z = lot.Z }; yard.Lots.All.Add(fresh); aim = aim with { Lot = fresh }; }
        _marksAt = 0; return PutsUp(yard, aim, by, true) ?? $"{aim.Part.Label} is up.";
    }

    /// <summary>The outlines somebody can lay a load down for where they stand, the nearest first.</summary>
    List<(Yard Yard, Lot Lot, Laid Piece)> MarksBy(Point at)
    {
        var all = new List<(Yard, Lot, Laid, double Off)>(); foreach (var y in _yards.All) foreach (var lot in y.Marks.All) if (Math.Abs(lot.X - at.X) < 16 && Math.Abs(lot.Z + at.Y) < 16) foreach (var p in lot.Pieces) if (Map.Distance(new(lot.X + p.X, -(lot.Z + p.Z)), at) is var off && off < LaysWithin) all.Add((y, lot, p, off));
        return all.OrderBy(m => m.Off).Select(m => (m.Item1, m.Item2, m.Item3)).ToList();
    }
    /// <summary>A pile or a stack is goods laid by. Whoever may build there takes from it what they like: it stands while it is whole, and is an outline with a heap in it while it is not.</summary>
    static bool IsPile(string piece) => piece is "log_pile" or "stone_pile" or "ore_lump" or "hay_bale" or "plank_stack" or "block_stack";
    (Yard Yard, Lot Lot, Laid Piece, Makings Holds)? PileBy(Guest g)
    {
        (Yard, Lot, Laid, Makings)? best = null; double near = LaysWithin; var at = g.At;
        foreach (var y in _yards.All) if (y.Lets(g.Who)) foreach (var lots in new[] { y.Lots, y.Marks }) foreach (var lot in lots.All) if (Math.Abs(lot.X - at.X) < 16 && Math.Abs(lot.Z + at.Y) < 16) foreach (var p in lot.Pieces)
        {
            if (!IsPile(p.Piece) || lots == y.Lots && !p.Paid || Map.Distance(new(lot.X + p.X, -(lot.Z + p.Z)), at) is var off && off >= near) continue; var part = Lots.PartOf(p.Piece)!; var holds = new Makings(part.Planks, part.Blocks, part.Many, part.Of);
            if (lots == y.Marks) { holds = y.Brought.GetValueOrDefault((lot.X, lot.Z, p)); holds = holds with { Planks = holds.Planks - Coming(y, lot, p) }; if (holds.None) continue; }
            near = off; best = (y, lot, p, holds);
        }
        return best is { } b && MarksBy(at).FirstOrDefault() is { Yard: not null } m && !m.Piece.Equals(b.Item3) && Map.Distance(new(m.Lot.X + m.Piece.X, -(m.Lot.Z + m.Piece.Z)), at) < near ? null : best;
    }
    /// <summary>Takes so many out of a pile, as far as they can carry them.</summary>
    string? TakeFrom(Guest g, int count)
    {
        if (PileBy(g) is not var (y, lot, piece, holds)) return "It is gone."; if (Held(y, lot, piece)) return Holds; var me = g.Deals.Me; var key = (lot.X, lot.Z, piece); if (count < 1) return null;
        int planks = holds.Planks > 0 ? me.Take(Stuff.Plank, Math.Min(count, holds.Planks)) : 0, blocks = holds.Blocks > 0 ? me.Take(Stuff.Block, Math.Min(count, holds.Blocks)) : 0, many = holds.Many > 0 ? me.Take(holds.Of, Math.Min(count, holds.Many)) : 0; if (planks + blocks + many == 0) return "You cannot carry any more.";
        bool stood = y.Lots.All.Contains(lot); int by = y.By.GetValueOrDefault(key, y.Keeper); if (stood) { y.Lots.Take(lot, piece); y.By.Remove(key); Built(y, lot); }
        var left = stood ? holds : y.Brought[key]; left = left with { Planks = left.Planks - planks, Blocks = left.Blocks - blocks, Many = left.Many - many };
        if (left.None) { if (!stood) Unmark(y, lot, piece); }
        else
        {
            var marked = lot; if (stood) { marked = y.Marks.All.Find(l => l.X == lot.X && l.Z == lot.Z); if (marked == null) y.Marks.All.Add(marked = new Lot { X = lot.X, Z = lot.Z }); piece = piece with { Paid = false }; marked.Pieces.Add(piece); if (by != y.Keeper) y.By[(lot.X, lot.Z, piece)] = by; }
            y.Brought[(lot.X, lot.Z, piece)] = left;
        }
        _yards.Version++; _marksAt = 0; return $"You take {new Makings(planks, blocks, many, holds.Of).Said}. {(left.None ? "That was the last of it." : $"{left.Said} left.")}";
    }

    /// <summary>What there is to do about the outlines here: what F says, and whether they have something with them for one.</summary>
    (string Prompt, bool Has)? MarkHere(Guest g)
    {
        if (PileBy(g) is { } pile) return ($"F  the {Lots.PartOf(pile.Piece.Piece)!.Label.ToLower()}: {pile.Holds.Said}", false); var by = MarksBy(g.At); if (by.Count == 0) return null; var me = g.Deals.Me;
        foreach (var (y, lot, p) in by) { var lacks = Lacking(y, lot, p); if (With(me, lacks, p.Piece) is { None: false } has) return ($"F  lay down {has.Said} for the {Lots.PartOf(p.Piece)!.Label.ToLower()}: {lacks.Said} to bring", true); }
        return ($"F  look at what is marked out: {Still(by[0].Yard, by[0].Lot, by[0].Piece).ToLower().TrimEnd('.')}", false);
    }
    /// <summary>Lays down all they have for the outlines here, the nearest first.</summary>
    string? LayHere(Guest g) { string? said = null; if (PileBy(g) != null) return null; foreach (var (y, lot, p) in MarksBy(g.At)) if (y.Marks.All.Contains(lot) && Bring(g, y, lot, p) is { } s) said = s; return said; }

    Sheet? MarkPage(Guest g)
    {
        if (PileBy(g) is { } pile)
        {
            var whole = Lots.PartOf(pile.Piece.Piece)!; int all = pile.Holds.Planks + pile.Holds.Blocks + pile.Holds.Many; bool marked = pile.Yard.Marks.All.Contains(pile.Lot); var about = new List<Line> { new($"{pile.Holds.Said} {(all == 1 ? "lies" : "lie")} here.", new[] { 1, 5, all }.Where(n => n <= all).Distinct().Select(n => new Knob($"mark:take:{n}", n == all ? "Take all you can carry" : $"Take {n}", true)).ToArray()) };
            if (marked) { var wants = Lacking(pile.Yard, pile.Lot, pile.Piece); about.Add(new($"There is room for {wants.Said} more.", new Knob("mark:lay", "Lay down what you have", !With(g.Deals.Me, wants, pile.Piece.Piece).None))); } return new(whole.Label, "", about.ToArray());
        }
        var by = MarksBy(g.At); if (by.Count == 0) return null; var (y, lot, piece) = by[0]; var part = Lots.PartOf(piece.Piece)!; var lacks = Lacking(y, lot, piece); int planks = lacks.Planks, coming = Coming(y, lot, piece); var rows = new List<Line>();
        rows.Add(new($"It takes {part.Takes}. {(!lacks.None ? $"{lacks.Said} still to bring." : "All of it is seen to.")}{(coming > 0 ? $" {Labour.Count(Stuff.Plank, coming)} on the way here." : "")} Anybody may bring some, a load at a time."));
        if (lacks.None && coming == 0 && Finish(y, lot, piece) is { } blocked) rows.Add(new($"[color=#d08770]{blocked}[/color]"));
        if (planks > 0) rows.Add(OfferFor(g, planks) is { } o ? new($"{Realm.Souls[o.Who].Name} would fetch {Labour.Count(Stuff.Plank, o.Planks)} from the {Realm.NameOf(Realm.Families[o.From])} family and carry them here for [color=#e3a857]{o.Price:N0}[/color], timber and all.", new Knob($"mark:send:{o.Who}:{o.Planks}:{o.Price}", "Pay them to", g.Deals.Me.Coins >= o.Price)) : new("Nobody near has planks to sell and time to carry them just now."));
        if (g.Who == y.Keeper || y.By.GetValueOrDefault((lot.X, lot.Z, piece), -1) == g.Who) { var knobs = new List<Knob> { new("mark:rub", "Rub this out", true) }; if (g.Who == y.Keeper) knobs.Add(new("mark:all", "Rub out all of yours here", true)); rows.Add(new("What was brought stays lying here.", knobs.ToArray())); }
        return new(part.Label + ", marked out", $"{g.Deals.Me.Coins:N0} coins on you.", rows.ToArray());
    }
    (int Who, int From, int Planks, long Price)? OfferFor(Guest g, int planks) => _now.Hour is < 6 or > 19 ? null : Realm.LoadOffer(g.Deals.Me, g.At, planks, id => !_porters.ContainsKey(id) && !Loose(id) && _frames.Where(id, _part, _now) != null);
    string? MarkDo(Guest g, string[] w)
    {
        if (w.Length > 1 && w[1] == "take") return TakeFrom(g, w.Length > 2 && int.TryParse(w[2], out int some) ? some : 0);
        if (w.Length > 1 && w[1] == "lay") return PileBy(g) is { } pile && pile.Yard.Marks.All.Contains(pile.Lot) ? Bring(g, pile.Yard, pile.Lot, pile.Piece) : "There is no room for more.";
        var by = MarksBy(g.At); if (by.Count == 0 || w.Length < 2) return "It is gone."; var (y, lot, piece) = by[0]; int N(int i) => i < w.Length && int.TryParse(w[i], out int n) ? n : -1;
        if (w[1] == "rub") return RubOut(g, y, lot, piece);
        if (w[1] == "all" && g.Who == y.Keeper) { foreach (var l in y.Marks.All.Where(l => Math.Abs(l.X - lot.X) < 20 && Math.Abs(l.Z - lot.Z) < 20).ToList()) foreach (var p in l.Pieces.ToList()) RubOut(g, y, l, p); return null; }
        if (w[1] != "send" || OfferFor(g, Lacking(y, lot, piece).Planks) is not { } o) return "Nobody can just now."; if (o.Who != N(2) || o.Planks != N(3) || o.Price > N(4)) return "That has changed. Look again.";
        if (_frames.Where(o.Who, _part, _now) is not { } stands || !Realm.SendLoad(g.Deals.Me, o)) return "Nobody can just now.";
        var shop = Realm.HomeOf(Realm.Families[o.From]); var way = Realm.Way(stands.At, shop); double empty = TownPlan.Length(way); way.AddRange(Realm.Way(shop, g.At).Skip(1));
        var had = y.Brought.GetValueOrDefault((lot.X, lot.Z, piece)); y.Brought[(lot.X, lot.Z, piece)] = had with { Planks = had.Planks + o.Planks }; _yards.Version++; _marksAt = 0;
        _porters[o.Who] = new() { Yard = y, Lot = lot, Piece = piece, Way = way, Empty = empty, Length = TownPlan.Length(way), Planks = o.Planks, At = stands.At }; return $"{Realm.Souls[o.Who].Name} goes to fetch them.";
    }
    /// <summary>Those who bring loads walk on, and lay down what they have where they were sent. The gate is held.</summary>
    void Porters(double delta)
    {
        foreach (var (id, p) in _porters.ToList())
        {
            p.Gone += UnderLoad * delta; var was = p.At; p.At = TownPlan.Along(p.Way, Math.Min(p.Gone, p.Length)); if (Map.Distance(was, p.At) > 0.01) p.Facing = Math.Atan2(p.At.Y - was.Y, p.At.X - was.X);
            bool dead = !Realm.Souls[id].Alive; if (p.Gone < p.Length && !dead) continue; _porters.Remove(id); _marksAt = 0; if (!dead) Bolts(id, p.At); if (p.Yard.Marks.All.Contains(p.Lot)) Finish(p.Yard, p.Lot, p.Piece);
        }
    }

    /// <summary>Once a second: what is all there goes up as soon as nobody is in its way, and everybody is told of the outlines near them.</summary>
    void ShowMarks()
    {
        if (_time < _marksAt) return; _marksAt = _time + 1;
        foreach (var y in _yards.All) foreach (var key in y.Brought.Keys.ToList()) if (y.Marks.All.Find(l => l.X == key.X && l.Z == key.Z) is { } lot && lot.Pieces.Contains(key.Piece)) Finish(y, lot, key.Piece);
        foreach (var g in _guests.Values)
        {
            var near = new List<(Yard Y, Lot L, Laid P)>(); foreach (var y in _yards.All) foreach (var lot in y.Marks.All) if (Map.Distance(new(lot.X, -lot.Z), g.At) < SeesMarks) foreach (var p in lot.Pieces) near.Add((y, lot, p));
            if (near.Count == 0 && g.Marks == null) continue; var bytes = new MemoryStream(); bytes.WriteByte((byte)Tells.Marks);
            using (var zip = new BrotliStream(bytes, CompressionLevel.Fastest, true)) using (var to = new BinaryWriter(zip))
            { to.Write(near.Count); foreach (var (y, l, p) in near) { var had = y.Brought.GetValueOrDefault((l.X, l.Z, p)); Yards.WriteMark(to, new(y.Keeper, l.X, l.Z, p, had.Planks - Coming(y, l, p), had.Blocks, had.Many, had.Of)); } }
            var all = bytes.ToArray(); if (g.Marks != null && all.AsSpan().SequenceEqual(g.Marks)) continue; g.Marks = near.Count == 0 ? null : all; Send(g, all);
        }
    }
}
