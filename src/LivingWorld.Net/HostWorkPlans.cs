using LivingWorld.Sim;
namespace LivingWorld.Net;

// A stall or a workshop from the build menu: marked out like any piece that is not all there, raised with what is brought, and only when it is
// all there does it stand as the keeper's Booth or Bench. Leave to build must be in the bag (the paper, see RealmLeave.cs).
public sealed partial class Host
{
    string? WhyNotWork(Settler keeper, string piece, Point at) => Realm.WhyNotBuild(keeper, at, Realm.IsStallPiece(piece)) ?? Realm.WhyNoWorkPlan(keeper, piece, at) ?? (_o.FreeBuilding ? null : Realm.WhyNoPaper(keeper, at));

    string? WorkPlan(Guest g, Yard yard, Aim aim)
    {
        var keeper = Realm.Settlers[yard.Keeper]; var part = aim.Part; var at = new Point(aim.X, -aim.Z); var me = g.Deals.Me;
        if ((yard.Planned.Refusal(aim) ?? Realm.InTheWay(aim) ?? WhyNotWork(keeper, part.Piece, at)) is { } no) return no;
        if (LeaveFor(g, yard, at) is { } unasked) return unasked;
        if (!_o.FreeBuilding && part.Planks > 0 && !me.HasTool(Ware.Hammer)) return "You need a hammer to make one.";
        if (yard.Marks.Count >= MostMarks) return "You have as much marked out as one person can keep in mind.";
        var (lot, piece) = Mark(g, yard, aim);
        if (_o.FreeBuilding) { var done = FinishWork(yard, lot, piece, keeper, at); if (done != null) return done; Unmark(yard, lot, piece); return PutsUp(yard, aim, g.Who, false) ?? $"{part.Label} is up."; }
        return Bring(g, yard, lot, piece) ?? $"Marked out. {Still(yard, lot, piece)} Anybody may bring some.";
    }

    /// <summary>A work piece that is all there: a stall or a workshop stands in its place. Null for one that is no workshop, which goes up like any piece.</summary>
    string? FinishWork(Yard yard, Lot lot, Laid piece, Settler keeper, Point at)
    {
        var aim = AimOf(yard, lot, piece);
        if (_guests.Values.Any(o => Yards.Through(aim, o.At, o.Up))) return "All of it is there. Stand clear, and it goes up.";
        if ((yard.Lots.Refusal(aim) ?? Realm.InTheWay(aim) ?? Realm.WhyNotBuild(keeper, at, Realm.IsStallPiece(piece.Piece)) ?? Realm.WhyNoWorkPlan(keeper, piece.Piece, at)) is { } why) return why; string said;
        if (Realm.IsStallPiece(piece.Piece)) { if (!Realm.StallStands(keeper, at, piece.Turn)) return "No stall could stand there."; said = "The stall stands."; }
        else if (piece.Piece == Realm.NoticeBoard) { if (Realm.AddBoard(keeper, at, piece.Turn) == null) return "No notice board could stand there."; said = "The notice board stands."; }
        else if (piece.Piece == "writing_desk") return null;
        else if (Realm.ShopJob(keeper, piece.Piece) is { } job) { if (Realm.BeginShop(keeper, at, job) == null) return "No workshop could stand there."; said = $"{Lots.PartOf(piece.Piece)!.Label} stands as a workshop."; }
        else return null;
        Unmark(yard, lot, piece); _yards.Version++; _marksAt = 0; TellHomes(); return said;
    }
}
