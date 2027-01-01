using System.IO.Compression;
using System.Text.Json;
using LiteNetLib.Utils;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>What a player's game asks of the builder's hand.</summary>
enum Hand : byte { Put, Take, Undo, May, Mark }

// What the players build by hand. A game says which piece it would like where; whether it can stand there, whether it is paid for and
// what comes of it is worked out here, by the same rules as when somebody plays alone (Building.cs, RealmBuilt.cs).
public sealed partial class Host
{
    readonly record struct Wish(Hand Hand, int Yard, int Piece, float X, float Z, int Floor, int Turns);
    /// <summary>How far off what is built is told of. A house is seen from farther away than a face.</summary>
    const double SeesBuilt = 700;

    readonly Yards _yards = new(); double _yardsAt; string? _yardsKept; int _keptVersion = -1;

    void HearHand(Guest g, NetDataReader from)
    {
        var w = new Wish((Hand)from.GetByte(), from.GetInt(), from.GetUShort(), from.GetFloat(), from.GetFloat(), from.GetByte(), from.GetByte());
        if (w.Hand > Hand.Mark || w.Hand == Hand.Mark && w.Piece >= HousePlan.All.Count || w.Piece >= Yards.Names.Length || !float.IsFinite(w.X) || !float.IsFinite(w.Z) || Math.Abs(w.X) > 20_000 || Math.Abs(w.Z) > 20_000 || w.Floor > Lots.TopFloor) throw new InvalidDataException("no such piece");
        if (g.Hands < 1 || g.Wishes.Count >= 16) return; g.Hands--; g.Wishes.Enqueue(w);
    }

    /// <summary>What the builders have asked for since the last look. The gate is held.</summary>
    void Build(Guest g)
    {
        while (g.Wishes.TryDequeue(out var w))
        {
            // Whoever is not let build there has the ground looked at for a yard of their own.
            var yard = YardFor(g, w.Yard);
            if (w.Hand == Hand.May) { string why = (Realm.IsWorkPiece(Yards.Names[w.Piece]) ? WhyNotWork(Realm.Settlers[yard.Keeper], Yards.Names[w.Piece], new(w.X, -w.Z)) : Realm.WhyNotBuild(Realm.Settlers[yard.Keeper], new(w.X, -w.Z))) ?? ""; var to = new NetDataWriter(); to.Put((byte)Tells.Site); to.Put(w.X); to.Put(w.Z); to.Put(why); to.Put((float)Realm.GroundRent(new(w.X, -w.Z))); Send(g, to); continue; }
            if (g.Brawl.Rooted(_time)) continue;
            string? said = w.Hand switch { Hand.Put => PutUp(g, yard, w), Hand.Take => TakeDown(g, yard, w), Hand.Mark => MarkOut(g, yard, w), _ => TakeBack(g) }; if (said != null) g.Deals.Say(said);
        }
    }

    Yard YardFor(Guest g, int asked) => _yards.Find(asked) is { } y && y.Lets(g.Who) ? y : _yards.Of(g.Who);
    static Aim Aimed(Yard yard, in Planned p) => yard.Planned.AimAt(Lots.PartOf(p.Piece)!, p.X, p.Z, p.Floor, p.Turns);

    /// <summary>Marks a house out from a plan, if every piece of it could stand there. Nothing is paid for until it goes up.</summary>
    string? MarkOut(Guest g, Yard yard, Wish w)
    {
        var plan = HousePlan.All[w.Piece]; var (x, z) = plan.MiddleAt(w.X, w.Z); if (Map.Distance(new(x, -z), g.At) > Yards.Reach + 6) return "Too far away. Walk closer."; var chalk = new Chalk((byte)(w.Piece + 1), yard.Keeper, x, z, (byte)(w.Turns % 4)); var keeper = Realm.Settlers[yard.Keeper];
        // Where they had one marked out and nothing brought for it yet, this takes its place.
        foreach (var p in g.Deals.Marked.Pieces) if (_yards.Find(g.Deals.Marked.Yard) is { } old && MarkAt(old, Aimed(old, p)) is { } was && !old.Brought.ContainsKey((was.Lot.X, was.Lot.Z, was.Piece))) RubOut(g, old, was.Lot, was.Piece);
        foreach (var p in chalk.Pieces) { var aim = Aimed(yard, p); if ((yard.Lots.Refusal(aim) ?? Realm.InTheWay(aim) ?? Realm.WhyNotBuild(keeper, new(aim.X, -aim.Z))) is { } no) return no; }
        if (LeaveFor(g, yard, new(x, -z)) is { } unasked) return unasked;
        // Every piece of it is marked out for all to see, and anybody may bring to it.
        if (!_o.FreeBuilding && yard.Marks.Count + chalk.Pieces.Count() <= MostMarks) foreach (var p in chalk.Pieces) { var aim = Aimed(yard, p); if (yard.Planned.Refusal(aim) == null) Mark(g, yard, aim); }
        g.Deals.Marked = chalk; return Realm.WouldBeInTheWay(keeper, chalk.Pieces.Where(p => p.Floor == 0 && p.Piece.StartsWith("floor")).Select(p => new Point(p.X, -p.Z)).ToArray());
    }

