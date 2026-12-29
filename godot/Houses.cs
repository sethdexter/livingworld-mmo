using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

/// <summary>
/// The town's homes and inns, put together from the modular kit. Close to the camera a finished house is every one
/// of its walls, floors, stairs and roof slopes; far away it is a stand-in of a few dozen triangles with the same
/// outline. A house being built is shown piece by piece in the order the builders put it up.
/// </summary>
public partial class Houses : Node3D
{
    /// <summary>Nearer than this, in metres from the camera, a house on screen is drawn in full.</summary>
    const float DetailDistance = 260;
    /// <summary>No more triangles of full houses than this at once. Past it the furthest stay as stand-ins.</summary>
    const int TriangleBudget = 3_200_000;
    const float ScreenMargin = 10;
    /// <summary>How far a house's floor stands above the ground it is built on.</summary>
    public const float Footing = 0.16f;
    /// <summary>A house this near the player can be bumped into and walked through. Further off it is let go again.</summary>
    const float SolidWithin = 20, SolidUntil = 30;
    /// <summary>Indoors, the walls of the house you are in are drawn this high above your floor, so you can see the room.</summary>
    public const float CutAbove = 1.3f;
    /// <summary>How wide a hole, in metres, opens in whatever stands between the camera and the player.</summary>
    const float SightHole = 2.8f;

    struct Home
    {
        public KitPlan Plan;
        public Transform3D Xf;
        public Vector3 Middle;
        public float Seed, LightsAt;
        /// <summary>Every piece standing now, furniture too.</summary>
        public Placed[] Up;
        /// <summary>Goes up whenever a piece is put up or taken down.</summary>
        public int Version;
        public int Triangles;
        /// <summary>How high it shows from far away.</summary>
        public float FarHeight;
        public bool Near, Wanted, Finished;
        /// <summary>What its door goes by (Visit.DoorOpen), or <see cref="NoDoor"/>; the leaves of it; and the middle of its doorway on the straight plan, with the way the wall runs.</summary>
        public int Key; public Placed[] Leaves; public Vector3 Doorway; public float Along;
    }

    Kit _kit = null!;
    /// <summary>The building kit, for anything else that builds with it.</summary>
    public Kit Kit => _kit;
    KitPlan _long = null!, _inn = null!, _shop = null!;
    /// <summary>The plans a plot can get, each with its share: toward the edge of town, and in the streets nearer the market.</summary>
    (KitPlan Plan, float Share)[] _cottages = Array.Empty<(KitPlan, float)>(), _townHouses = Array.Empty<(KitPlan, float)>();
    readonly Dictionary<KitPlan, KitBatch> _whole = new();
    readonly Dictionary<Mesh, KitBatch> _far = new();
    LivingWorld.Sim.Home[] _town = Array.Empty<LivingWorld.Sim.Home>();
    /// <summary>The pieces of each house that is going up, kept until another piece is laid.</summary>
    readonly Dictionary<int, (int Version, int Shown, Placed[] Up)> _rising = new();
    /// <summary>
    /// What is not up yet of each house somebody is building: the rest of today's work, and what a day's building would put up next. It is
    /// drawn pale where it will stand, so that whoever comes to lend a hand sees what is wanted of them, and whoever watches sees a day's work go up.
    /// </summary>
    readonly List<(Transform3D Xf, float Seed, float Size, Placed[] Pieces, Point At, int Next)> _pale = new();
    readonly List<(MultiMesh Mesh, MultiMeshInstance3D At)> _paleAt = new(); ShaderMaterial? _paleLook; Vector3 _paleFrom; float _hour; int _toGoUp = -1;
    const float PaleWithin = 220, PaleAgain = 50; const int PaleAtMost = 120; static readonly Color Chalked = new(0.95f, 0.86f, 0.62f, 0.6f);
    KitBatch[] _pieces = Array.Empty<KitBatch>();
    Home[] _homes = Array.Empty<Home>();
    int _count;
    bool[] _lived = Array.Empty<bool>();
    bool _changed = true;
    Transform3D _camera;
    Vector2 _lens;
    readonly List<(float Far, int Home)> _wanted = new();

    Vector3? _player;
    /// <summary>The house whose walls are lowered because the player is inside, by its middle, and how high they stand now.</summary>
    Vector3? _cutAt;
    int _cutHome = -1;
    float _cut, _cutGoal;
    readonly Dictionary<Vector3, (Node3D Body, int Built)> _solid = new();
    readonly Dictionary<Vector3, int> _close = new();
    readonly List<Vector3> _gone = new();

