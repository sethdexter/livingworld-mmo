using Godot;
using LivingWorld.Sim;
using System.Collections.Generic;
namespace LivingWorld.View;

/// <summary>
/// Draws every visible person each frame as one batch per kind of body. Nobody has a name over their head:
/// you tell people apart by size, shape, clothes and what they are doing.
/// </summary>
public partial class Crowd : Node3D
{
    const int Stride = 20;      // 12 floats of transform, 4 of colour and 4 of movement for each body

    sealed class Kind
    {
        readonly MultiMesh _mm;
        float[] _buffer;
        int _room;
        bool _shown;
        public int Count;

        public Kind(Node parent, Mesh mesh, Material material, int room)
        {
            _room = room;
            _buffer = new float[room * Stride];
            // People are everywhere, so the batch is told its bounds rather than left to work them out from ten thousand bodies a frame.
            var everywhere = new Aabb(new Vector3(-40000, -50, -40000), new Vector3(80000, 300, 80000));
            _mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = room, VisibleInstanceCount = 0, CustomAabb = everywhere };
            parent.AddChild(new MultiMeshInstance3D { Multimesh = _mm, MaterialOverride = material, CustomAabb = everywhere });
        }

        /// <param name="move">Where they are in their stride, how long it is, and how far the right and left arms are raised.</param>
        public void Put(in Basis m, Vector3 at, Color tint, Vector4 move = default)
        {
            if (Count >= _room) System.Array.Resize(ref _buffer, (_room *= 2) * Stride);     // a bigger crowd than this batch has held before
            int k = Count++ * Stride;
            var b = _buffer;
            b[k] = m.X.X; b[k + 1] = m.Y.X; b[k + 2] = m.Z.X; b[k + 3] = at.X;
            b[k + 4] = m.X.Y; b[k + 5] = m.Y.Y; b[k + 6] = m.Z.Y; b[k + 7] = at.Y;
            b[k + 8] = m.X.Z; b[k + 9] = m.Y.Z; b[k + 10] = m.Z.Z; b[k + 11] = at.Z;
            b[k + 12] = tint.R; b[k + 13] = tint.G; b[k + 14] = tint.B; b[k + 15] = 1;
            b[k + 16] = move.X; b[k + 17] = move.Y; b[k + 18] = move.Z; b[k + 19] = move.W;
        }

