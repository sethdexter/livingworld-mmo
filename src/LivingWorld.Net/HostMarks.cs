using System.IO.Compression;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>A piece marked out and not yet up, as everybody near sees it: how it will stand, what it takes and what lies there for it.</summary>
public readonly record struct Marked(int Yard, int LotX, int LotZ, Laid Piece, int Planks, int Blocks)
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

    static (int Planks, int Blocks) Lacking(Yard yard, Lot lot, in Laid piece) { var part = Lots.PartOf(piece.Piece)!; var (p, b) = yard.Brought.GetValueOrDefault((lot.X, lot.Z, piece)); return (part.Planks - p, part.Blocks - b); }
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
        var (planks, blocks) = yard.Brought.GetValueOrDefault(key); Unmark(yard, lot, piece); Realm.LeaveLying(Realm.Settlers[yard.Keeper], new(lot.X + piece.X, -(lot.Z + piece.Z)), planks, blocks); _yards.Version++; return null;
    }

    /// <summary>Lays down for one outline what somebody has with them of what it lacks. Null if they had nothing for it.</summary>
    string? Bring(Guest g, Yard yard, Lot lot, Laid piece)
    {
        var me = g.Deals.Me; var (planks, blocks) = Lacking(yard, lot, piece); planks = Math.Min(planks, me.Has(Stuff.Plank)); blocks = Math.Min(blocks, me.Has(Stuff.Block)); if (planks <= 0 && blocks <= 0) return null;
        if (planks > 0) me.Spend(Stuff.Plank, planks); if (blocks > 0) me.Spend(Stuff.Block, blocks); var had = yard.Brought.GetValueOrDefault((lot.X, lot.Z, piece)); yard.Brought[(lot.X, lot.Z, piece)] = (had.Planks + Math.Max(0, planks), had.Blocks + Math.Max(0, blocks)); _yards.Version++; _marksAt = 0;
        return Finish(yard, lot, piece) ?? Still(yard, lot, piece);
    }
    static string Load(int planks, int blocks) => planks > 0 && blocks > 0 ? $"{Labour.Count(Stuff.Plank, planks)} and {Labour.Count(Stuff.Block, blocks)}" : planks > 0 ? Labour.Count(Stuff.Plank, planks) : Labour.Count(Stuff.Block, blocks);
    static string Still(Yard yard, Lot lot, in Laid piece) { var (planks, blocks) = Lacking(yard, lot, piece); return $"{Lots.PartOf(piece.Piece)!.Label}: {Load(planks, blocks)} still to bring."; }

    /// <summary>Puts a piece up once all it takes lies there, and says what there is to say of it. Null while something is still lacking.</summary>
    string? Finish(Yard yard, Lot lot, Laid piece)
    {
        if (Lacking(yard, lot, piece) is not (<= 0, <= 0) || Coming(yard, lot, piece) > 0) return null; var aim = AimOf(yard, lot, piece); var keeper = Realm.Settlers[yard.Keeper]; var at = new Point(aim.X, -aim.Z);
        if (Homely(piece.Piece) == Own.Hearth) { if (Realm.WhyNoHearth(keeper, at, true) is { } not) return not; Realm.MakeHearth(keeper, at, true); Unmark(yard, lot, piece); _yards.Version++; _marksAt = 0; return "The hearth is laid."; }
        if (_guests.Values.Any(o => Yards.Through(aim, o.At, o.Up))) return "All of it is there. Stand clear, and it goes up.";
        if ((yard.Lots.Refusal(aim) ?? Realm.WhyNotBuild(keeper, at)) is { } why) return why;
        int by = yard.By.GetValueOrDefault((lot.X, lot.Z, piece), yard.Keeper); Unmark(yard, lot, piece);
        if (aim.Lot == null) { var fresh = new Lot { X = lot.X, Z = lot.Z }; yard.Lots.All.Add(fresh); aim = aim with { Lot = fresh }; }
        _marksAt = 0; return PutsUp(yard, aim, by, true) ?? $"{aim.Part.Label} is up.";
    }

    /// <summary>The outlines somebody can lay a load down for where they stand, the nearest first.</summary>
    List<(Yard Yard, Lot Lot, Laid Piece)> MarksBy(Point at)
    {
        var all = new List<(Yard, Lot, Laid, double Off)>(); foreach (var y in _yards.All) foreach (var lot in y.Marks.All) if (Math.Abs(lot.X - at.X) < 16 && Math.Abs(lot.Z + at.Y) < 16) foreach (var p in lot.Pieces) if (Map.Distance(new(lot.X + p.X, -(lot.Z + p.Z)), at) is var off && off < LaysWithin) all.Add((y, lot, p, off));
        return all.OrderBy(m => m.Off).Select(m => (m.Item1, m.Item2, m.Item3)).ToList();
    }
    /// <summary>What there is to do about the outlines here: what F says, and whether they have something with them for one.</summary>
    (string Prompt, bool Has)? MarkHere(Guest g)
    {
        if (_yards.All.All(y => y.Marks.All.Count == 0)) return null; var by = MarksBy(g.At); if (by.Count == 0) return null; var me = g.Deals.Me;
        foreach (var (y, lot, p) in by) { var (planks, blocks) = Lacking(y, lot, p); int a = Math.Min(planks, me.Has(Stuff.Plank)), b = Math.Min(blocks, me.Has(Stuff.Block)); if (a > 0 || b > 0) return ($"F  lay down {Load(a, b)} for the {Lots.PartOf(p.Piece)!.Label.ToLower()}: {Load(planks, blocks)} to bring", true); }
        return ($"F  look at what is marked out: {Still(by[0].Yard, by[0].Lot, by[0].Piece).ToLower().TrimEnd('.')}", false);
    }
    /// <summary>Lays down all they have for the outlines here, the nearest first.</summary>
    string? LayHere(Guest g) { string? said = null; foreach (var (y, lot, p) in MarksBy(g.At)) if (y.Marks.All.Contains(lot) && Bring(g, y, lot, p) is { } s) said = s; return said; }

    Sheet? MarkPage(Guest g)
    {
        var by = MarksBy(g.At); if (by.Count == 0) return null; var (y, lot, piece) = by[0]; var part = Lots.PartOf(piece.Piece)!; var (planks, blocks) = Lacking(y, lot, piece); int coming = Coming(y, lot, piece); var rows = new List<Line>();
        rows.Add(new($"It takes {Load(part.Planks, part.Blocks)}. {(planks > 0 || blocks > 0 ? $"{Load(planks, blocks)} still to bring." : "All of it is seen to.")}{(coming > 0 ? $" {Labour.Count(Stuff.Plank, coming)} on the way here." : "")} Anybody may bring some, a load at a time."));
        if (planks > 0) rows.Add(OfferFor(g, planks) is { } o ? new($"{Realm.Souls[o.Who].Name} would fetch {Labour.Count(Stuff.Plank, o.Planks)} from the {Realm.NameOf(Realm.Families[o.From])} family and carry them here for [color=#e3a857]{o.Price:N0}[/color], timber and all.", new Knob($"mark:send:{o.Who}:{o.Planks}:{o.Price}", "Pay them to", g.Deals.Me.Coins >= o.Price)) : new("Nobody near has planks to sell and time to carry them just now."));
        if (g.Who == y.Keeper || y.By.GetValueOrDefault((lot.X, lot.Z, piece), -1) == g.Who) { var knobs = new List<Knob> { new("mark:rub", "Rub this out", true) }; if (g.Who == y.Keeper) knobs.Add(new("mark:all", "Rub out all of yours here", true)); rows.Add(new("What was brought stays lying here.", knobs.ToArray())); }
        return new(part.Label + ", marked out", $"{g.Deals.Me.Coins:N0} coins on you.", rows.ToArray());
    }
    (int Who, int From, int Planks, long Price)? OfferFor(Guest g, int planks) => _now.Hour is < 6 or > 19 ? null : Realm.LoadOffer(g.Deals.Me, g.At, planks, id => !_porters.ContainsKey(id) && !Loose(id) && _frames.Where(id, _part, _now) != null);
    string? MarkDo(Guest g, string[] w)
    {
        var by = MarksBy(g.At); if (by.Count == 0 || w.Length < 2) return "It is gone."; var (y, lot, piece) = by[0]; int N(int i) => i < w.Length && int.TryParse(w[i], out int n) ? n : -1;
        if (w[1] == "rub") return RubOut(g, y, lot, piece);
        if (w[1] == "all" && g.Who == y.Keeper) { foreach (var l in y.Marks.All.Where(l => Math.Abs(l.X - lot.X) < 20 && Math.Abs(l.Z - lot.Z) < 20).ToList()) foreach (var p in l.Pieces.ToList()) RubOut(g, y, l, p); return null; }
        if (w[1] != "send" || OfferFor(g, Lacking(y, lot, piece).Planks) is not { } o) return "Nobody can just now."; if (o.Who != N(2) || o.Planks != N(3) || o.Price > N(4)) return "That has changed. Look again.";
        if (_frames.Where(o.Who, _part, _now) is not { } stands || !Realm.SendLoad(g.Deals.Me, o)) return "Nobody can just now.";
        var shop = Realm.HomeOf(Realm.Families[o.From]); var way = Realm.Way(stands.At, shop); double empty = TownPlan.Length(way); way.AddRange(Realm.Way(shop, g.At).Skip(1));
        var had = y.Brought.GetValueOrDefault((lot.X, lot.Z, piece)); y.Brought[(lot.X, lot.Z, piece)] = (had.Planks + o.Planks, had.Blocks); _yards.Version++; _marksAt = 0;
        _porters[o.Who] = new() { Yard = y, Lot = lot, Piece = piece, Way = way, Empty = empty, Length = TownPlan.Length(way), Planks = o.Planks, At = stands.At }; return $"{Realm.Souls[o.Who].Name} goes to fetch them.";
    }
    /// <summary>Those who bring loads walk on, and lay down what they have where they were sent. The gate is held.</summary>
    void Porters(double delta)
    {
        foreach (var (id, p) in _porters.ToList())
        {
            p.Gone += UnderLoad * delta; var was = p.At; p.At = TownPlan.Along(p.Way, Math.Min(p.Gone, p.Length)); if (Map.Distance(was, p.At) > 0.01) p.Facing = Math.Atan2(p.At.Y - was.Y, p.At.X - was.X);
            bool dead = !Realm.Souls[id].Alive; if (p.Gone < p.Length && !dead) continue; _porters.Remove(id); _marksAt = 0; if (!dead) Stays(id, p.At, p.Facing); if (p.Yard.Marks.All.Contains(p.Lot)) Finish(p.Yard, p.Lot, p.Piece);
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
            { to.Write(near.Count); foreach (var (y, l, p) in near) { var (planks, blocks) = y.Brought.GetValueOrDefault((l.X, l.Z, p)); Yards.WriteMark(to, new(y.Keeper, l.X, l.Z, p, planks - Coming(y, l, p), blocks)); } }
            var all = bytes.ToArray(); if (g.Marks != null && all.AsSpan().SequenceEqual(g.Marks)) continue; g.Marks = near.Count == 0 ? null : all; Send(g, all);
        }
    }
}
