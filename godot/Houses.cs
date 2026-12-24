using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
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
    const float ScreenMargin = 10, Footing = 0.16f;
    const int Stride = 20;      // 12 floats of transform, 4 for the building and 4 for the piece's place in it

    /// <summary>One mesh drawn many times, each time with its own building and place.</summary>
    sealed class Batch
    {
        readonly MultiMesh _mm;
        float[] _buffer = new float[64 * Stride];
        int _count, _room;
        bool _shown;

        public Batch(Node parent, Mesh mesh)
        {
            _mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh };
            parent.AddChild(new MultiMeshInstance3D { Multimesh = _mm, ExtraCullMargin = 4 });
        }

        public void Clear() => _count = 0;

        public void Put(in Transform3D xf, float seed, float size, float built, float lightsAt, Vector3 place = default, float turn = 0)
        {
            if ((_count + 1) * Stride > _buffer.Length) Array.Resize(ref _buffer, _buffer.Length * 2);
            int k = _count++ * Stride;
            var b = _buffer; var m = xf.Basis; var at = xf.Origin;
            b[k] = m.X.X; b[k + 1] = m.Y.X; b[k + 2] = m.Z.X; b[k + 3] = at.X;
            b[k + 4] = m.X.Y; b[k + 5] = m.Y.Y; b[k + 6] = m.Z.Y; b[k + 7] = at.Y;
            b[k + 8] = m.X.Z; b[k + 9] = m.Y.Z; b[k + 10] = m.Z.Z; b[k + 11] = at.Z;
            b[k + 12] = seed; b[k + 13] = size; b[k + 14] = built; b[k + 15] = lightsAt;
            b[k + 16] = place.X; b[k + 17] = place.Y; b[k + 18] = place.Z; b[k + 19] = turn;
        }

        public void Upload()
        {
            if (_count == 0)
            {
                if (_shown) { _mm.VisibleInstanceCount = 0; _shown = false; }
                return;
            }
            int room = _buffer.Length / Stride;
            if (_room != room) _mm.InstanceCount = _room = room;
            _mm.Buffer = _buffer;
            _mm.VisibleInstanceCount = _count;
            _shown = true;
        }
    }

    struct Home
    {
        public KitPlan Plan;
        public Transform3D Xf;
        public Vector3 Middle;
        public float Seed, LightsAt;
        /// <summary>How many of the plan's pieces are up.</summary>
        public int Built;
        public bool Near;
        public readonly bool Finished => Built == Plan.Pieces.Length;
    }

    Kit _kit = null!;
    KitPlan _cottage = null!, _small = null!, _long = null!, _inn = null!, _shop = null!, _brick = null!;
    readonly Dictionary<KitPlan, (Batch Far, Batch Whole)> _plans = new();
    Batch[] _pieces = Array.Empty<Batch>();
    Home[] _homes = Array.Empty<Home>();
    int _count;
    byte[] _stages = Array.Empty<byte>(), _work = Array.Empty<byte>();
    bool[] _lived = Array.Empty<bool>();
    bool _changed = true;
    Transform3D _camera;
    Vector2 _lens;

    /// <summary>How many houses are drawn in full and how many triangles that is, for the self-test and for tuning.</summary>
    public int NearCount { get; private set; }
    public int NearTriangles { get; private set; }
    public int BeingBuilt { get; private set; }

    public override void _Ready()
    {
        _kit = Kit.Load();
        _cottage = _kit.Plans["cottage"]; _small = _kit.Plans["house_small"]; _long = _kit.Plans["house_long"]; _inn = _kit.Plans["inn"];
        _shop = _kit.Plans["shop"]; _brick = _kit.Plans["house_brick"];
        foreach (var plan in _kit.Plans.Values) _plans[plan] = (new Batch(this, plan.Far), new Batch(this, plan.Whole));
        _pieces = new Batch[_kit.Pieces.Count];
        for (int i = 0; i < _pieces.Length; i++) _pieces[i] = new Batch(this, _kit.Pieces[i].Mesh);
    }

    /// <summary>Which plan stands on a plot. Shops and tall slate-roofed houses near the market, thatched cottages toward the edge.</summary>
    KitPlan PlanOf(Plot plot, uint hash)
    {
        float edge = ((float)plot.StreetRadius - 130) / 250f;
        if (Pal.Unit(hash >> 12) < Mathf.Clamp(edge, 0.05f, 0.9f)) return _cottage;
        float pick = Pal.Unit(hash >> 4);
        if (pick < Mathf.Clamp(0.3f - edge * 0.5f, 0.04f, 0.3f)) return _shop;
        return pick < 0.5f ? _small : pick < 0.8f ? _long : _brick;
    }

    static Transform3D Stand(Plot plot) =>
        new(new Basis(Vector3.Up, (float)plot.Facing + Mathf.Pi / 2), Main.V(plot.At, Footing));      // the kit's front door faces +Z; ours faces the street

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
        if (_homes.Length < _stages.Length + TownPlan.InnPlots) _homes = new Home[_stages.Length + TownPlan.InnPlots + 256];
        _count = 0; BeingBuilt = 0;

        void Add(Plot plot, KitPlan plan, uint hash, int built, float lightsAt)
        {
            var xf = Stand(plot);
            var middle = xf.Origin + new Vector3(0, 4, 0);
            _homes[_count++] = new Home
            {
                Plan = plan, Xf = xf, Middle = middle, Seed = hash % Wonk.Seeds, LightsAt = lightsAt, Built = built,
                Near = was.TryGetValue(middle, out bool near) && near,
            };
        }

        for (int i = 0; i < TownPlan.InnPlots; i++)       // inns and alehouses stand round the market and are always lit
            Add(TownPlan.Plots[i], i % 2 == 0 ? _inn : _long, Pal.Hash((uint)i + 9000), (i % 2 == 0 ? _inn : _long).Pieces.Length, 0);
        for (int i = 0; i < _stages.Length; i++)
        {
            float done = (_stages[i] + _work[i] / 255f) / House.Finished;
            if (done <= 0) continue;
            var plot = TownPlan.Plots[(i + TownPlan.InnPlots) % TownPlan.Plots.Length];
            uint hash = Pal.Hash((uint)i);
            var plan = PlanOf(plot, hash);
            int built = _stages[i] >= House.Finished ? plan.Pieces.Length : Math.Clamp((int)(done * plan.Pieces.Length), 1, plan.Pieces.Length - 1);
            if (built < plan.Pieces.Length) BeingBuilt++;
            // A steady number for each home, so the same windows go dark first each night.
            Add(plot, plan, hash, built, built == plan.Pieces.Length && _lived[i] ? 0.03f + 0.97f * Pal.Unit(hash >> 8) : 2);
        }
    }

    /// <summary>Call every frame. Chooses which houses are close enough to draw in full, and redraws when that changes.</summary>
    public void Look(Camera3D camera)
    {
        var size = GetViewport().GetVisibleRect().Size;
        float up = Mathf.Tan(Mathf.DegToRad(camera.Fov) / 2);
        var lens = new Vector2(up * size.X / Mathf.Max(1, size.Y), up);
        var where = camera.GlobalTransform;
        if (!_changed && where == _camera && lens == _lens) return;
        _camera = where; _lens = lens;
        bool redraw = _changed;
        if (_changed) { Lay(); _changed = false; }

        var eye = where.AffineInverse();
        int near = 0, triangles = 0;
        for (int i = 0; i < _count; i++)
        {
            ref var home = ref _homes[i];
            var c = eye * home.Middle;
            float depth = -c.Z, reach = home.Near ? DetailDistance * 1.06f : DetailDistance, margin = home.Near ? ScreenMargin * 1.5f : ScreenMargin;
            bool show = c.LengthSquared() < reach * reach && depth > -margin
                && Mathf.Abs(c.X) < depth * lens.X + margin && Mathf.Abs(c.Y) < depth * lens.Y + margin
                && triangles + home.Plan.Triangles <= TriangleBudget;
            if (show) { near++; triangles += home.Plan.Triangles * home.Built / home.Plan.Pieces.Length; }
            if (show != home.Near) { home.Near = show; redraw = true; }
        }
        NearCount = near; NearTriangles = triangles;
        if (redraw) Draw();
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
            if (home.Finished) { whole.Put(home.Xf, home.Seed, plan.Size, Kit.AllBuilt, home.LightsAt); continue; }
            for (int k = 0; k < home.Built; k++)
            {
                var piece = plan.Pieces[k];
                _pieces[piece.Piece].Put(home.Xf, home.Seed, plan.Size, Kit.AllBuilt, home.LightsAt, piece.At, piece.Turn);
            }
        }
        foreach (var (far, whole) in _plans.Values) { far.Upload(); whole.Upload(); }
        foreach (var batch in _pieces) batch.Upload();
    }

    /// <summary>Windows: a few lit by day, most in the evening, hardly any in the small hours.</summary>
    public void SetTime(float hour, float day)
    {
        float evening = Pal.Smooth(16, 18.5f, hour) * (1 - Pal.Smooth(21.5f, 23.5f, hour)), morning = Pal.Smooth(4.5f, 6, hour) * (1 - Pal.Smooth(7.5f, 9, hour));
        float share = Mathf.Max(0.1f, Mathf.Max(evening * 0.92f, Mathf.Max(morning * 0.6f, day * 0.3f)));
        _kit.SetWindows(share, Mathf.Lerp(2.6f, 1.2f, day));
    }
}