    /// <summary>How many houses are drawn in full and how many triangles that is, for the self-test and for tuning.</summary>
    public int NearCount { get; private set; }
    public int NearTriangles { get; private set; }
    public int BeingBuilt { get; private set; }
    /// <summary>How many pieces of furniture stand in the homes the townsfolk built.</summary>
    public int Furnished
    {
        get { int n = 0; for (int i = 0; i < _count; i++) if (_homes[i].Plan.Whole == null) foreach (var p in _homes[i].Up) if (_kit.Pieces[p.Piece].Prop) n++; return n; }
    }

    public override void _Ready()
    {
        _kit = Kit.Shared;
        _long = _kit.Plans["house_long"]; _inn = _kit.Plans["inn"]; _shop = _kit.Plans["shop"];
        // A plan the kit does not have is left out, so an older kit still makes a town.
        (KitPlan, float)[] Shares(params (string Plan, float Share)[] shares)
        {
            var have = shares.Where(s => _kit.Plans.ContainsKey(s.Plan)).Select(s => (_kit.Plans[s.Plan], s.Share)).ToArray();
            return have.Length > 0 ? have : new[] { (_long, 1f) };
        }
        _cottages = Shares(("cottage", 50), ("cottage_porch", 30), ("house_leanto", 20));
        _townHouses = Shares(("house_small", 20), ("house_long", 13), ("house_brick", 10), ("house_shuttered", 9), ("house_tall", 8), ("house_hipped", 9),
            ("house_L", 10), ("house_T", 6), ("house_outside_stair", 6), ("house_turret", 5), ("hall_L_hipped", 4));
        foreach (var plan in _kit.Plans.Values) _whole[plan] = new KitBatch(this, plan.Whole);
        _pieces = new KitBatch[_kit.Pieces.Count];
        for (int i = 0; i < _pieces.Length; i++) _pieces[i] = new KitBatch(this, _kit.Pieces[i].Mesh);
    }

    /// <summary>Where a plan stands on a plot: its front toward the street, and moved as the plan asks so a wing or a side stair fits.</summary>
    static Transform3D Stand(Plot plot, KitPlan plan) =>
        new Transform3D(new Basis(Vector3.Up, (float)plot.Facing + Mathf.Pi / 2), Main.V(plot.At, Footing)).TranslatedLocal(plan.Shift);      // the kit's front door faces +Z; ours faces the street

    /// <summary>Takes the hour's news of which houses were started, added to, finished, moved into or burnt.</summary>
    public void Take(Frame f)
    {
        if (ReferenceEquals(f.Homes, _town) && f.HouseLived.AsSpan().SequenceEqual(_lived) && f.Works.AsSpan().SequenceEqual(_works)) return;
        _town = f.Homes; _lived = f.HouseLived; _works = f.Works;
        _changed = true;
    }

    KitBatch Far(Mesh mesh) => _far.TryGetValue(mesh, out var batch) ? batch : _far[mesh] = new KitBatch(this, mesh);

    /// <summary>True in the wider land, where nothing stands that somebody did not build: no inns or landmarks of the old town's plan.</summary>
    public bool Wider;
    Work[] _works = Array.Empty<Work>();