    /// <summary>What a village has to say to whoever builds on its ground without leave: told once, and then said aloud by somebody who sees it.</summary>
    string? LeaveFor(Guest g, Yard yard, Point at)
    {
        if (_o.FreeBuilding) return null; var keeper = Realm.Settlers[yard.Keeper]; if (Realm.BeginsPlot(keeper, at) is { } told) return told;
        foreach (int i in g.Deals.Saw()) if (Realm.Souls[i] is { Family: >= 0 } p && Realm.Families[p.Family].Place is var home && Realm.PlaceAt(at, 40)?.Id == home && _frames.Where(i, _part, _now) is { } by && Realm.BuildsWithout(keeper, at) is { Leader: >= 0 } s) { Says(i, by.At, $"Nobody gave you leave to build here. {Realm.Souls[s.Leader].Name} will hear of it.", 1); break; }
        return null;
    }

    string? PutUp(Guest g, Yard yard, Wish w)
    {
        var plan = yard.Planned; var part = Lots.PartOf(Yards.Names[w.Piece])!; var aim = plan.AimAt(part, w.X, w.Z, w.Floor, w.Turns); part = aim.Part; var at = new Point(aim.X, -aim.Z); var me = g.Deals.Me;
        if (Map.Distance(at, g.At) > Yards.Reach + Yards.Slack) return "Too far away. Walk closer.";
        if (part.Piece != "cart" && g.Deals.PutUpFor(Yards.Names[w.Piece], new(w.X, -w.Z), w.Floor, w.Turns) is { } forThem) return forThem;
        // A chest, a bed and a hearth are the land's own things and no part of the building: each has its rules, and stands only on a floor of their own.
        // A cart is no part of a building: whoever puts one together has it by the shafts, and it goes with them.
        if (part.Piece == "cart" && me.HasCart) return "You have a cart already. I: your cart.";
        if (part.Piece == "cart" && (_o.FreeBuilding || me.CanPutUp(part))) { if (!_o.FreeBuilding) me.PutUp(part); return Realm.CartBuilt(me) ? $"You have a cart, by the shafts. It holds {Settler.ByHandOnTheCart} kg more. I sets it down." : "You have a cart. I: your cart."; }
        // What is marked out here already is what they mean: they lay down what they have for it.
        var own = Homely(part.Piece); if (MarkAt(yard, aim) is { } there) return Bring(g, yard, there.Lot, there.Piece) ?? Still(yard, there.Lot, there.Piece);
        if (own == Own.None && Realm.IsWorkPiece(part.Piece)) return WorkPlan(g, yard, aim);
        if (own != Own.None)
        {
            if (aim.Floor > 0) return "That stands on the ground floor."; if (own == Own.Tent && plan.Refusal(aim) is { } pitch) return pitch; if (own == Own.Tent || part.Planks + part.Blocks + part.Many == 0 || me.CanPutUp(part) || own == Own.Bed && me.Has(Stuff.Plank) >= part.Planks && me.Has(Ware.Hide) >= part.Many) return g.Deals.Furnish(own, own == Own.Tent ? new(w.X, -w.Z) : at, aim.Turn);
            // Nobody has to have all of it at once. It is marked out on the very spot.
            if ((WhyNot(own, Realm.Settlers[yard.Keeper], at, aim.Turn) ?? plan.Refusal(aim)) is { } no) return no; if (own != Own.Hearth && part.Planks > 0 && !me.HasTool(Ware.Hammer)) return "You need a hammer to make one.";
            var laid = Mark(g, yard, aim); return Bring(g, yard, laid.Lot, laid.Piece) ?? $"Marked out. {Still(yard, laid.Lot, laid.Piece)} Anybody may bring some.";
        }
        if ((plan.Refusal(aim) ?? Realm.InTheWay(aim)) is { } refusal) return refusal;
        if (Realm.WhyNotBuild(Realm.Settlers[yard.Keeper], at) is { } why) return why;
        if (yard.Lots.Count >= Yards.MostPieces) return "You have as much standing as one person can keep up."; if (LeaveFor(g, yard, at) is { } unasked) return unasked;
        if (!_o.FreeBuilding && !me.CanPutUp(part))
        {
            if (yard.Marks.Count >= MostMarks) return "You have as much marked out as one person can keep in mind."; var (on, mark) = Mark(g, yard, aim); return Bring(g, yard, on, mark) ?? $"Marked out. {Still(yard, on, mark)} Anybody may bring some.";
        }
        if (_guests.Values.Any(o => o != g && Yards.Through(aim, o.At, o.Up))) return "Somebody is standing in the way.";
        if (!_o.FreeBuilding) me.PutUp(part); return PutsUp(yard, aim, g.Who, !_o.FreeBuilding);
    }
    /// <summary>A piece that is paid for goes up. Says who will find it in their way, if anybody will.</summary>
    string? PutsUp(Yard yard, Aim aim, int by, bool paid)
    {
        yard.Lots.Put(aim, paid); var lot = yard.Lots.All.First(l => l.Pieces.Count > 0 && l.Pieces[^1] is var p && p.Piece == aim.Part.Piece && l.X + p.X == aim.X && l.Z + p.Z == aim.Z && p.Y == aim.Y); var piece = lot.Pieces[^1];
        if (by != yard.Keeper) yard.By[(lot.X, lot.Z, piece)] = by; foreach (var g in _guests.Values) if (g.Who == by) { g.Built.Add((yard, lot, piece)); if (g.Built.Count > 200) g.Built.RemoveAt(0); }
        // A new wall may be in the way of somebody who lives there. That is the builder's to weigh, so they are told and not stopped.
        string? way = null; if (aim.Floor == 0 && (Lots.IsWall(piece.Piece) || Yards.IsDoor(piece)))
        {
            var keeper = Realm.Settlers[yard.Keeper]; var had = Realm.SteadOf(keeper); var one = new[] { lot }; var walls = Lots.Shut(one).Except(had?.Shut ?? new()).ToArray(); var doors = Realm.DoorsIn(one).Except(had?.Doors.Select(d => (d.A, d.B)) ?? Array.Empty<(Point, Point)>()).ToArray();
            if (walls.Length + doors.Length > 0) way = Realm.WouldBeInTheWay(keeper, walls.Concat(doors).SelectMany(e => new[] { e.A, e.B }).Distinct().ToArray(), walls, doors);
        }
        Built(yard, lot); return way;
    }

