using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

/// <summary>
/// Everything put up by hand: walls, floors, stairs, roofs and furniture, piece by piece on the grid. It is drawn
/// with the same kit pieces and the same crooked bend as the town's houses, it is solid in the same way, and it is
/// still there the next time the game is opened. The rules of what goes where are in the simulation library.
/// </summary>
public partial class Built : Node3D
{
    /// <summary>How far from their own feet someone can put a piece up or take one down, in metres.</summary>
    public const float ArmsReach = 14;
    /// <summary>
    /// Nothing is built this near the middle of a plot the town has a house on, or will build on soon. The town
    /// fills its plots in order, and this many beyond the last house are kept free for it.
    /// </summary>
    const float PlotClearance = 7.5f;
    /// <summary>
    /// A lot bends as a building this wide would, however much of it is built, so pieces do not shift as it grows.
    /// It is told it has eight storeys, which keeps the sag of a ridge away from anything a builder can reach.
    /// </summary>
    const float BendHalfWidth = 10, BendSize = BendHalfWidth + 32 * 8, BendEaves = 8 * Kit.Storey;
    /// <summary>The windows of hand-built houses light up with the town's: when this share of homes has a light on.</summary>
    const float LightsAt = 0.45f;
    /// <summary>The file what is built is kept in.</summary>
    public string SavedIn = "user://built.json";
    string SetAsideIn => SavedIn.Replace(".json", ".unreadable.json");
    /// <summary>False in the wider land, where the first town's own grounds are not.</summary>
    public bool Town = true;
    /// <summary>Asks the land whether a spot is free to build on: a sentence saying why not, or null. Asked once for each spot the hand moves to.</summary>
    public Func<Point, string?>? Ground;
    /// <summary>Online: how a door in what has been built is to whoever plays. Null where every door opens.</summary>
    public Func<Lot, Laid, LivingWorld.Net.DoorIs>? DoorIs;
    (int X, int Z) _askedAt = (int.MinValue, 0); string? _askedSaid;
    /// <summary>Forgets everything built, without touching its file: for when another land is opened.</summary>
    public void Clear() { Lots = new Lots(); _drawn = -1; }
    /// <summary>Draws what is built afresh: for when something about it changed that its pieces do not say, such as a door broken in.</summary>
    public void Redraw() => _drawn = -1;
    /// <summary>For a guest of a server: what stands in the yard in hand, and all that stands in others'. A house that has only changed keeps the height it was drawn at.</summary>
    public void Bring(IEnumerable<Lot> mine, IEnumerable<Lot> others)
    {
        Lots.All.Clear(); Lots.All.AddRange(mine); Common.All.Clear(); Common.All.AddRange(others); _drawn = -1;
        var now = Lots.All.Concat(Common.All).ToHashSet(); var old = _shown.Keys.Where(l => !now.Contains(l)).ToList();
        foreach (var lot in now) if (!_shown.ContainsKey(lot) && old.Find(l => l.X == lot.X && l.Z == lot.Z) is { } was) { old.Remove(was); _shown.Remove(was, out var shown); shown!.SolidVersion = -1; _shown[lot] = shown; }
    }
    /// <summary>The ground has something new to say of the spot in hand, so it is asked again.</summary>
    public void AskAgain() => _askedAt = (int.MinValue, 0);
    /// <summary>The spot on the floor in hand that the builder points at.</summary>
    public Vector3? Pointed => _pointed;
    static readonly Color Fits = new(0.95f, 0.86f, 0.62f, 0.3f), Refused = new(0.95f, 0.22f, 0.14f, 0.5f);

    public Lots Lots { get; private set; } = new();
    /// <summary>
    /// What stands for everyone's use and belongs to nobody: the work yards by the woods and the quarry. Drawn and
    /// solid like anything built by hand, but never saved and never taken down.
    /// </summary>
    public Lots Common { get; } = new();
    /// <summary>The pieces a builder can choose: those of the simulation's list that the art kit has.</summary>
    public readonly List<BuildPart> Parts = new();