    void Lay()
    {
        var was = new Dictionary<Vector3, bool>(_count);
        for (int i = 0; i < _count; i++) was[_homes[i].Middle] = _homes[i].Near;
        int most = _town.Length + TownPlan.InnPlots + TownPlan.Landmarks.Length + _works.Length;
        if (_homes.Length < most) _homes = new Home[most + 256];
        _count = 0; BeingBuilt = 0; _pale.Clear();

        void Add(Plot plot, KitPlan plan, uint hash, Placed[] up, bool finished, int version, float lightsAt, int key = NoDoor)
        {
            var xf = Stand(plot, plan);
            var middle = xf.Origin + new Vector3(0, 4, 0);
            _homes[_count++] = new Home
            {
                Plan = plan, Xf = xf, Middle = middle, Seed = hash % Wonk.Seeds, LightsAt = lightsAt, Up = up, Finished = finished, Version = version,
                Triangles = finished ? plan.Triangles : _kit.TrianglesOf(up), FarHeight = finished ? Kit.AllBuilt : _kit.HeightOf(up),
                Near = was.TryGetValue(middle, out bool near) && near,
            };
            Hang(ref _homes[_count - 1], key);
        }

        for (int i = 0; i < TownPlan.InnPlots && !Wider; i++)       // inns and alehouses stand round the market and are always lit
        {
            if (TownPlan.LandmarkAt(TownPlan.Plots[i].At) != null) continue;        // the chapel stands where two of them would
            var plan = i % 2 == 0 ? _inn : _long;
            Add(TownPlan.Plots[i], plan, Pal.Hash((uint)i + 9000), plan.All, true, 0, 0);
        }
        // Every home is the one its family drew up, piece for piece as the simulation has it standing.
        for (int i = 0; i < _town.Length; i++)
        {
            var home = _town[i];
            if (!home.Design.Drawn) continue;
            var plan = _kit.PlanFor(home.Design);
            uint hash = Pal.Hash((uint)i);
            bool lived = i < _lived.Length && _lived[i] && home.Livable;
            // A steady number for each home, so the same windows go dark first each night.
            float lightsAt = lived ? 0.03f + 0.97f * Pal.Unit(hash >> 8) : 2;
            if (home.Standing == null) { _rising.Remove(i); Add(home.Place, plan, hash, plan.All, true, home.Version, lightsAt, i); continue; }
            // A day's building goes up piece after piece through the working day: what the hour has not come to yet is not there, only marked.
            int shown = home.Standing.Length - home.StillToGoUp(_hour);
            if (!_rising.TryGetValue(i, out var rising) || rising.Version != home.Version || rising.Shown != shown) _rising[i] = rising = (home.Version, shown, _kit.Lay(home.Standing, 0, shown));
            BeingBuilt++;
            if (rising.Up.Length > 0) Add(home.Place, plan, hash, rising.Up, false, home.Version, lightsAt);
            var marked = _kit.Lay(home.Standing, shown); if (home.Wanted != null) marked = marked.Concat(_kit.Lay(home.Wanted)).ToArray();
            if (marked.Length > 0) _pale.Add((Stand(home.Place, plan), hash % Wonk.Seeds, plan.Size, marked, home.Place.At, home.Wanted != null ? home.Standing.Length - shown : -1));
        }
        LayWorks();
        // The town's own buildings stand from the first day: the market hall, the chapel, towers, waystations, mills and barns.
        for (int i = 0; i < TownPlan.Landmarks.Length && !Wider; i++)
        {
            var mark = TownPlan.Landmarks[i];
            if (!_kit.Plans.TryGetValue(mark.Plan, out var plan)) continue;      // an older kit without it still makes a town
            Add(new Plot(mark.At, mark.Facing, 0), plan, Pal.Hash((uint)i + 70000), plan.All, true, 0, mark.Lit ? 0 : 2);
        }
    }

    /// <summary>Whatever the people of the wider land have put up together, as far as they have got with it: a mill, a barn, an inn by the road.</summary>
    void LayWorks()
    {
        foreach (var work in _works)
        {
            if (!_kit.Plans.TryGetValue(work.Plan, out var plan) || work.Standing <= 0) continue;      // a well or a bridge is not a house
            bool done = work.Standing >= work.Pieces;
            int up = done ? plan.Pieces.Length : Math.Clamp((int)((long)work.Standing * plan.Pieces.Length / Math.Max(1, work.Pieces)), 1, plan.Pieces.Length - 1);
            if (!done) BeingBuilt++;
            var pieces = done ? plan.All : plan.Pieces.AsSpan(0, up).ToArray();
            var xf = Stand(work.Place, plan);
            var middle = xf.Origin + new Vector3(0, 4, 0);
            _homes[_count++] = new Home
            {
                Plan = plan, Xf = xf, Middle = middle, Seed = Pal.Hash((uint)work.Id + 50000) % Wonk.Seeds, LightsAt = done && work.Plan is "inn" or "waystation" or "chapel" ? 0 : 2, Up = pieces, Finished = done, Version = work.Standing,
                Triangles = done ? plan.Triangles : _kit.TrianglesOf(pieces), FarHeight = done ? Kit.AllBuilt : _kit.HeightOf(pieces),
            };
            Hang(ref _homes[_count - 1], done ? -1 - work.Id : NoDoor);
        }
    }

