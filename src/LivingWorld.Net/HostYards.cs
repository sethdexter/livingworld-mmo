using System.IO.Compression;
using System.Text.Json;
using LiteNetLib.Utils;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>What a player's game asks of the builder's hand.</summary>
enum Hand : byte { Put, Take, Undo, May }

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
        if (w.Hand > Hand.May || w.Piece >= Yards.Names.Length || !float.IsFinite(w.X) || !float.IsFinite(w.Z) || Math.Abs(w.X) > 20_000 || Math.Abs(w.Z) > 20_000 || w.Floor > Lots.TopFloor) throw new InvalidDataException("no such piece");
        if (g.Hands < 1 || g.Wishes.Count >= 16) return; g.Hands--; g.Wishes.Enqueue(w);
    }

    /// <summary>What the builders have asked for since the last look. The gate is held.</summary>
    void Build(Guest g)
    {
        while (g.Wishes.TryDequeue(out var w))
        {
            // Whoever is not let build there has the ground looked at for a yard of their own.
            var yard = _yards.Find(w.Yard) is { } y && y.Lets(g.Who) ? y : _yards.Of(g.Who);
            if (w.Hand == Hand.May) { string why = Realm.WhyNotBuild(Realm.Settlers[yard.Keeper], new(w.X, -w.Z)) ?? ""; var to = new NetDataWriter(); to.Put((byte)Tells.Site); to.Put(w.X); to.Put(w.Z); to.Put(why); to.Put((float)Realm.GroundRent(new(w.X, -w.Z))); Send(g, to); continue; }
            if (g.Brawl.Rooted(_time)) continue;
            string? said = w.Hand switch { Hand.Put => PutUp(g, yard, w), Hand.Take => TakeDown(g, yard, w), _ => TakeBack(g) }; if (said != null) g.Deals.Say(said);
        }
    }

    string? PutUp(Guest g, Yard yard, Wish w)
    {
        var part = Lots.PartOf(Yards.Names[w.Piece])!; var aim = yard.Lots.AimAt(part, w.X, w.Z, w.Floor, w.Turns); part = aim.Part; var at = new Point(aim.X, -aim.Z); var me = g.Deals.Me;
        if (Map.Distance(at, g.At) > Yards.Reach + Yards.Slack) return "Too far away. Walk closer.";
        // A chest is the land's own thing and no part of the building: it holds what is put in it, and only on a floor of their own.
        if (part.Piece == ChestPiece) return aim.Floor > 0 ? "A chest stands on the ground floor." : Realm.WhyNoChest(me, at) ?? (Realm.MakeChest(me, at) != null ? "You knock a chest together. J shows what is in it." : "No chest could be made there.");
        if (yard.Lots.Refusal(aim) is { } refusal) return refusal;
        if (Realm.WhyNotBuild(Realm.Settlers[yard.Keeper], at) is { } why) return why;
        if (_guests.Values.Any(o => o != g && Yards.Through(aim, o.At, o.Up))) return "Somebody is standing in the way.";
        if (yard.Lots.Count >= Yards.MostPieces) return "You have as much standing as one person can keep up.";
        if (!_o.FreeBuilding && !me.PutUp(part)) return $"{part.Label} takes {part.Planks} planks and {part.Blocks} blocks, and you carry {me.Has(Stuff.Plank)} and {me.Has(Stuff.Block)}.";
        yard.Lots.Put(aim, !_o.FreeBuilding); var lot = aim.Lot ?? yard.Lots.All[^1]; var piece = lot.Pieces[^1];
        if (g.Who != yard.Keeper) yard.By[(lot.X, lot.Z, piece)] = g.Who; g.Built.Add((yard, lot, piece)); if (g.Built.Count > 200) g.Built.RemoveAt(0);
        // A new wall may be in the way of somebody who lives there. That is the builder's to weigh, so they are told and not stopped.
        string? way = null; if (aim.Floor == 0 && Lots.IsWall(piece.Piece)) { var keeper = Realm.Settlers[yard.Keeper]; var more = Lots.Shut(new[] { lot }).Except(Realm.SteadOf(keeper)?.Shut ?? new()).ToArray(); if (more.Length > 0) way = Realm.WouldBeInTheWay(keeper, more.SelectMany(e => new[] { e.A, e.B }).Distinct().ToArray(), more); }
        Built(yard, lot); return way;
    }

    const string ChestPiece = "chest_ironbound";
    string? TakeDown(Guest g, Yard yard, Wish w)
    {
        // With a chest in hand it is the chest that comes apart, not the floor under it.
        if (Yards.Names[w.Piece] == ChestPiece && Realm.ChestOf(g.Deals.Me, new(w.X, -w.Z)) is { } chest) return Map.Distance(chest.At, g.At) > Yards.Reach + Yards.Slack ? "Too far away. Walk closer." : Realm.BreakUp(g.Deals.Me, chest.At) ? "You take the chest apart and keep the planks." : "The chest must be empty before it comes apart.";
        if (yard.Lots.Near(w.X, w.Z, w.Floor) is not { } found) return null; if (Map.Distance(new(found.Lot.X + found.Piece.X, -(found.Lot.Z + found.Piece.Z)), g.At) > Yards.Reach + Yards.Slack) return "Too far away. Walk closer.";
        if (Held(yard, found.Lot, found.Piece)) return Holds; return Remove(g, yard, found.Lot, found.Piece) ? null : "You did not put that up. Whoever it belongs to can take it down.";
    }
    /// <summary>Takes down what this player put up last and still stands.</summary>
    string? TakeBack(Guest g)
    {
        while (g.Built.Count > 0)
        {
            var (yard, lot, piece) = g.Built[^1]; if (!lot.Pieces.Contains(piece) || !yard.Lets(g.Who)) { g.Built.RemoveAt(g.Built.Count - 1); continue; }
            if (Map.Distance(new(lot.X + piece.X, -(lot.Z + piece.Z)), g.At) > Yards.Reach + Yards.Slack) return "What you put up last is too far away. Walk closer."; if (Held(yard, lot, piece)) return Holds; g.Built.RemoveAt(g.Built.Count - 1); Remove(g, yard, lot, piece); return null;
        }
        return "Nothing of yours is left to take back.";
    }
    const string Holds = "The village holds this until the rent for the ground is paid.";
    /// <summary>With too much rent owed, nothing that stands on the village's ground comes down, on any floor of it.</summary>
    bool Held(Yard yard, Lot lot, in Laid piece) => Realm.GroundHeld(Realm.Settlers[yard.Keeper], new(lot.X + piece.X, -(lot.Z + piece.Z)));
    bool Remove(Guest g, Yard yard, Lot lot, Laid piece)
    {
        var key = (lot.X, lot.Z, piece); if (g.Who != yard.Keeper && yard.By.GetValueOrDefault(key, -1) != g.Who || !yard.Lots.Take(lot, piece)) return false;
        yard.By.Remove(key); if (piece.Paid && Lots.PartOf(piece.Piece) is { } part) g.Deals.Me.TakeDown(part); Built(yard, lot); return true;
    }
    void Built(Yard yard, Lot lot) { _yards.Changed(lot); _yards.Version++; _yardsAt = 0; TellLand(yard); }
    /// <summary>Tells the land which squares somebody has built on, and between which of them there are walls.</summary>
    void TellLand(Yard yard) => Realm.SetBuilt(Realm.Settlers[yard.Keeper], Yards.Ground(yard), Lots.Shut(yard.Lots.All));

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
                if (piece.Paid && Lots.PartOf(piece.Piece) is { } part) { var had = lies.GetValueOrDefault(square); lies[square] = (had.Planks + part.Planks, had.Blocks + part.Blocks); }
            }
            foreach (var ((x, z), (planks, blocks)) in lies) Realm.LeaveLying(keeper, new(x * 2 + 1, -(z * 2 + 1)), planks, blocks);
            foreach (var lot in changed) Built(yard, lot); Realm.ClearedAway(keeper); if (changed.Count == 0) continue;
            foreach (var g in _guests.Values) if (g.Who == yard.Keeper) g.Deals.Say("People have pulled down what you built in their way. The planks and blocks lie where it stood. J tells you who.");
        }
    }

    /// <summary>Tells each player of what stands near them and has changed since they were last told.</summary>
    void ShowBuilt()
    {
        if (_time < _yardsAt) return; _yardsAt = _time + 1; var stands = new HashSet<Lot>();
        foreach (var y in _yards.All) stands.UnionWith(y.Lots.All);
        foreach (var g in _guests.Values)
        {
            List<(Yard? Yard, Lot Lot, int Of, bool May)>? fresh = null;
            foreach (var y in _yards.All)
            {
                bool may = y.Lets(g.Who);
                foreach (var lot in y.Lots.All) if (Map.Distance(new(lot.X, -lot.Z), g.At) < SeesBuilt && (!g.Shows.TryGetValue(lot, out var had) || had != (y.Keeper, lot.Version, may))) { g.Shows[lot] = (y.Keeper, lot.Version, may); (fresh ??= new()).Add((y, lot, y.Keeper, may)); }
            }
            foreach (var (lot, had) in g.Shows) if (!stands.Contains(lot)) (fresh ??= new()).Insert(0, (null, lot, had.Keeper, false)); if (fresh == null) continue;
            foreach (var x in fresh) if (x.Yard == null) g.Shows.Remove(x.Lot);
            var bytes = new MemoryStream(); bytes.WriteByte((byte)Tells.Built);
            using (var zip = new BrotliStream(bytes, CompressionLevel.Fastest, true)) using (var to = new BinaryWriter(new BufferedStream(zip, 1 << 14))) { to.Write(fresh.Count); foreach (var x in fresh) Yards.Write(to, x.Of, x.May, x.Lot, x.Yard == null); }
            Send(g, bytes.ToArray());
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
