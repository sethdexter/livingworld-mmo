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
    const float SightHole = 1.6f;

    struct Home
    {
        public KitPlan Plan;
        public Transform3D Xf;
        public Vector3 Middle;
        public float Seed, LightsAt;
        /// <summary>How many of the plan's pieces are up.</summary>
        public int Built;
        public bool Near, Wanted;
        public readonly bool Finished => Built == Plan.Pieces.Length;
    }

    Kit _kit = null!;
    /// <summary>The building kit, for anything else that builds with it.</summary>
    public Kit Kit => _kit;
    KitPlan _long = null!, _inn = null!, _shop = null!;
    /// <summary>The plans a plot can get, each with its share: toward the edge of town, and in the streets nearer the market.</summary>
    (KitPlan Plan, float Share)[] _cottages = Array.Empty<(KitPlan, float)>(), _townHouses = Array.Empty<(KitPlan, float)>();
    readonly Dictionary<KitPlan, (KitBatch Far, KitBatch Whole)> _plans = new();
    KitBatch[] _pieces = Array.Empty<KitBatch>();
    Home[] _homes = Array.Empty<Home>();
    int _count;
    byte[] _stages = Array.Empty<byte>(), _work = Array.Empty<byte>();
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

    public override void _Ready()
    {
        _kit = Kit.Load();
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
        foreach (var plan in _kit.Plans.Values) _plans[plan] = (new KitBatch(this, plan.Far), new KitBatch(this, plan.Whole));
        _pieces = new KitBatch[_kit.Pieces.Count];
        for (int i = 0; i < _pieces.Length; i++) _pieces[i] = new KitBatch(this, _kit.Pieces[i].Mesh);
    }

    /// <summary>
    /// Which plan stands on a plot. Shops and slate-roofed houses near the market, thatched cottages toward the edge,
    /// and among the houses some with a wing, a hipped roof, a turret or stairs up the outside.
    /// </summary>
    KitPlan PlanOf(Plot plot, uint hash)
    {
        float edge = ((float)plot.StreetRadius - 130) / 250f;
        if (Pal.Unit(hash >> 12) < Mathf.Clamp(edge, 0.05f, 0.9f)) return Pick(_cottages, Pal.Unit(Pal.Hash(hash ^ 0x51ed270bu)));
        if (Pal.Unit(hash >> 4) < Mathf.Clamp(0.3f - edge * 0.5f, 0.04f, 0.3f)) return _shop;
        return Pick(_townHouses, Pal.Unit(Pal.Hash(hash ^ 0xa3c59ac3u)));
    }

    static KitPlan Pick((KitPlan Plan, float Share)[] among, float unit)
    {
        float left = unit * among.Sum(a => a.Share);
        foreach (var (plan, share) in among) { if (left < share) return plan; left -= share; }
        return among[^1].Plan;
    }

    /// <summary>Where a plan stands on a plot: its front toward the street, and moved as the plan asks so a wing or a side stair fits.</summary>
    static Transform3D Stand(Plot plot, KitPlan plan) =>
        new Transform3D(new Basis(Vector3.Up, (float)plot.Facing + Mathf.Pi / 2), Main.V(plot.At, Footing)).TranslatedLocal(plan.Shift);      // the kit's front door faces +Z; ours faces the street

    /// <summary>Takes the hour's news of which houses were started, worked on, finished, moved into or burnt.</summary>
    public void Take(Frame f)
    {
        if (f.HouseStages.AsSpan().SequenceEqual(_stages) && f.HouseWork.AsSpan().SequenceEqual(_work) && f.HouseLived.AsSpan().SequenceEqual(_lived)) return;
        _stages = f.HouseStages; _work = f.HouseWork; _lived = f.HouseLived;
        _changed = true;
    }

    void Lay()
    {
        var was = new Dictionary<Vector3, bool>(_count);
        for (int i = 0; i < _count; i++) was[_homes[i].Middle] = _homes[i].Near;
        int most = _stages.Length + TownPlan.InnPlots + TownPlan.Landmarks.Length;
        if (_homes.Length < most) _homes = new Home[most + 256];
        _count = 0; BeingBuilt = 0;

        void Add(Plot plot, KitPlan plan, uint hash, int built, float lightsAt)
        {
            var xf = Stand(plot, plan);
            var middle = xf.Origin + new Vector3(0, 4, 0);
            _homes[_count++] = new Home
            {
                Plan = plan, Xf = xf, Middle = middle, Seed = hash % Wonk.Seeds, LightsAt = lightsAt, Built = built,
                Near = was.TryGetValue(middle, out bool near) && near,
            };
        }

        for (int i = 0; i < TownPlan.InnPlots; i++)       // inns and alehouses stand round the market and are always lit
        {
            if (TownPlan.LandmarkAt(TownPlan.Plots[i].At) != null) continue;        // the chapel stands where two of them would
            Add(TownPlan.Plots[i], i % 2 == 0 ? _inn : _long, Pal.Hash((uint)i + 9000), (i % 2 == 0 ? _inn : _long).Pieces.Length, 0);
        }
        for (int i = 0; i < _stages.Length; i++)
        {
            float done = (_stages[i] + _work[i] / 255f) / House.Finished;
            if (done <= 0) continue;
            var plot = TownPlan.Plots[(i + TownPlan.InnPlots) % TownPlan.Plots.Length];
            if (TownPlan.LandmarkAt(plot.At) != null) continue;
            uint hash = Pal.Hash((uint)i);
            var plan = PlanOf(plot, hash);
            int built = _stages[i] >= House.Finished ? plan.Pieces.Length : Math.Clamp((int)(done * plan.Pieces.Length), 1, plan.Pieces.Length - 1);
            if (built < plan.Pieces.Length) BeingBuilt++;
            // A steady number for each home, so the same windows go dark first each night.
            Add(plot, plan, hash, built, built == plan.Pieces.Length && _lived[i] ? 0.03f + 0.97f * Pal.Unit(hash >> 8) : 2);
        }
        // The town's own buildings stand from the first day: the market hall, the chapel, towers, waystations, mills and barns.
        for (int i = 0; i < TownPlan.Landmarks.Length; i++)
        {
            var mark = TownPlan.Landmarks[i];
            if (!_kit.Plans.TryGetValue(mark.Plan, out var plan)) continue;      // an older kit without it still makes a town
            Add(new Plot(mark.At, mark.Facing, 0), plan, Pal.Hash((uint)i + 70000), plan.Pieces.Length, mark.Lit ? 0 : 2);
        }
    }

    /// <summary>
    /// Says where the player's feet are, or null when nobody walks the town. Houses near the player become solid,
    /// the one the player is in has its walls lowered, and a hole opens in whatever hides the player from the camera.
    /// </summary>
    public void SetPlayer(Vector3? feet)
    {
        _player = feet;
        _kit.SetSight(feet is { } at ? new Vector4(at.X, at.Y + 1, at.Z, SightHole) : new Vector4(0, 0, 0, 0));
    }

    /// <summary>How many of the town's plots have a house on them or going up, counting from the first plot.</summary>
    public int PlotsInUse => _stages.Length + TownPlan.InnPlots;

    /// <summary>The house the player is standing in, or -1.</summary>
    public int Inside { get; private set; } = -1;
    public int SolidCount => _solid.Count;

    /// <summary>Call every frame. Chooses which houses are close enough to draw in full, and redraws when that changes.</summary>
    public void Look(Camera3D camera, float delta)
    {
        var size = GetViewport().GetVisibleRect().Size;
        float up = Mathf.Tan(Mathf.DegToRad(camera.Fov) / 2);
        var lens = new Vector2(up * size.X / Mathf.Max(1, size.Y), up);
        var where = camera.GlobalTransform;
        bool redraw = _changed, laid = _changed;
        if (_changed)
        {
            Lay(); _changed = false;
            _cutHome = -1;      // the houses were counted afresh: find the lowered one again by where it stands
            if (_cutAt is { } at) for (int i = 0; i < _count; i++) if (_homes[i].Middle == at) { _cutHome = i; break; }
            if (_cutHome < 0) _cutAt = null;
        }
        redraw |= Cutaway(delta);
        if (laid || where != _camera || lens != _lens) { _camera = where; _lens = lens; redraw |= Choose(where, lens); }
        if (redraw) Draw();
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
            triangles += home.Plan.TrianglesBuilt[home.Built];
        }
        if (triangles > TriangleBudget)
        {
            _wanted.Sort();
            triangles = 0;
            foreach (var (_, i) in _wanted)
            {
                int more = _homes[i].Plan.TrianglesBuilt[_homes[i].Built];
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
        foreach (var (far, whole) in _plans.Values) { far.Clear(); whole.Clear(); }
        foreach (var batch in _pieces) batch.Clear();
        for (int i = 0; i < _count; i++)
        {
            ref var home = ref _homes[i];
            var plan = home.Plan;
            var (far, whole) = _plans[plan];
            // The stand-in is always in its batch. While the house is drawn in full it folds away to nothing.
            far.Put(home.Xf, home.Seed, plan.Size, home.Near ? -1 : plan.HeightBuilt[home.Built], home.LightsAt);
            if (!home.Near) continue;
            float upTo = i == _cutHome ? _cut : Kit.AllBuilt;
            if (home.Finished)
            {
                whole.Put(home.Xf, home.Seed, plan.Size, upTo, home.LightsAt);
                foreach (var round in plan.Spinners) _pieces[round.Piece].Put(home.Xf, home.Seed, plan.Size, upTo, home.LightsAt, round.At, round.Turn + Kit.Spinning);
                continue;
            }
            for (int k = 0; k < home.Built; k++)
            {
                var piece = plan.Pieces[k];
                _pieces[piece.Piece].Put(home.Xf, home.Seed, plan.Size, upTo, home.LightsAt, piece.At, piece.Turn + (_kit.Pieces[piece.Piece].Spins ? Kit.Spinning : 0));
            }
        }
        foreach (var (far, whole) in _plans.Values) { far.Upload(); whole.Upload(); }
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
                bool stale = !_solid.TryGetValue(home.Middle, out var have) || have.Built != home.Built;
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
            _solid[build.Middle] = (Solid(build), build.Built);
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
        List<Vector3> walls = new(plan.TrianglesBuilt[home.Built] * 3), steps = new();
        for (int k = 0; k < home.Built; k++)
        {
            var placed = plan.Pieces[k];
            var piece = _kit.Pieces[placed.Piece];
            if (!piece.Solid || placed.Stage == KitStage.Roof) continue;      // nobody can reach the roof, and doors swing aside
            Kit.Corners(piece.Steps ? steps : walls, piece, placed.At, placed.Turn, wonk, home.Xf);
        }
        if (home.Finished)
            foreach (var placed in plan.Furnish) Kit.Corners(walls, _kit.Pieces[placed.Piece], placed.At, placed.Turn, wonk, home.Xf);
        var body = Kit.Touchable(walls, steps);
        AddChild(body);
        if (home.Finished && Ladders != null)       // a ladder in a house still going up may have no floor at its top yet
        {
            var ladders = new List<Ladder>();
            foreach (var placed in plan.Pieces)
                if (_kit.Pieces[placed.Piece].Ladder) ladders.Add(Kit.Climb(_kit.Pieces[placed.Piece], placed.At, placed.Turn, wonk, home.Xf));
            Ladders.Keep(body, ladders);
        }
        return body;
    }

    static Wonk Bend(in Home home) => new((int)home.Seed, home.Plan.HalfX, home.Plan.Storeys * Kit.Storey);

    /// <summary>Places in and around one finished house of a plan, for the self-test and the screenshots to walk to.</summary>
    public readonly record struct Spots(Vector3 Street, Vector3 Doorstep, Vector3 Hall, Vector3 Room, Vector3 StairFoot, Vector3 StairTop, Vector3 Upstairs, Vector3 BehindBackWall, Vector3 Middle);

    /// <summary>The nearest finished house of a plan to a place, or -1 if the town has none.</summary>
    int Nearest(string plan, Vector3 near)
    {
        int best = -1;
        float bestFar = float.MaxValue;
        for (int i = 0; i < _count; i++)
        {
            ref var home = ref _homes[i];
            if (home.Plan.Name != plan || !home.Finished) continue;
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
    public Spots? Visit(string plan, Vector3 near)
    {
        int best = Nearest(plan, near);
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
        var room = way.At - outward;                                         // the middle of the cell behind the door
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
    public void SetTime(float hour, float day)
    {
        float evening = Pal.Smooth(16, 18.5f, hour) * (1 - Pal.Smooth(21.5f, 23.5f, hour)), morning = Pal.Smooth(4.5f, 6, hour) * (1 - Pal.Smooth(7.5f, 9, hour));
        float share = Mathf.Max(0.1f, Mathf.Max(evening * 0.92f, Mathf.Max(morning * 0.6f, day * 0.3f)));
        _kit.SetWindows(share, Mathf.Lerp(2.6f, 1.2f, day));
    }
}