    /// <summary>True if a spot is within so many metres of the middle of a home, an inn or one of the town's own buildings.</summary>
    public bool OnPlot(Point p, double within)
    {
        if (_changed) { Lay(); _changed = false; _laidAfresh = true; }
        var at = Main.V(p, Footing + 4);
        for (int i = 0; i < _count; i++)
        {
            float dx = _homes[i].Middle.X - at.X, dz = _homes[i].Middle.Z - at.Z;
            if (dx * dx + dz * dz < within * within) return true;
        }
        return false;
    }
    bool _laidAfresh;

    /// <summary>
    /// Says where the player's feet are, or null when nobody walks the town. Houses near the player become solid,
    /// the one the player is in has its walls lowered, and a hole opens in whatever hides the player from the camera.
    /// </summary>
    public void SetPlayer(Vector3? feet)
    {
        _player = feet;
        _kit.SetSight(feet is { } at ? new Vector4(at.X, at.Y + 1 + Rise.At(at), at.Z, SightHole) : new Vector4(0, 0, 0, 0));
    }

    /// <summary>The house the player is standing in, or -1.</summary>
    public int Inside { get; private set; } = -1;
    public int SolidCount => _solid.Count;

    /// <summary>How far the camera has been raised to stand over the hill it looks at.</summary>
    public float Lift;
    /// <summary>The ground under every house that stands, for it to be levelled.</summary>
    public IEnumerable<(Vector2 At, float Turn, float Long, float Wide)> Grounds()
    {
        if (_changed) { Lay(); _changed = false; _laidAfresh = true; }
        // The kit's front looks along its z, a quarter turn from the way it faces.
        for (int i = 0; i < _count; i++) { var h = _homes[i]; var x = h.Xf.Basis.X; yield return (new(h.Xf.Origin.X, h.Xf.Origin.Z), Mathf.Atan2(-x.Z, x.X), h.Plan.HalfX + 1.5f, h.Plan.HalfZ + 1.5f); }
    }

    /// <summary>Call every frame. Chooses which houses are close enough to draw in full, and redraws when that changes.</summary>
    public void Look(Camera3D camera, float delta)
    {
        var size = GetViewport().GetVisibleRect().Size;
        float up = Mathf.Tan(Mathf.DegToRad(camera.Fov) / 2);
        var lens = new Vector2(up * size.X / Mathf.Max(1, size.Y), up);
        var where = camera.GlobalTransform; where.Origin.Y -= Lift;      // houses are reckoned with on the flat
        if (_changed) { Lay(); _changed = false; _laidAfresh = true; }
        bool redraw = _laidAfresh, laid = _laidAfresh;
        if (laid || where.Origin.DistanceTo(_paleFrom) > PaleAgain) Pale(where.Origin);
        if (_laidAfresh)
        {
            _laidAfresh = false;
            _cutHome = -1;      // the houses were counted afresh: find the lowered one again by where it stands
            if (_cutAt is { } at) for (int i = 0; i < _count; i++) if (_homes[i].Middle == at) { _cutHome = i; break; }
            if (_cutHome < 0) _cutAt = null;
        }
        redraw |= Cutaway(delta);
        if (laid || where != _camera || lens != _lens) { _camera = where; _lens = lens; redraw |= Choose(where, lens); }
        if (redraw) Draw();
        Swing(delta, redraw);
        Solidify();
    }

    /// <summary>Picks the houses to draw in full: on screen and near, the nearest first if there are too many triangles.</summary>
    bool Choose(Transform3D where, Vector2 lens)
    {
        var eye = where.AffineInverse();
        int triangles = 0;
        _wanted.Clear();
        for (int i = 0; i < _count; i++)
        {
            ref var home = ref _homes[i];
            var c = eye * home.Middle;
            float depth = -c.Z, far = c.LengthSquared(), reach = home.Near ? DetailDistance * 1.06f : DetailDistance, margin = home.Near ? ScreenMargin * 1.5f : ScreenMargin;
            home.Wanted = far < reach * reach && depth > -margin && Mathf.Abs(c.X) < depth * lens.X + margin && Mathf.Abs(c.Y) < depth * lens.Y + margin;
            if (!home.Wanted) continue;
            _wanted.Add((far, i));
            triangles += home.Triangles;
        }
        if (triangles > TriangleBudget)
        {
            _wanted.Sort();
            triangles = 0;
            foreach (var (_, i) in _wanted)
            {
                int more = _homes[i].Triangles;
                if (triangles + more > TriangleBudget) _homes[i].Wanted = false; else triangles += more;
            }
        }
        bool changed = false;
        int near = 0;
        for (int i = 0; i < _count; i++)
        {
            ref var home = ref _homes[i];
            if (home.Wanted) near++;
            if (home.Wanted != home.Near) { home.Near = home.Wanted; changed = true; }
        }
        NearCount = near; NearTriangles = triangles;
        return changed;
    }