    static Own Homely(string piece) => (Own)Math.Max(0, Array.IndexOf(Thing.Kit, piece));
    string? TakeDown(Guest g, Yard yard, Wish w)
    {
        // With a chest, a bed or a hearth in hand it is that which comes apart, not the floor under it.
        if (Homely(Yards.Names[w.Piece]) is not Own.None and var own && g.Deals.Unfurnish(own, new(w.X, -w.Z), g.At) is { } came) return came;
        double Off((Lot Lot, Laid Piece) x) => Map.Distance(new(x.Lot.X + x.Piece.X, x.Lot.Z + x.Piece.Z), new(w.X, w.Z));
        if (yard.Marks.Near(w.X, w.Z, w.Floor) is { } mark && (yard.Lots.Near(w.X, w.Z, w.Floor) is not { } up || Off(mark) <= Off(up))) return Map.Distance(new(mark.Lot.X + mark.Piece.X, -(mark.Lot.Z + mark.Piece.Z)), g.At) > Yards.Reach + Yards.Slack ? "Too far away. Walk closer." : RubOut(g, yard, mark.Lot, mark.Piece);
        if (yard.Lots.Near(w.X, w.Z, w.Floor) is not { } found) return null; if (Map.Distance(new(found.Lot.X + found.Piece.X, -(found.Lot.Z + found.Piece.Z)), g.At) > Yards.Reach + Yards.Slack) return "Too far away. Walk closer.";
        if (Held(yard, found.Lot, found.Piece)) return Holds; return Remove(g, yard, found.Lot, found.Piece) ? null : "You did not put that up. Whoever it belongs to can take it down.";
    }
    /// <summary>Takes down what this player put up last and still stands.</summary>
    string? TakeBack(Guest g)
    {
        while (g.Built.Count > 0)
        {
            var (yard, lot, piece) = g.Built[^1]; if (!lot.Pieces.Contains(piece) || !yard.Lets(g.Who)) { g.Built.RemoveAt(g.Built.Count - 1); continue; }
            if (Map.Distance(new(lot.X + piece.X, -(lot.Z + piece.Z)), g.At) > Yards.Reach + Yards.Slack) return "What you put up last is too far away. Walk closer."; if (yard.Marks.All.Contains(lot)) { g.Built.RemoveAt(g.Built.Count - 1); return RubOut(g, yard, lot, piece); } if (Held(yard, lot, piece)) return Holds; g.Built.RemoveAt(g.Built.Count - 1); Remove(g, yard, lot, piece); return null;
        }
        return "Nothing of yours is left to take back.";
    }
    const string Holds = "The village holds this until the rent for the ground is paid.";
    /// <summary>With too much rent owed, nothing that stands on the village's ground comes down, on any floor of it.</summary>
    bool Held(Yard yard, Lot lot, in Laid piece) => Realm.GroundHeld(Realm.Settlers[yard.Keeper], new(lot.X + piece.X, -(lot.Z + piece.Z)));
    bool Remove(Guest g, Yard yard, Lot lot, Laid piece)
    {
        var key = (lot.X, lot.Z, piece); if (g.Who != yard.Keeper && yard.By.GetValueOrDefault(key, -1) != g.Who || !yard.Lots.Take(lot, piece)) return false;
        yard.By.Remove(key); if (piece.Paid && Lots.PartOf(piece.Piece) is { } part)
        {
            // What they cannot carry lies where it stood.
            var me = g.Deals.Me; int planks = part.Planks > 0 ? me.Take(Stuff.Plank, part.Planks) : 0, blocks = part.Blocks > 0 ? me.Take(Stuff.Block, part.Blocks) : 0; int many = part.Many > 0 ? me.Take(part.Of, part.Many) : 0; Realm.LeaveLying(me, new(lot.X + piece.X, -(lot.Z + piece.Z)), part.Planks - planks, part.Blocks - blocks, part.Many - many, part.Of);
        }
        Built(yard, lot); return true;
    }
    void Built(Yard yard, Lot lot) { _yards.Changed(lot); _yards.Version++; _yardsAt = 0; TellLand(yard); }
    /// <summary>Tells the land which squares somebody has built on, and between which of them there are walls and doors, what has a roof over it, and how much timber weathers in it. What cost nothing does not weather.</summary>
    void TellLand(Yard yard) => Realm.SetBuilt(Realm.Settlers[yard.Keeper], Yards.Ground(yard), Lots.Shut(yard.Lots.All), Realm.DoorsIn(yard.Lots.All), Realm.RoofsIn(yard.Lots.All), _o.FreeBuilding ? 0 : Realm.TimberIn(yard.Lots.All), yard.Lots);