        /// <summary>Sends this frame's bodies to the graphics card. A batch with nobody in it sends nothing.</summary>
        public void Upload()
        {
            if (Count == 0)
            {
                if (_shown) { _mm.VisibleInstanceCount = 0; _shown = false; }
                return;
            }
            if (_mm.InstanceCount != _room) _mm.InstanceCount = _room;
            _mm.Buffer = _buffer;
            _mm.VisibleInstanceCount = Count;
            _shown = true;
        }
    }

    Kind _men = null!, _women = null!, _workers = null!, _guards = null!, _trolls = null!, _warriors = null!, _carts = null!;
    Kind[] _kinds = System.Array.Empty<Kind>();
    MeshInstance3D _ring = null!;

    /// <summary>Who was drawn last frame and where, for picking someone with the mouse.</summary>
    public readonly List<int> SeenIds = new();
    public readonly List<Vector3> SeenAt = new();
    public Vector3? FollowAt;
    public bool FollowIndoors;

    static readonly Color[] Cloth =
    {
        new(0.46f, 0.37f, 0.28f), new(0.37f, 0.34f, 0.31f), new(0.32f, 0.38f, 0.28f), new(0.48f, 0.28f, 0.24f), new(0.28f, 0.32f, 0.42f),
        new(0.53f, 0.47f, 0.36f), new(0.4f, 0.29f, 0.36f), new(0.27f, 0.25f, 0.24f), new(0.46f, 0.41f, 0.26f), new(0.35f, 0.3f, 0.25f),
    };
    static readonly Color[] TrollSkins = { new(1, 1, 1), new(0.9f, 0.93f, 1f), new(1.08f, 1.03f, 0.96f), new(0.92f, 0.98f, 0.93f) };
    static readonly Color[] Plain = { new(1, 1, 1), new(0.9f, 0.88f, 0.85f), new(0.82f, 0.82f, 0.86f) };
    static readonly Color[] Livery = { new(0.52f, 0.17f, 0.15f), new(0.47f, 0.16f, 0.17f), new(0.55f, 0.21f, 0.15f) };

    public override void _Ready()
    {
        var scenery = GetParent().GetNode<Scenery>("Scenery");
        Kind People(string name, float clothGain, int room) { var figure = Figures.Load(name, clothGain); return new Kind(this, figure.Mesh, figure.Material, room); }
        _men = People("townsman", ClothGain, 4096);
        _women = People("townswoman", ClothGain, 4096);
        _workers = People("builder", ClothGain, 2048);
        _guards = People("guard", ClothGain, 512);
        _trolls = People("troll", 1, 512);
        _warriors = People("troll_warrior", 1, 512);
        _carts = new Kind(this, Cart(), scenery.Solid(0.85f), 256);
        _kinds = new[] { _men, _women, _workers, _guards, _trolls, _warriors, _carts };

        _ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.78f, OuterRadius = 0.95f, Rings = 24, RingSegments = 6 },
            MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1f, 0.78f, 0.4f) },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
        };
        AddChild(_ring);
    }

    /// <summary>Clothes are painted grey in the art and take each person's colour, which this brightens.</summary>
    public const float ClothGain = 2.1f;

    // ---- bodies ----

    /// <summary>A covered wagon behind an ox, facing +X.</summary>
    static Mesh Cart()
    {
        var b = new MeshBuilder();
        var ox = new Color(0.3f, 0.23f, 0.17f);
        b.Box(new Vector3(2.7f, 0.55f, 0), new Vector3(1.9f, 0.9f, 0.8f), ox);
        b.Box(new Vector3(3.8f, 0.85f, 0), new Vector3(0.55f, 0.5f, 0.5f), ox.Mul(0.9f));
        foreach (float x in new[] { 2.0f, 3.4f }) foreach (float z in new[] { -0.28f, 0.28f }) b.Box(new Vector3(x, 0, z), new Vector3(0.2f, 0.6f, 0.2f), ox.Mul(0.8f));
        b.Box(new Vector3(1.35f, 0.75f, 0), new Vector3(1.0f, 0.1f, 0.1f), Pal.Wood);                    // shaft
        b.Box(new Vector3(-0.3f, 0.6f, 0), new Vector3(3.2f, 0.36f, 1.7f), Pal.Wood);
        foreach (float x in new[] { -1.3f, 0.7f }) foreach (float z in new[] { -0.95f, 0.95f }) b.Box(new Vector3(x, 0, z), new Vector3(1.1f, 1.1f, 0.14f), Pal.Timber, 0.75f);
        b.Xf = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(-0.5f, 0.96f, 0));
        b.Roof(Vector3.Zero, 1.8f, 2.7f, 1.35f, Pal.Canvas, Pal.Canvas.Mul(0.5f));
        b.Xf = Transform3D.Identity;
        b.Box(new Vector3(1.05f, 0.96f, 0.3f), new Vector3(0.36f, 0.8f, 0.4f), new Color(0.26f, 0.22f, 0.2f));     // the carter
        return b.Build();
    }

    static Basis Stand(float facing, float scale, float lean)
    {
        var b = new Basis(Vector3.Up, facing);
        if (lean != 0) b *= new Basis(Vector3.Back, -lean);
        return new Basis(b.X * scale, b.Y * scale, b.Z * scale);
    }

    static Basis Lying(float facing, float scale)
    {
        float c = Mathf.Cos(facing) * scale, s = Mathf.Sin(facing) * scale;
        return new Basis(new Vector3(0, scale, 0), new Vector3(-c, 0, s), new Vector3(s, 0, c));
    }

    Kind KindOf(Look look, Job job, uint h, out float scale, out Color tint)
    {
        switch (look)
        {
            case Look.Guard: scale = 1.03f; tint = Livery[h % 3]; return _guards;
            case Look.Troll: scale = 0.9f + (h >> 4 & 15) / 60f; tint = TrollSkins[h % 4]; return _trolls;
            case Look.TrollWarrior: scale = 1f + (h >> 4 & 15) / 50f; tint = TrollSkins[h % 4]; return _warriors;
            case Look.Carter: scale = 1; tint = Plain[h % 3]; return _carts;
            case Look.Child: scale = 0.62f; tint = Cloth[h % Cloth.Length]; return (h >> 9 & 1) == 0 ? _men : _women;
            default:
                scale = 0.94f + (h >> 4 & 15) / 120f; tint = Cloth[h % Cloth.Length];
                // Those who work with their hands carry a tool and wear an apron.
                if (job is Job.Builder or Job.Smith or Job.Woodcutter or Job.Miner) return _workers;
                return (h >> 9 & 1) == 0 ? _men : _women;
        }
    }

    bool IsTroll(Kind kind) => kind == _trolls || kind == _warriors;

    /// <summary>People are drawn larger from far off so they can still be seen. Trolls are big already, so they grow half as much.</summary>
    float Grown(Kind kind, float grow) => IsTroll(kind) ? 1 + (grow - 1) * 0.5f : grow;

    /// <summary>Draws one moment: <paramref name="part"/> of the way through the frame's hour.</summary>
    public void Draw(Frame frame, double part, double time, float grow, int follow)
    {
        foreach (var batch in _kinds) batch.Count = 0;
        SeenIds.Clear(); SeenAt.Clear();
        FollowAt = null; FollowIndoors = false;
        float tm = (float)time;
        var walkers = frame.Walkers;
        for (int i = 0; i < frame.Count; i++)
        {
            ref readonly Walker w = ref walkers[i];
            bool seen = w.At(part, out var where, out double facing, out bool moving);
            var at = Main.V(where, 0.02f);
            if (w.Id == follow) { FollowAt = at; FollowIndoors = !seen; }
            if (!seen) continue;

            var kind = KindOf(w.Look, w.Job, Pal.Hash((uint)w.Id), out float scale, out var tint);
            scale *= Grown(kind, grow);
            // Everyone is at their own point in their stride. Kept within one turn, so it stays exact however long the game runs.
            double offset = w.Id * 1.618 % Mathf.Tau;
            float Turn(double rate) => (float)((time * rate + offset) % Mathf.Tau);
            float phase = (float)offset, face = (float)facing;
            if (part >= w.FallsAt) kind.Put(Lying(face + phase, scale), at + new Vector3(0, 0.22f * scale, 0), tint);
            else
            {
                float lean = 0, hop = 0;
                var move = new Vector4(0, 0, 0, 0);
                if (kind == _carts) { }
                else if (moving)
                {
                    float stride = Turn(IsTroll(kind) ? 5.5 : 8);
                    hop = Mathf.Abs(Mathf.Cos(stride)) * 0.05f * scale; lean = 0.05f;
                    move = new Vector4(stride, 1, 0, 0);
                }
                else if (w.Fights && part >= w.Stop)
                {
                    float blow = Turn(6.5), swing = Mathf.Sin(blow);
                    at += new Vector3(Mathf.Cos(face), 0, -Mathf.Sin(face)) * (0.35f * swing * scale);
                    lean = 0.08f + 0.16f * Mathf.Max(0, swing);
                    move = new Vector4(blow, 0.35f, 1.5f + 1.0f * swing, 0.3f);      // the weapon arm comes up and down
                }
                else if (w.Works && kind != _guards && !IsTroll(kind))
                {
                    float swing = Mathf.Sin(Turn(2.6));
                    lean = 0.16f * Mathf.Max(0, -swing);
                    move = new Vector4(0, 0, 0.9f + 0.9f * swing, kind == _workers ? 0 : 0.5f + 0.5f * swing);
                }
                kind.Put(Stand(face, scale, lean), at + new Vector3(0, hop, 0), tint, move);
            }
            SeenIds.Add(w.Id); SeenAt.Add(at);
        }
        foreach (var body in frame.Bodies)
        {
            var kind = KindOf(body.Look, Job.None, 7, out float scale, out var tint);
            scale *= Grown(kind, grow);
            kind.Put(Lying(body.Facing, scale), Main.V(body.At, 0.02f + 0.22f * scale), tint.Mul(0.8f));
        }
        foreach (var batch in _kinds) batch.Upload();

        _ring.Visible = FollowAt != null;
        if (FollowAt is { } ringAt)
        {
            float pulse = 1 + 0.06f * Mathf.Sin(tm * 3);
            _ring.Transform = new Transform3D(Basis.Identity.Scaled(Vector3.One * (FollowIndoors ? 6f : 1.1f * grow) * pulse), new Vector3(ringAt.X, 0.15f, ringAt.Z));
        }
    }
}