    /// <summary>Finds the house the player is in and lowers its walls, or raises them again behind the player. True while they move.</summary>
    bool Cutaway(float delta)
    {
        int inside = -1;
        float goal = 0;
        if (_player is { } feet)
            for (int i = 0; i < _count && inside < 0; i++)
            {
                ref var home = ref _homes[i];
                var plan = home.Plan;
                var d = feet - home.Xf.Origin;
                if (d.X * d.X + d.Z * d.Z > plan.Reach * plan.Reach) continue;
                var local = home.Xf.AffineInverse() * feet;
                int storey = Mathf.Clamp(Mathf.FloorToInt((local.Y + 0.8f) / Kit.Storey), 0, plan.Storeys - 1);
                float slack = 0.05f + 0.3f * storey;       // upper floors lean out over the street
                if (!plan.Covers(local.X, local.Z, slack) || local.Y < -0.6f || local.Y > plan.Storeys * Kit.Storey) continue;
                inside = i; goal = storey * Kit.Storey + CutAbove;
            }
        Inside = inside;
        if (inside >= 0)
        {
            if (_cutHome != inside) { _cutHome = inside; _cutAt = _homes[inside].Middle; _cut = _homes[inside].Plan.Top + 1; }
            _cutGoal = goal;
        }
        else if (_cutHome >= 0) _cutGoal = _homes[_cutHome].Plan.Top + 1;
        if (_cutHome < 0) return false;
        float before = _cut;
        _cut = Mathf.MoveToward(_cut, _cutGoal, delta * Mathf.Max(6, Mathf.Abs(_cutGoal - _cut) * 9));
        if (inside < 0 && _cut >= _cutGoal) { _cutHome = -1; _cutAt = null; return true; }
        return _cut != before;
    }

    void Draw()
    {
        foreach (var batch in _whole.Values) batch.Clear();
        foreach (var batch in _far.Values) batch.Clear();
        foreach (var batch in _pieces) batch.Clear();        // the leaves of doors among them: Swing puts those back
        for (int i = 0; i < _count; i++)
        {
            ref var home = ref _homes[i];
            var plan = home.Plan;
            // The stand-in is always in its batch. While the house is drawn in full it folds away to nothing.
            Far(plan.Far).Put(home.Xf, home.Seed, plan.Size, home.Near ? -1 : home.FarHeight, home.LightsAt);
            if (!home.Near) continue;
            float upTo = i == _cutHome ? _cut : Kit.AllBuilt;
            if (home.Finished && plan.Whole != null)
            {
                _whole[plan].Put(home.Xf, home.Seed, plan.Size, upTo, home.LightsAt);
                foreach (var round in plan.Spinners) _pieces[round.Piece].Put(home.Xf, home.Seed, plan.Size, upTo, home.LightsAt, round.At, round.Turn + Kit.Spinning);
                continue;
            }
            foreach (var piece in home.Up)
                if (!_kit.Pieces[piece.Piece].Leaf) _pieces[piece.Piece].Put(home.Xf, home.Seed, plan.Size, upTo, home.LightsAt, piece.At, piece.Turn + (_kit.Pieces[piece.Piece].Spins ? Kit.Spinning : 0));
        }
        foreach (var batch in _whole.Values) batch.Upload();
        foreach (var batch in _far.Values) batch.Upload();
        foreach (var batch in _pieces) batch.Upload();
    }

    // ---- houses you can bump into ----

    /// <summary>
    /// Gives the houses near the player walls, floors and stairs that can be touched, and takes them away again
    /// behind the player. One house a frame at most, so walking never stutters.
    /// </summary>
    public void MakeSolid() => Solidify(int.MaxValue);