    Kit _kit = null!;
    Houses _houses = null!;
    KitBatch[] _batches = Array.Empty<KitBatch>();
    int _doorLeaf = -1, _barnLeaf = -1;

    /// <summary>What is kept for each lot between frames: its walls to bump into, and how high it is drawn just now.</summary>
    sealed class Shown
    {
        public Node3D? Body;
        public int SolidVersion = -1;
        public float Cut = Kit.AllBuilt, CutGoal = Kit.AllBuilt;
        /// <summary>The doors at ground level, and how far each stands open just now, from 0 to 1.</summary>
        public readonly List<Laid> Doors = new(); public readonly Dictionary<Laid, float> Swung = new();
    }
    readonly Dictionary<Lot, Shown> _shown = new();
    readonly List<Lot> _gone = new();
    int _drawn = -1, _drawnCommon = -1;

    MultiMesh _ghost = null!;
    MultiMeshInstance3D _ghostAt = null!;
    readonly float[] _ghostBuffer = new float[20];
    int _ghostPiece = -1;

    // ---- the builder's hand ----

    /// <summary>The piece in the builder's hand.</summary>
    public BuildPart? Part;
    /// <summary>The floor being built on, from 0 for the ground.</summary>
    public int Floor;
    /// <summary>How many times the piece in hand has been turned.</summary>
    public int Turns;
    /// <summary>True while the builder is choosing where a piece goes.</summary>
    public bool Building;
    /// <summary>Where the piece in hand would go, and why it cannot, if it cannot.</summary>
    public Aim? Aimed { get; private set; }
    public string? Problem { get; private set; }
    /// <summary>The spot on the floor in hand that the builder points at, or null while they point at the sky.</summary>
    Vector3? _pointed;
    /// <summary>
    /// A lot's pieces are drawn from its middle and moved to their places on the graphics card, so the batches are
    /// told how far from that middle a piece may be: a lot's reach sideways and five storeys and a roof upward.
    /// </summary>
    const float DrawnWithin = Lot.Reach + 26;