    // ---- shut in ----

    /// <summary>Whoever can walk this far is not shut in, and how finely the ground is gone over to find out. And for how many seconds the answer holds.</summary>
    const double Roams = 30, Paces = 0.25, HalfBody = 0.25, Lasts = 2;
    /// <summary>Whether somebody can walk from a spot out into the land. Goes over the ground from there, the farthest first, and notes where it has been.</summary>
    bool Roam(Guest g, Point from, HashSet<(int, int)> been)
    {
        var next = new PriorityQueue<(int X, int Y), double>(); if (!been.Add((0, 0))) return false; next.Enqueue((0, 0), 0); Point On((int X, int Y) c) => new(from.X + c.X * Paces, from.Y + c.Y * Paces);
        while (next.TryDequeue(out var c, out double near))
        {
            if (-near > Roams) return true; var here = On(c);
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var to = (c.X + dx, c.Y + dy); var there = On(to); if (been.Contains(to) || Protocol.Deep(Realm.Land, _now, there) || _houses.Between(here, there, 0, false) || Walled(here, there) || Walled(Beside(here, dy, dx), Beside(there, dy, dx)) || Walled(Beside(here, -dy, -dx), Beside(there, -dy, -dx))) continue;
                been.Add(to); next.Enqueue(to, -Map.Distance(from, there));
            }
        }
        return false;
        // A body does not go through where only a line would, at the corner of two walls. The doors of villagers' houses are narrower, and open to whoever is within. A shut door that would open to them is a way out.
        static Point Beside(Point p, int x, int y) => new(p.X + x * HalfBody, p.Y + y * HalfBody); bool Walled(Point a, Point b) => _yards.Between(a, b, 0, false, g.Who, LockedTo);
    }
    /// <summary>
    /// Where somebody comes down who climbs out of a place with no way out on foot, or null if they are not shut in, or have no hand free for
    /// it. It is always out in the open, never in somebody's house: this gets people out and not in.
    /// </summary>
    Point? WayOut(Guest g)
    {
        if (g.Brawl.Rooted(_time) || g.Brawl.HitBy != null && _time - g.Brawl.HitByAt < Duel.Fresh) return null; _houses.Take(_now.Homes); var been = new HashSet<(int, int)>(); if (Roam(g, g.At, been)) return null;
        int far = (int)(Roams / Paces);
        foreach (var (x, y) in Enumerable.Range(-far, 2 * far + 1).SelectMany(x => Enumerable.Range(-far, 2 * far + 1).Select(y => (x, y))).OrderBy(c => c.x * c.x + c.y * c.y))
        {
            var p = new Point(g.At.X + x * Paces, g.At.Y + y * Paces); if (been.Contains((x, y)) || Realm.Land.Wet(p) || Solid(p) || Realm.BuiltBy(p) != null) continue;
            // Another closed room is no way out either. All of it is passed over from then on.
            var room = new HashSet<(int, int)>(); if (Roam(g, p, room)) return p; foreach (var (dx, dy) in room) been.Add((x + dx, y + dy));
        }
        return null;
    }
    bool ShutIn(Guest g) { if (_time >= g.ShutInAt + Lasts) { g.ShutInAt = _time; g.ShutIn = WayOut(g) != null; } return g.ShutIn; }
    /// <summary>Over the wall.</summary>
    bool ClimbOut(Guest g) { if (WayOut(g) is not { } to) return false; g.ShutInAt = -9; if (g.Deals.Me.Riding) Realm.Mount(g.Deals.Me, false); Move(g, to); return true; }

    // ---- doors ----

    /// <summary>The door the land knows at that very spot.</summary>
    (Door Door, Settler Keeper)? DoorAt(BuiltWall w) => w.Door is { } at && Realm.DoorAt(at) is { } x && Map.Distance(x.Door.Middle, at) < 0.1 ? x : null;
    /// <summary>Whether a door opens to somebody from outside: to those who may build there, and to whom the land says, its keeper, a guest who has paid, or anybody while the house serves.</summary>
    bool Lets((Door Door, Settler Keeper) x, int who) => _yards.Find(Realm.Settlers.ToList().IndexOf(x.Keeper)) is { } yard && yard.Lets(who) || Realm.OpensTo(x.Door, Realm.Settlers[who]);
    /// <summary>Whether a door is shut, to whoever it is: it has to be opened first.</summary>
    bool Bars(BuiltWall w, Point from, int who) { lock (_gate) return DoorAt(w) is { Door: { Broken: false, Open: false } }; }
    /// <summary>Whether a door cannot be opened by somebody who comes from a spot. From within it opens to anybody, so that nobody is locked in.</summary>
    bool LockedTo(BuiltWall w, Point from, int who) => DoorAt(w) is { Door: { Locked: true, Broken: false, Open: false } } x && (who < 0 || !Lets(x, who) && (w.Beside || !Within(w, x, from)));
    /// <summary>Whether a player can open a door where they stand.</summary>
    bool OpensNow(Guest g, Door d) { foreach (var y in _yards.All) foreach (var lot in y.Lots.All) foreach (var (_, w) in _yards.DoorsOf(lot)) if (w.Door is { } at && Map.Distance(at, d.Middle) < 0.1) return !LockedTo(w, g.At, g.Who); return !d.Locked; }
    /// <summary>Whether a spot is on the inner side of a door that leads out of a room.</summary>
    bool Within(BuiltWall w, (Door Door, Settler Keeper) x, Point from)
    {
        var (inner, outer) = w.Side(from) * w.Side(x.Door.A) > 0 ? (x.Door.A, x.Door.B) : (x.Door.B, x.Door.A); return Realm.DoorsRound(x.Keeper, inner).Contains(x.Door) && Realm.DoorsRound(x.Keeper, outer).Count == 0;
    }
    /// <summary>How a door is to a player where they stand, for their game to show and to stop them at.</summary>
    /// <summary>With the lock that hangs on it, if one does.</summary>
    DoorIs Shown(BuiltWall w, Guest g) => Seems(w, g) | (DoorAt(w) is { Door: { Locked: true, Broken: false } } ? DoorIs.HasLock : 0);
    DoorIs Seems(BuiltWall w, Guest g)
    {
        if (DoorAt(w) is not { } x) return DoorIs.Opens; if (x.Door.Broken) return DoorIs.Broken; if (x.Door.Open) return DoorIs.Open; if (!x.Door.Locked) return DoorIs.Opens;
        double far = Map.Distance(x.Door.Middle, g.At); if (far > 60) return DoorIs.Barred; if (Lets(x, g.Who)) return DoorIs.Opens; return far < 30 && (far < 1.2 || Realm.DoorsRound(x.Keeper, g.At).Contains(x.Door)) && Within(w, x, g.At) ? DoorIs.Opens : DoorIs.Barred;
    }
    /// <summary>All the doors of a house as they are to a player, in one number. Nought if every one of them is shut and opens.</summary>
    int Doors(Lot lot, Guest g) { int all = 0; foreach (var (_, w) in _yards.DoorsOf(lot)) all = unchecked(all * 8 + (int)Shown(w, g)); return all; }

    /// <summary>What people have pulled down because it stood in their way comes off, on every floor. The planks and blocks lie where it stood, and are still the builder's. The gate is held.</summary>
    void PulledApart()
    {
        foreach (var yard in _yards.All.ToList())
        {
            var keeper = Realm.Settlers[yard.Keeper]; if (Realm.PulledDown(keeper) is not { Count: > 0 } squares) continue;
            var down = squares.Select(p => ((int)Math.Floor(p.X / 2), (int)Math.Floor(-p.Y / 2))).ToHashSet(); var lies = new Dictionary<(int, int), (int Planks, int Blocks)>(); var changed = new List<Lot>();
            foreach (var lot in yard.Lots.All.ToList()) foreach (var piece in lot.Pieces.ToList())
            {
                var square = ((int)MathF.Floor((lot.X + piece.X) / 2), (int)MathF.Floor((lot.Z + piece.Z) / 2)); if (!down.Contains(square) || !yard.Lots.Take(lot, piece)) continue; yard.By.Remove((lot.X, lot.Z, piece)); if (!changed.Contains(lot)) changed.Add(lot);
                if (piece.Paid && Lots.PartOf(piece.Piece) is { } part) { var had = lies.GetValueOrDefault(square); lies[square] = (had.Planks + part.Planks, had.Blocks + part.Blocks); if (part.Many > 0) Realm.LeaveLying(keeper, new(lot.X + piece.X, -(lot.Z + piece.Z)), 0, 0, part.Many, part.Of); }
            }
            foreach (var ((x, z), (planks, blocks)) in lies) Realm.LeaveLying(keeper, new(x * 2 + 1, -(z * 2 + 1)), planks, blocks);
            foreach (var lot in changed) Built(yard, lot); bool fell = Realm.FellIn(keeper); int broke = keeper.BrokeOn == Realm.Day ? keeper.BrokeWithHome : 0; Realm.ClearedAway(keeper); broke = keeper.BrokeOn == Realm.Day ? keeper.BrokeWithHome - broke : 0; if (changed.Count == 0) continue;
            foreach (var g in _guests.Values) if (g.Who == yard.Keeper) g.Deals.Say((fell ? "What you built has fallen in. Nobody had set a plank in it for years. What is still sound of it lies where it stood." : "People have pulled down what you built in their way. The planks and blocks lie where it stood. J tells you who.") + (broke > 0 ? $" {(broke == 1 ? "One thing" : $"{broke} things")} that stood inside came apart with it, and what is left of {(broke == 1 ? "it" : "them")} lies there too." : ""));
        }
    }

    /// <summary>Tells each player of what stands near them and has changed since they were last told.</summary>
    void ShowBuilt()
    {
        if (_time < _yardsAt || !Monitor.TryEnter(_gate)) return;
        try
        {
            _yardsAt = _time + 1; ShowDoors(); var stands = new HashSet<Lot>();
            foreach (var y in _yards.All) stands.UnionWith(y.Lots.All);
            foreach (var g in _guests.Values)
            {
                List<(Yard? Yard, Lot Lot, int Of, bool May)>? fresh = null;
                foreach (var y in _yards.All)
                {
                    bool may = y.Lets(g.Who), doors = Realm.SteadOf(Realm.Settlers[y.Keeper])?.Doors.Exists(d => d.Locked || d.Broken || d.Open) == true;
                    foreach (var lot in y.Lots.All)
                    {
                        if (Map.Distance(new(lot.X, -lot.Z), g.At) >= SeesBuilt) continue; var now = (y.Keeper, lot.Version, may, doors ? Doors(lot, g) : 0); if (g.Shows.TryGetValue(lot, out var had) && had == now) continue;
                        g.Shows[lot] = now; (fresh ??= new()).Add((y, lot, y.Keeper, may));
                    }
                }
                foreach (var (lot, had) in g.Shows) if (!stands.Contains(lot)) (fresh ??= new()).Insert(0, (null, lot, had.Keeper, false)); if (fresh == null) continue;
                foreach (var x in fresh) if (x.Yard == null) g.Shows.Remove(x.Lot);
                var bytes = new MemoryStream(); bytes.WriteByte((byte)Tells.Built);
                using (var zip = new BrotliStream(bytes, CompressionLevel.Fastest, true)) using (var to = new BinaryWriter(new BufferedStream(zip, 1 << 14))) { to.Write(fresh.Count); foreach (var x in fresh) Yards.Write(to, x.Of, x.May, x.Lot, x.Yard == null, p => _yards.DoorsOf(x.Lot).FirstOrDefault(d => d.Piece == p).Wall is { } w ? Shown(w, g) : DoorIs.Opens); }
                Send(g, bytes.ToArray());
            }
        }
        finally { Monitor.Exit(_gate); }
    }

    /// <summary>How far off a door of the land's is told of, and whether it was a barring hour when last looked at.</summary>
    const double SeesDoors = 150; bool _night;
    /// <summary>Tells each player which doors of homes, inns and the like stand open about them. At ten a household shuts its own, unless a player stands in it.</summary>
    void ShowDoors()
    {
        bool night = Dealings.BarredHours(_now.Hour); if (night != _night) { _night = night; if (night) _houses.Open.RemoveWhere(k => k >= 0 && k < Realm.Houses.Count && Realm.Houses[k].Household >= 0 && !_guests.Values.Any(g => _houses.DoorBy(g.At, _now, Dealings.InTheWay)?.Key == k)); }
        foreach (var g in _guests.Values)
        {
            var now = _houses.Open.Where(k => _houses.PlaceOf(k, _now) is { } at && Map.Distance(at, g.At) < SeesDoors).OrderBy(k => k).Take(1000).ToArray(); if (now.AsSpan().SequenceEqual(g.DoorsTold)) continue;
            g.DoorsTold = now; var to = new NetDataWriter(); to.Put((byte)Tells.Doors); foreach (int k in now) to.Put(k); Send(g, to);
        }
    }

    string Deeds() { if (_keptVersion != _yards.Version || _yardsKept == null) { _yardsKept = _yards.Save(); _keptVersion = _yards.Version; } return _yardsKept; }
    void RememberBuilt()
    {
        string file = _o.File + ".built"; if (_o.File == null || !File.Exists(file)) return;
        try { _yards.Load(File.ReadAllText(file), Realm.Settlers.Count); }
        catch (Exception e) when (e is JsonException or NullReferenceException) { File.Copy(file, file + ".unreadable", true); _log($"What was built could not be read. The file is kept as {file}.unreadable."); return; }
        foreach (var y in _yards.All) TellLand(y);
    }
}