    void Solidify(int most = 1)
    {
        if (_player is not { } feet)
        {
            if (_solid.Count == 0) return;
            foreach (var (body, _) in _solid.Values) Drop(body);
            _solid.Clear();
            return;
        }
        for (bool first = true; most > 0; most--, first = false)
        {
            _close.Clear();
            int next = -1;
            float nearest = SolidWithin * SolidWithin;
            for (int i = 0; i < _count; i++)
            {
                ref var home = ref _homes[i];
                float dx = home.Middle.X - feet.X, dz = home.Middle.Z - feet.Z, far = dx * dx + dz * dz;
                if (far > SolidUntil * SolidUntil) continue;
                _close[home.Middle] = i;
                bool stale = !_solid.TryGetValue(home.Middle, out var have) || have.Built != Solidity(home);
                if (stale && far < nearest) { nearest = far; next = i; }
            }
            if (first)
            {
                _gone.Clear();
                foreach (var middle in _solid.Keys) if (!_close.ContainsKey(middle)) _gone.Add(middle);
                foreach (var middle in _gone) { Drop(_solid[middle].Body); _solid.Remove(middle); }
            }
            if (next < 0) return;
            ref var build = ref _homes[next];
            if (_solid.TryGetValue(build.Middle, out var old)) Drop(old.Body);
            _solid[build.Middle] = (Solid(build), Solidity(build));
        }
    }

    /// <summary>Takes walls out of the world now, not at the end of the frame, so nothing bumps into both the old and the new.</summary>
    void Drop(Node3D body) { Ladders?.Drop(body); RemoveChild(body); body.QueueFree(); }

    /// <summary>Where the ladders of the houses near the player are kept, for whoever climbs them.</summary>
    public Ladders? Ladders;

    Node3D Solid(in Home home)
    {
        var plan = home.Plan;
        var wonk = Bend(home);
        List<Vector3> walls = new(home.Triangles * 3), steps = new();
        foreach (var placed in home.Up)
        {
            var piece = _kit.Pieces[placed.Piece];
            if (!piece.Solid || placed.Stage == KitStage.Roof && !piece.Prop) continue;      // nobody can reach the roof, and doors swing aside
            Kit.Corners(piece.Steps ? steps : walls, piece, placed.At, placed.Turn, wonk, home.Xf);
        }
        if (Shut(home))
        {
            var along = new Basis(Vector3.Up, home.Along) * Vector3.Right; var xf = home.Xf; var middle = home.Doorway; Vector3 At(float x, float y) => xf * Kit.Bent(wonk, middle + along * x + Vector3.Up * y);
            Barrier(walls, At(-1, 0), At(1, 0), At(1, 2.4f), At(-1, 2.4f));
        }
        var body = Kit.Touchable(walls, steps);
        AddChild(body);
        if (home.Finished && Ladders != null)       // a ladder in a house still going up may have no floor at its top yet
        {
            var ladders = new List<Ladder>();
            foreach (var placed in home.Up)
                if (_kit.Pieces[placed.Piece].Ladder) ladders.Add(Kit.Climb(_kit.Pieces[placed.Piece], placed.At, placed.Turn, wonk, home.Xf));
            Ladders.Keep(body, ladders);
        }
        return body;
    }

    static Wonk Bend(in Home home) => new((int)home.Seed, home.Plan.HalfX, home.Plan.Storeys * Kit.Storey);

    /// <summary>Places in and around one finished house of a plan, for the self-test and the screenshots to walk to.</summary>
    public readonly record struct Spots(Vector3 Street, Vector3 Doorstep, Vector3 Hall, Vector3 Room, Vector3 StairFoot, Vector3 StairTop, Vector3 Upstairs, Vector3 BehindBackWall, Vector3 Middle);

    /// <summary>The nearest finished house of a plan to a place, or -1 if the town has none.</summary>
    int Nearest(string plan, Vector3 near, int cells = 0)
    {
        int best = -1;
        float bestFar = float.MaxValue;
        for (int i = 0; i < _count; i++)
        {
            ref var home = ref _homes[i];
            if (home.Plan.Name != plan || !home.Finished || home.Plan.Wide < cells) continue;
            float far = home.Middle.DistanceSquaredTo(near);
            if (far < bestFar) { bestFar = far; best = i; }
        }
        return best;
    }

    /// <summary>
    /// Where a spot of a plan is in the world, in the nearest finished house of that plan to a place. The spot is in
    /// the plan's own measure: x to the right of someone facing the front, z toward the street. For the self-test and the screenshots.
    /// </summary>
    public Vector3? Spot(string plan, Vector3 near, Vector3 local)
    {
        int best = Nearest(plan, near);
        return best < 0 ? null : _homes[best].Xf * Kit.Bent(Bend(_homes[best]), local);
    }