    public override void _Ready()
    {
        _houses = GetParent().GetNode<Houses>("Houses");
        _kit = _houses.Kit;
        foreach (var part in Lots.Parts) if (_kit.Has(part.Piece)) Parts.Add(part);
        if (Parts.Count > 0) Part = Parts[0];
        _batches = new KitBatch[_kit.Pieces.Count];
        if (_kit.Has("door_plank")) _doorLeaf = _kit.PieceId("door_plank");
        if (_kit.Has("door_barn")) _barnLeaf = _kit.PieceId("door_barn");

        _ghost = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, InstanceCount = 1, VisibleInstanceCount = 0 };
        _ghostAt = new MultiMeshInstance3D { Multimesh = _ghost, MaterialOverride = _kit.Ghost, ExtraCullMargin = DrawnWithin + Rise.Most, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_ghostAt);
    }

    static Transform3D Stand(int x, int z) => new(Basis.Identity, new Vector3(x, Houses.Footing, z));
    static Wonk Bend(int seed) => new(seed, BendHalfWidth, BendEaves);

    /// <summary>The height of a floor above the ground, where pieces on it stand.</summary>
    public static float HeightOf(int floor) => Houses.Footing + floor * Kit.Storey;

    /// <summary>
    /// Points the builder's hand along a line from the eye, such as the one under the mouse, and works out where
    /// the piece in hand would go. Call every frame while building.
    /// </summary>
    public void Point(Vector3 from, Vector3 way, Vector3 feet)
    {
        // The line must come down onto the floor in hand, in front of the eye: not level, and not from below it.
        if (Part is not { } part || Rise.Hit(from, way, HeightOf(Floor)) is not { } spot) { Aimed = null; Problem = null; _pointed = null; return; }
        _pointed = spot;
        var aim = Planned.AimAt(part, spot.X, spot.Z, Floor, Turns);
        Aimed = aim; OnMark = MarkAt(aim);
        Problem = Why(aim, feet);
    }

    /// <summary>Why a piece cannot go where it is aimed, or null if it can.</summary>
    /// <param name="feet">Where the builder stands, or null for a check that leaves the builder out of it.</param>
    string? Why(in Aim aim, Vector3? feet)
    {
        if (((MarkAt(aim) == null ? Planned : Lots).Refusal(aim) ?? Common.Refusal(aim)) is { } refusal) return refusal;
        if (Town && TownPlan.LandmarkAt(new Point(aim.X, -aim.Z), 1.5) is { } mark) return $"That is the town's ground, by the {mark.Plan.Replace('_', ' ')}.";
        if (Ground != null)
        {
            var cell = ((int)MathF.Floor(aim.X), (int)MathF.Floor(aim.Z));
            if (cell != _askedAt) { _askedAt = cell; _askedSaid = Ground(new Point(aim.X, -aim.Z)); }
            if (_askedSaid != null) return _askedSaid;
        }
        if (_houses.OnPlot(new Point(aim.X, -aim.Z), PlotClearance)) return "The town has that ground: somebody's house stands there.";
        if (feet is not { } at) return null;
        float dx = aim.X - at.X, dz = aim.Z - at.Z;
        if (dx * dx + dz * dz > ArmsReach * ArmsReach) return "Too far away. Walk closer.";
        // A wall put up through the builder would leave them stuck in it.
        var piece = _kit.Pieces[_kit.PieceId(aim.Part.Piece)];
        if (piece.Solid && !piece.Steps)
        {
            var local = new Basis(Vector3.Up, Mathf.DegToRad(aim.Turn)).Inverse() * new Vector3(-dx, 0, -dz);
            float bottom = Houses.Footing + aim.Y + piece.Box.Position.Y, top = Houses.Footing + aim.Y + piece.Box.End.Y;
            const float Room = 0.5f;
            if (local.X > piece.Box.Position.X - Room && local.X < piece.Box.End.X + Room && local.Z > piece.Box.Position.Z - Room && local.Z < piece.Box.End.Z + Room
                && top > at.Y + 0.3f && bottom < at.Y + 1.4f) return "You are standing in the way.";
        }
        return null;
    }

    /// <summary>Puts the piece in hand up where it is aimed. False, with <see cref="Problem"/> saying why, if it cannot go there.</summary>
    public bool Put(bool paid = false)
    {
        if (Aimed is not { } aim || Problem != null) return false;
        if (!Lots.Put(aim, paid)) return false;
        Problem = "Something stands there already.";       // until the hand moves on
        return true;
    }

    /// <summary>Puts a piece up at a spot without anyone standing by: for the self-test and the screenshots.</summary>
    public bool PutAt(string piece, float x, float z, int floor = 0, int turns = 0)
    {
        if (Lots.PartOf(piece) is not { } part || !_kit.Has(piece)) return false;
        var aim = Lots.AimAt(part, x, z, floor, turns);
        return Why(aim, null) == null && Lots.Put(aim);
    }

    /// <summary>Takes down the piece nearest to where the hand points, on the floor being built on. Returns what it was, or null if nothing came down.</summary>
    public (BuildPart Part, bool Paid)? TakeDown(Vector3 feet)
    {
        if (_pointed is not { } spot || Lots.Near(spot.X, spot.Z, Floor) is not { } found) return null;
        float dx = found.Lot.X + found.Piece.X - feet.X, dz = found.Lot.Z + found.Piece.Z - feet.Z;
        if (dx * dx + dz * dz > ArmsReach * ArmsReach) return null;
        return Lots.Take(found.Lot, found.Piece) && Lots.PartOf(found.Piece.Piece) is { } part ? (part, found.Piece.Paid) : null;
    }

    /// <summary>Takes back the piece put up last. Returns what it was, or null if nothing of the builder's is left standing.</summary>
    public (BuildPart Part, bool Paid)? Undo() => Lots.Undo(out var piece) && Lots.PartOf(piece.Piece) is { } part ? (part, piece.Paid) : null;

    /// <summary>Stands a piece on common ground, for everyone's use.</summary>
    public bool PutCommon(string piece, float x, float z, int turns = 0)
    {
        if (Lots.PartOf(piece) is not { } part || !_kit.Has(piece)) return false;
        return Common.Put(Common.AimAt(part, x, z, 0, turns));
    }

    /// <summary>The nearest piece of one of the given kinds within reach of someone, their own or common: a sawhorse to saw at, say. Null if none.</summary>
    public Vector3? Station(Vector3 feet, float within, params string[] kinds)
    {
        Vector3? best = null;
        float nearest = within * within;
        foreach (var lots in new[] { Lots, Common })
            foreach (var lot in lots.All)
            {
                if (Mathf.Abs(feet.X - lot.X) > Lot.Reach + within || Mathf.Abs(feet.Z - lot.Z) > Lot.Reach + within) continue;
                foreach (var p in lot.Pieces)
                {
                    if (Array.IndexOf(kinds, p.Piece) < 0 || Mathf.Abs(Houses.Footing + p.Y - feet.Y) > 1.2f) continue;
                    float dx = lot.X + p.X - feet.X, dz = lot.Z + p.Z - feet.Z, far = dx * dx + dz * dz;
                    if (far < nearest) { nearest = far; best = new Vector3(lot.X + p.X, Houses.Footing + p.Y, lot.Z + p.Z); }
                }
            }
        return best;
    }

    // ---- keeping ----

    /// <summary>
    /// Reads back what was built on earlier visits. A file that cannot be read is set aside under another name, so
    /// that the next piece put up does not write over it, and nothing is loaded.
    /// </summary>
    public void Load()
    {
        if (!FileAccess.FileExists(SavedIn)) return;
        try { Lots = Lots.Load(FileAccess.GetFileAsString(SavedIn)); }
        catch (Exception e)
        {
            var kept = DirAccess.CopyAbsolute(SavedIn, SetAsideIn);
            GD.PrintErr($"What was built before could not be read back ({e.Message}). The file is {(kept == Error.Ok ? "kept as " + SetAsideIn : "still " + SavedIn)}.");
        }
        _drawn = -1;
    }

    public void Save()
    {
        if (!WriteWhole(SavedIn, Lots.Save())) GD.PrintErr("What was built could not be saved.");
    }

    /// <summary>
    /// Writes a file so that a failure half way leaves the old one as it was: the words go into a new file beside
    /// it, which takes the old one's place only once it is whole.
    /// </summary>
    public static bool WriteWhole(string path, string words)
    {
        string fresh = path + ".new";
        using (var file = FileAccess.Open(fresh, FileAccess.ModeFlags.Write))
        {
            if (file == null) return false;
            file.StoreString(words);
            if (file.GetError() != Error.Ok) return false;
        }
        return DirAccess.RenameAbsolute(fresh, path) == Error.Ok;
    }

    // ---- drawing and touching ----

    public int SolidCount { get; private set; }

    /// <summary>Where the ladders of what has been built by hand are kept, for whoever climbs them.</summary>
    public Ladders? Ladders;

    /// <summary>Call every frame. Draws what has changed, makes new pieces solid, and lowers whatever hides the builder's work.</summary>
    /// <param name="feet">Where the player stands, or null when nobody walks the town.</param>
    public void Look(Vector3? feet, float delta)
    {
        bool redraw = Lots.Version != _drawn || Common.Version != _drawnCommon;
        // Lots that are gone take their walls with them.
        _gone.Clear();
        foreach (var lot in _shown.Keys) if (!Lots.All.Contains(lot) && !Common.All.Contains(lot)) _gone.Add(lot);
        _ajar.Clear();
        foreach (var lot in _gone)
        {
            foreach (var (door, open) in _shown[lot].Swung) _ajar[(lot.X, lot.Z, door)] = open;
            if (_shown[lot].Body is { } body) { Ladders?.Drop(body); RemoveChild(body); body.QueueFree(); }
            _shown.Remove(lot);
        }
        int solid = 0;
        foreach (var lots in new[] { Lots, Common })
            foreach (var lot in lots.All)
            {
                if (!_shown.TryGetValue(lot, out var shown)) _shown[lot] = shown = new Shown();
                if (shown.SolidVersion != lot.Version)
                {
                    if (shown.Body is { } old) { Ladders?.Drop(old); RemoveChild(old); old.QueueFree(); }
                    shown.Body = Solid(lot);
                    shown.SolidVersion = lot.Version; shown.Doors.Clear(); shown.Doors.AddRange(lot.Pieces.Where(IsDoor));
                    // A lot comes anew with every change to it: its doors swing on from where they stood.
                    foreach (var door in shown.Doors) shown.Swung[door] = _ajar.Remove((lot.X, lot.Z, door), out float had) ? had : Goal(lot, door);
                }
                if (shown.Body != null && lots == Lots) solid++;
                redraw |= Cutaway(lot, shown, feet, delta);
                foreach (var door in shown.Doors) { float was = shown.Swung[door], now = Mathf.MoveToward(was, Goal(lot, door), delta * Houses.Swings); if (now != was) { shown.Swung[door] = now; redraw = true; } }
            }
        SolidCount = solid;
        if (redraw) Draw();
        ShowGhost();
    }

    /// <summary>
    /// Works out how high a lot is drawn. While building, everything above the floor in hand is left off so the
    /// builder can see the work; otherwise a lot is cut open only round a player who is under its roof. True while the cut moves.
    /// </summary>
    bool Cutaway(Lot lot, Shown shown, Vector3? feet, float delta)
    {
        float top = 0;
        foreach (var p in lot.Pieces) top = Mathf.Max(top, p.Y);
        top += 2 * Kit.Storey;      // clear of the tallest piece
        float goal = Kit.AllBuilt;
        if (feet is { } at && Mathf.Abs(at.X - lot.X) < Lot.Reach + 30 && Mathf.Abs(at.Z - lot.Z) < Lot.Reach + 30)
        {
            if (Building)
            {
                foreach (var p in lot.Pieces) if (Lots.FloorOf(p) > Floor) { goal = (Floor + 1) * Kit.Storey + 0.25f; break; }
            }
            else
            {
                float x = at.X - lot.X, y = at.Y - Houses.Footing, z = at.Z - lot.Z;
                int storey = Math.Max(0, Mathf.FloorToInt((y + 0.8f) / Kit.Storey));
                foreach (var p in lot.Pieces)
                    if (p.Y >= (storey + 1) * Kit.Storey - 0.2f && Mathf.Abs(p.X - x) < 1.3f && Mathf.Abs(p.Z - z) < 1.3f && Lots.PartOf(p.Piece)?.Role is Role.Floor or Role.Roof)
                    { goal = storey * Kit.Storey + Houses.CutAbove; break; }
            }
        }
        shown.CutGoal = goal;
        if (shown.Cut == goal) return false;
        if (shown.Cut >= Kit.AllBuilt) shown.Cut = top;        // the cut comes down from just above the roof
        float aim = goal >= Kit.AllBuilt ? top : goal;
        shown.Cut = Mathf.MoveToward(shown.Cut, aim, delta * Mathf.Max(6, Mathf.Abs(aim - shown.Cut) * 9));
        if (goal >= Kit.AllBuilt && shown.Cut >= top) shown.Cut = Kit.AllBuilt;
        return true;
    }

    /// <summary>Goes up when anything has been built or taken down here.</summary>
    public int Raised { get; private set; }
    /// <summary>The ground under everything built by hand, for it to be levelled.</summary>
    public IEnumerable<(Vector2 At, float Turn, float Long, float Wide)> Grounds()
    {
        foreach (var lot in Lots.All.Concat(Common.All))
        {
            if (lot.Pieces.Count == 0) continue;
            float west = lot.Pieces.Min(p => p.X), east = lot.Pieces.Max(p => p.X), back = lot.Pieces.Min(p => p.Z), front = lot.Pieces.Max(p => p.Z);
            yield return (new(lot.X + (west + east) / 2, lot.Z + (back + front) / 2), 0, (east - west) / 2 + 2, (front - back) / 2 + 2);
        }
    }

    void Draw()
    {
        if (_drawn != Lots.Version || _drawnCommon != Common.Version) Raised++;
        _drawn = Lots.Version; _drawnCommon = Common.Version;
        foreach (var batch in _batches) batch?.Clear();
        foreach (var lot in Lots.All.Concat(Common.All))
        {
            var xf = Stand(lot.X, lot.Z);
            float seed = lot.Seed, cut = _shown.TryGetValue(lot, out var shown) ? shown.Cut : Kit.AllBuilt;
            foreach (var p in lot.Pieces)
            {
                if (!_kit.Has(p.Piece)) continue;       // a piece from a kit that has since lost it stays in the file, unseen
                float turn = Mathf.DegToRad(p.Turn);
                var at = new Vector3(p.X, p.Y, p.Z);
                int id = _kit.PieceId(p.Piece);
                Batch(id).Put(xf, seed, BendSize, cut, LightsAt, at, turn + (_kit.Pieces[id].Spins ? Kit.Spinning : 0));
                var door = Yields(lot, p); if (door == LivingWorld.Net.DoorIs.Broken) continue;       // the leaf is gone
                float turned = Mathf.DegToRad(shown != null && shown.Swung.TryGetValue(p, out float open) ? open * Houses.Wide : 35);
                if (LeafOf(p, at, turn) is { } leaf) Batch(_doorLeaf).Put(xf, seed, BendSize, cut, LightsAt, leaf.At, turn - turned);
                else if (_barnLeaf >= 0 && p.Piece.StartsWith("wall_") && p.Piece.EndsWith("_door_wide"))
                {
                    // A wide doorway has two leaves, each standing open on its own side, as the kit's barn has them.
                    var facing = new Basis(Vector3.Up, turn);
                    Batch(_barnLeaf).Put(xf, seed, BendSize, cut, LightsAt, at + facing * new Vector3(-0.9f, 0, 0), turn - turned);
                    Batch(_barnLeaf).Put(xf, seed, BendSize, cut, LightsAt, at + facing * new Vector3(0.9f, 0, 0), turn + Mathf.Pi + turned);
                }
            }
        }
        foreach (var batch in _batches) batch?.Upload();
    }

    KitBatch Batch(int piece) => _batches[piece] ??= new KitBatch(this, _kit.Pieces[piece].Mesh, DrawnWithin);

    /// <summary>A wall with a doorway gets its door, hung on the left of the opening. This is how it is hung when it is shut.</summary>
    (Vector3 At, float Turn)? LeafOf(in Laid p, Vector3 at, float turn)
    {
        if (_doorLeaf < 0 || !p.Piece.StartsWith("wall_") || !(p.Piece.EndsWith("_door") || p.Piece.EndsWith("_door_porch"))) return null;
        return (at + new Basis(Vector3.Up, turn) * new Vector3(-0.5f, 0, 0), turn);
    }

    /// <summary>What was standing how far open in lots that have just gone, for the same lot come anew.</summary>
    readonly Dictionary<(int, int, Laid), float> _ajar = new();
    /// <summary>A door at ground level, as the land counts them (Realm.DoorsIn): one that is opened and shut.</summary>
    static bool IsDoor(Laid p) => Lots.FloorOf(p) == 0 && p.Piece.Contains("_door") && !p.Piece.StartsWith("partition") && Lots.PartOf(p.Piece) is { Role: Role.Wall, Fit: Fit.Edge };
    /// <summary>How far a door should stand open: as whoever used it last left it, and for whoever of the land walks through. Played alone they all stand ajar.</summary>
    float Goal(Lot lot, Laid door) => DoorIs == null ? 35 / Houses.Wide : Yields(lot, door) == LivingWorld.Net.DoorIs.Open || _houses.Passes(new(lot.X + door.X, 0, lot.Z + door.Z)) ? 1 : 0;
    LivingWorld.Net.DoorIs Yields(Lot lot, in Laid p) => DoorIs != null && p.Piece.Contains("_door") ? DoorIs(lot, p) : LivingWorld.Net.DoorIs.Opens;

    /// <summary>Walls, floors and furniture to bump into and stairs to climb, bent as the lot is drawn.</summary>
    Node3D? Solid(Lot lot)
    {
        var wonk = Bend(lot.Seed);
        var xf = Stand(lot.X, lot.Z);
        List<Vector3> walls = new(), steps = new();
        var ladders = new List<Ladder>();
        foreach (var p in lot.Pieces)
        {
            if (!_kit.Has(p.Piece)) continue;
            var piece = _kit.Pieces[_kit.PieceId(p.Piece)];
            if (piece.Ladder) ladders.Add(Kit.Climb(piece, new Vector3(p.X, p.Y, p.Z), Mathf.DegToRad(p.Turn), wonk, xf));
            if (DoorIs != null && IsDoor(p) && Yields(lot, p) is LivingWorld.Net.DoorIs.Opens or LivingWorld.Net.DoorIs.Barred)
            {
                // A door that is shut is a wall from post to post, to be bumped into from either side.
                var facing = new Basis(Vector3.Up, Mathf.DegToRad(p.Turn)); var middle = new Vector3(p.X, p.Y, p.Z); Vector3 At(float x, float y) => Real(lot, middle + facing * new Vector3(x, y, 0));
                Houses.Barrier(walls, At(-1, 0), At(1, 0), At(1, 2.4f), At(-1, 2.4f));
            }
            if (!piece.Solid) continue;
            Kit.Corners(piece.Steps ? steps : walls, piece, new Vector3(p.X, p.Y, p.Z), Mathf.DegToRad(p.Turn), wonk, xf);
        }
        if (walls.Count == 0 && steps.Count == 0 && ladders.Count == 0) return null;
        var body = Kit.Touchable(walls, steps);
        AddChild(body);
        Ladders?.Keep(body, ladders);
        return body;
    }

    /// <summary>Where a spot of a lot's straight plan really is in the world, once the lot has bent.</summary>
    public Vector3 Real(Lot lot, Vector3 planned) => Stand(lot.X, lot.Z) * Kit.Bent(Bend(lot.Seed), planned);

    void ShowGhost()
    {
        if (!Building || Whole || Aside || Aimed is not { } aim)
        {
            if (_ghost.VisibleInstanceCount != 0) _ghost.VisibleInstanceCount = 0;
            return;
        }
        int piece = _kit.PieceId(aim.Part.Piece);
        if (piece != _ghostPiece) { _ghost.Mesh = _kit.Pieces[piece].Mesh; _ghostPiece = piece; }
        // The piece is shown in the lot it would join, or in the one it would start, so it leans as it will once built.
        var (x, z) = aim.Lot is { } lot ? (lot.X, lot.Z) : Lot.MiddleFor(aim.X, aim.Z);
        var b = _ghostBuffer;
        b[0] = 1; b[1] = 0; b[2] = 0; b[3] = x;
        b[4] = 0; b[5] = 1; b[6] = 0; b[7] = Houses.Footing;
        b[8] = 0; b[9] = 0; b[10] = 1; b[11] = z;
        b[12] = Lot.SeedAt(x, z); b[13] = BendSize; b[14] = Kit.AllBuilt; b[15] = 2;
        b[16] = aim.X - x; b[17] = aim.Y; b[18] = aim.Z - z; b[19] = Mathf.DegToRad(aim.Turn);
        _ghost.Buffer = b;
        _ghost.VisibleInstanceCount = 1;
        _kit.Ghost.SetShaderParameter("ghost", Problem == null ? Fits : Refused);
    }
}