    /// <summary>Where the nearest finished building of a plan to a place stands, and the way its front looks. For the screenshots.</summary>
    public (Vector3 Middle, Vector3 Front)? Stands(string plan, Vector3 near)
    {
        int best = Nearest(plan, near);
        return best < 0 ? null : (_homes[best].Xf.Origin, _homes[best].Xf.Basis * Vector3.Back);
    }

    /// <summary>How many finished houses of a plan the town has.</summary>
    public int Count(string plan)
    {
        int n = 0;
        for (int i = 0; i < _count; i++) if (_homes[i].Plan.Name == plan && _homes[i].Finished) n++;
        return n;
    }

    /// <summary>The nearest finished house of a plan to a place, and the spots a visitor would walk through.</summary>
    /// <param name="cells">The house is at least this many cells wide across its front.</param>
    public Spots? Visit(string plan, Vector3 near, int cells = 0)
    {
        int best = Nearest(plan, near, cells);
        if (best < 0) return null;
        ref var found = ref _homes[best];
        var kitPlan = found.Plan;
        Placed? door = null, flight = null;
        foreach (var placed in kitPlan.Pieces)
        {
            string name = _kit.Pieces[placed.Piece].Name;
            if (door == null && placed.Storey == 0 && name.StartsWith("wall_") && name.Contains("_door")) door = placed;       // plain, with a porch, or wide
            if (flight == null && name.StartsWith("stairs_plank")) flight = placed;                                              // the flight indoors, not one up the outside
        }
        if (door is not { } way) return null;
        var wonk = Bend(found);
        var xf = found.Xf;
        Vector3 World(Vector3 local) => xf * Kit.Bent(wonk, local);
        var outward = new Basis(Vector3.Up, way.Turn) * Vector3.Back;       // a wall's +Z faces outdoors
        var room = way.At - outward * (kitPlan.Whole == null ? 0.6f : 1);          // the middle of the cell behind the door; a family's own table may stand there
        Vector3 foot = room, top = room, upstairs = room;
        if (flight is { } stairs)
        {
            var box = _kit.Pieces[stairs.Piece].Box;                         // a flight climbs from its +Z end to its -Z end
            var turned = new Basis(Vector3.Up, stairs.Turn);
            foot = stairs.At + turned * new Vector3(0, 0, box.End.Z + 0.4f);
            top = stairs.At + turned * new Vector3(0, Kit.Storey, box.Position.Z + 0.09f);
            float nearest = float.MaxValue;
            foreach (var placed in kitPlan.Pieces)      // step off onto the nearest piece of the upper floor
                if (_kit.Pieces[placed.Piece].Name.StartsWith("floor_") && Mathf.Abs(placed.At.Y - top.Y) < 0.1f && placed.At.DistanceSquaredTo(top) < nearest)
                { nearest = placed.At.DistanceSquaredTo(top); upstairs = placed.At; }
        }
        return new Spots(
            Street: World(way.At + outward * 4.5f) with { Y = 0 },
            Doorstep: World(way.At + outward * 1.2f) with { Y = 0 },
            Hall: World(way.At - outward * 0.6f),
            Room: World(room),
            StairFoot: World(foot),
            StairTop: World(top),
            Upstairs: World(upstairs),
            BehindBackWall: World(new Vector3(room.X, 0, kitPlan.Back - 3)) with { Y = 0 },
            Middle: found.Middle);
    }

    /// <summary>Windows: a few lit by day, most in the evening, hardly any in the small hours.</summary>
    /// <summary>The builder's hand over a house that is going up: the marked places for the piece in hand glow, and the piece is shown on the house's own grid as it would stand. No house: neither.</summary>
    public void InHand(Point? site, string? piece, Laid? held, bool fits)
    {
        if (site != _handAt || piece != _handPiece) { _handAt = site; _handPiece = piece; Pale(_paleFrom); }
        if (held is not { } hand || _pale.FindIndex(s => s.At == site) is not (>= 0 and var i) || _kit.Lay(new[] { hand }) is not { Length: > 0 } laid) { if (_handShown != null) _handShown.Visible = false; return; }
        if (_handShown == null) { _handMesh = Another(); _handShown = new MultiMeshInstance3D { Multimesh = _handMesh, ExtraCullMargin = Rise.Most, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(_handShown); }
        _handShown.Visible = true; _handShown.MaterialOverride = fits ? _handFits ??= Through(Chalk(new(0.62f, 0.5f, 0.28f, 0.75f))) : _handNot ??= Through(Chalk(new(0.95f, 0.22f, 0.14f, 0.6f))); ((ShaderMaterial)_handShown.MaterialOverride).RenderPriority = 2; Stand(_handMesh!, _pale[i], laid[0]);
    }
    Point? _handAt; string? _handPiece; MultiMesh? _handMesh; MultiMeshInstance3D? _handShown; ShaderMaterial? _nextLook, _handFits, _handNot; static readonly Color Brightest = new(0.55f, 1f, 0.45f, 0.95f);
    static MultiMesh Another() => new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, InstanceCount = 1 };
    void Stand(MultiMesh mm, (Transform3D Xf, float Seed, float Size, Placed[] Pieces, Point At, int Next) site, Placed p)
    {
        mm.Mesh = _kit.Pieces[p.Piece].Mesh; var m = site.Xf.Basis; var o = site.Xf.Origin;
        mm.Buffer = new float[] { m.X.X, m.Y.X, m.Z.X, o.X, m.X.Y, m.Y.Y, m.Z.Y, o.Y, m.X.Z, m.Y.Z, m.Z.Z, o.Z, site.Seed, site.Size, Kit.AllBuilt, 2, p.At.X, p.At.Y, p.At.Z, p.Turn };
    }
    // Seen through the walls that already stand: a floor upstairs or a back wall is hidden from the street otherwise.
    static ShaderMaterial Through(ShaderMaterial look) { look.Shader = new Shader { Code = look.Shader.Code.Replace("render_mode ", "render_mode depth_test_disabled, ") }; look.RenderPriority = 1; return look; }
    ShaderMaterial Chalk(Color colour) { var look = new ShaderMaterial { Shader = _kit.Ghost.Shader }; look.SetShaderParameter("tex", _kit.Ghost.GetShaderParameter("tex")); look.SetShaderParameter("ghost", colour); return look; }

    /// <summary>The marked pieces of the building sites near the eye, nearest first, each as its own pale shape.</summary>
    void Pale(Vector3 eye)
    {
        _paleFrom = eye; int n = 0;
        foreach (var site in _pale.Where(s => s.Xf.Origin.DistanceTo(eye) < PaleWithin).OrderBy(s => s.Xf.Origin.DistanceSquaredTo(eye)))
            for (int k = 0; k < site.Pieces.Length; k++)
            {
                if (n >= PaleAtMost) break; var p = site.Pieces[k];
                if (n == _paleAt.Count)
                {
                    var mesh = Another();
                    var at = new MultiMeshInstance3D { Multimesh = mesh, ExtraCullMargin = Rise.Most, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(at); _paleAt.Add((mesh, at));
                }
                var (mm, node) = _paleAt[n++]; node.Visible = true; Stand(mm, site, p);
                bool glows = site.Next >= 0 && k >= site.Next && site.At == _handAt && _handPiece is { } held && Raising.InMenu(_kit.Pieces[p.Piece].Name) == Raising.InMenu(held); node.MaterialOverride = glows ? _nextLook ??= Through(Chalk(Brightest)) : _paleLook ??= Chalk(Chalked);
            }
        for (; n < _paleAt.Count; n++) _paleAt[n].At.Visible = false;
    }

    public void SetTime(float hour, float day)
    {
        // When the hour comes to the next piece of a day's building anywhere, the homes are laid afresh.
        _hour = hour; int left = 0; foreach (var h in _town) if (h.Today > 0) left += h.StillToGoUp(hour); if (left != _toGoUp) { _toGoUp = left; _changed = true; }
        float evening = Pal.Smooth(16, 18.5f, hour) * (1 - Pal.Smooth(21.5f, 23.5f, hour)), morning = Pal.Smooth(4.5f, 6, hour) * (1 - Pal.Smooth(7.5f, 9, hour));
        float share = Mathf.Max(0.1f, Mathf.Max(evening * 0.92f, Mathf.Max(morning * 0.6f, day * 0.3f)));
        _kit.SetWindows(share, Mathf.Lerp(2.6f, 1.2f, day));
    }
}
