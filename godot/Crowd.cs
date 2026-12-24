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
    const int Stride = 16;      // 12 floats of transform and 4 of colour for each body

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
            _mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = room, VisibleInstanceCount = 0 };
            parent.AddChild(new MultiMeshInstance3D { Multimesh = _mm, MaterialOverride = material, CustomAabb = new Aabb(new Vector3(-40000, -50, -40000), new Vector3(80000, 300, 80000)) });
        }

        public void Put(in Basis m, Vector3 at, Color tint)
        {
            if (Count >= _room) System.Array.Resize(ref _buffer, (_room *= 2) * Stride);     // a bigger crowd than this batch has held before
            int k = Count++ * Stride;
            var b = _buffer;
            b[k] = m.X.X; b[k + 1] = m.Y.X; b[k + 2] = m.Z.X; b[k + 3] = at.X;
            b[k + 4] = m.X.Y; b[k + 5] = m.Y.Y; b[k + 6] = m.Z.Y; b[k + 7] = at.Y;
            b[k + 8] = m.X.Z; b[k + 9] = m.Y.Z; b[k + 10] = m.Z.Z; b[k + 11] = at.Z;
            b[k + 12] = tint.R; b[k + 13] = tint.G; b[k + 14] = tint.B; b[k + 15] = 1;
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

    Kind _folk = null!, _guards = null!, _trolls = null!, _warriors = null!, _carts = null!;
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

    public override void _Ready()
    {
        var scenery = GetParent().GetNode<Scenery>("Scenery");
        _folk = new Kind(this, Figure(false), scenery.Solid(0.85f, 0, new Color(0.56f, 0.42f, 0.34f)), 8192);
        _guards = new Kind(this, Figure(true), scenery.Solid(0.6f, 0, new Color(0.42f, 0.44f, 0.48f)), 512);
        _trolls = new Kind(this, Troll(false), scenery.Solid(0.9f, 0, new Color(0.45f, 0.33f, 0.22f)), 512);
        _warriors = new Kind(this, Troll(true), scenery.Solid(0.9f, 0, new Color(0.24f, 0.17f, 0.12f)), 512);
        _carts = new Kind(this, Cart(), scenery.Solid(0.85f), 256);

        _ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.78f, OuterRadius = 0.95f, Rings = 24, RingSegments = 6 },
            MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1f, 0.78f, 0.4f) },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
        };
        AddChild(_ring);
    }

    // ---- bodies ----

    /// <summary>A cloaked townsperson about 1.7 m tall, facing +X. Clothes take the tint; skin and steel do not.</summary>
    static Mesh Figure(bool guard)
    {
        var b = new MeshBuilder();
        var cloth = guard ? new Color(0.5f, 0.17f, 0.15f) : Pal.White;
        b.Lathe(Vector3.Zero, 6, cloth, (0.24f, 0), (0.3f, 0.55f), (0.25f, 1.0f), (0.31f, 1.3f), (0.12f, 1.42f));
        foreach (float z in new[] { -0.34f, 0.34f }) b.Box(new Vector3(0, 0.72f, z), new Vector3(0.17f, 0.6f, 0.14f), cloth.Mul(0.8f));
        if (!guard) b.Box(new Vector3(-0.04f, 1.6f, 0), new Vector3(0.33f, 0.12f, 0.33f), cloth.Mul(0.6f));     // a cap or hood
        b.Flag = 1;
        if (!guard) b.Lathe(new Vector3(0, 1.4f, 0), 6, Pal.White, (0, 0), (0.14f, 0.06f), (0.15f, 0.22f), (0, 0.3f));
        else
        {
            b.Lathe(new Vector3(0, 1.4f, 0), 6, Pal.White, (0, 0), (0.16f, 0.06f), (0.17f, 0.24f), (0, 0.36f));     // helmet
            b.Box(new Vector3(0.2f, 2.3f, 0.38f), new Vector3(0.1f, 0.4f, 0.1f), Pal.White, 0.2f);                     // spear point
            b.Flag = 0;
            b.Box(new Vector3(0.2f, 0, 0.38f), new Vector3(0.06f, 2.3f, 0.06f), Pal.Wood);
            b.Box(new Vector3(0.14f, 0.62f, -0.38f), new Vector3(0.09f, 0.7f, 0.55f), new Color(0.3f, 0.12f, 0.1f));
        }
        return b.Build();
    }

    /// <summary>
    /// A troll about 3 m tall, facing +X: slate-grey, broad across the shoulders and leaning forward, with arms that
    /// hang to its knees, tusks, and eyes that catch the light. Foragers carry crates on their backs; warriors wear
    /// the clan's woad over their shoulders and carry a club.
    /// </summary>
    static Mesh Troll(bool warrior)
    {
        var b = new MeshBuilder();
        var skin = new Color(0.23f, 0.25f, 0.29f);
        foreach (float z in new[] { -0.46f, 0.46f }) b.Lathe(new Vector3(0, 0, z), 5, skin.Mul(0.85f), (0.36f, 0), (0.3f, 0.6f), (0.38f, 1.1f));
        var lean = new Basis(Vector3.Back, -0.4f) * Basis.FromScale(new Vector3(0.86f, 1, 1.22f));
        b.Xf = new Transform3D(lean, new Vector3(0, 0.95f, 0));
        b.Lathe(Vector3.Zero, 7, skin, (0.62f, 0), (0.8f, 0.55f), (1.0f, 1.25f), (0.7f, 1.65f), (0, 1.8f));
        if (warrior) b.Lathe(new Vector3(0, 1.12f, 0), 7, new Color(0.21f, 0.3f, 0.29f), (1.06f, 0), (1.04f, 0.2f), (0.74f, 0.58f));       // woad
        b.Xf = new Transform3D(Basis.Identity, new Vector3(0.76f, 2.21f, 0));
        b.Lathe(Vector3.Zero, 6, skin.Mul(1.12f), (0.22f, 0), (0.44f, 0.22f), (0.4f, 0.6f), (0.16f, 0.82f), (0, 0.86f));                   // head
        foreach (float z in new[] { -0.13f, 0.13f }) b.Box(new Vector3(0.37f, 0.0f, z), new Vector3(0.1f, 0.3f, 0.1f), new Color(0.8f, 0.76f, 0.62f), 0.3f);     // tusks
        b.Ember = 1;
        foreach (float z in new[] { -0.19f, 0.19f }) b.Box(new Vector3(0.33f, 0.36f, z), new Vector3(0.12f, 0.09f, 0.11f), Pal.White);     // eyes
        b.Ember = 0;
        b.Xf = Transform3D.Identity;
        foreach (float z in new[] { -1.32f, 1.32f }) b.Lathe(new Vector3(0.62f, 0.45f, z), 5, skin.Mul(0.92f), (0.27f, 0), (0.2f, 0.4f), (0.24f, 1.2f), (0.31f, 1.75f), (0, 1.85f));
        b.Flag = 1;
        b.Xf = new Transform3D(Basis.FromScale(new Vector3(0.9f, 1, 1.25f)), new Vector3(0.05f, 0.7f, 0));
        b.Lathe(Vector3.Zero, 6, Pal.White, (0.7f, 0), (0.66f, 0.5f));                                      // hide kilt
        b.Xf = Transform3D.Identity;
        if (warrior) b.Lathe(new Vector3(0.8f, 0.3f, 1.38f), 5, Pal.White, (0.12f, 0), (0.14f, 1.2f), (0.34f, 1.7f), (0.3f, 2.5f), (0, 2.65f));
        else
        {
            b.Box(new Vector3(-0.5f, 1.7f, 0), new Vector3(0.75f, 0.65f, 1.25f), Pal.White);
            b.Box(new Vector3(-0.48f, 2.35f, 0.12f), new Vector3(0.65f, 0.55f, 0.8f), Pal.White);
        }
        return b.Build();
    }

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

    Kind KindOf(Look look, uint h, out float scale, out Color tint)
    {
        switch (look)
        {
            case Look.Guard: scale = 1.03f; tint = Plain[h % 3]; return _guards;
            case Look.Troll: scale = 0.9f + (h >> 4 & 15) / 60f; tint = TrollSkins[h % 4]; return _trolls;
            case Look.TrollWarrior: scale = 1f + (h >> 4 & 15) / 50f; tint = TrollSkins[h % 4]; return _warriors;
            case Look.Carter: scale = 1; tint = Plain[h % 3]; return _carts;
            case Look.Child: scale = 0.62f; tint = Cloth[h % Cloth.Length]; return _folk;
            default: scale = 0.94f + (h >> 4 & 15) / 120f; tint = Cloth[h % Cloth.Length]; return _folk;
        }
    }

    /// <summary>People are drawn larger from far off so they can still be seen. Trolls are big already, so they grow half as much.</summary>
    float Grown(Kind kind, float grow) => kind == _trolls || kind == _warriors ? 1 + (grow - 1) * 0.5f : grow;

    /// <summary>Draws one moment: <paramref name="part"/> of the way through the frame's hour.</summary>
    public void Draw(Frame frame, double part, double time, float grow, int follow)
    {
        _folk.Count = _guards.Count = _trolls.Count = _warriors.Count = _carts.Count = 0;
        SeenIds.Clear(); SeenAt.Clear();
        FollowAt = null; FollowIndoors = false;
        float tm = (float)time;
        var walkers = frame.Walkers;
        for (int i = 0; i < frame.Count; i++)
        {
            ref readonly Walker w = ref walkers[i];
            bool seen = w.At(part, out var where, out double facing, out bool moving);
            var at = Main.V(where, 0.06f);
            if (w.Id == follow) { FollowAt = at; FollowIndoors = !seen; }
            if (!seen) continue;

            var kind = KindOf(w.Look, Pal.Hash((uint)w.Id), out float scale, out var tint);
            scale *= Grown(kind, grow);
            float phase = w.Id * 1.618f, face = (float)facing;
            if (part >= w.FallsAt) kind.Put(Lying(face + phase, scale), at + new Vector3(0, 0.28f * scale, 0), tint);
            else
            {
                float lean = 0, hop = 0;
                if (kind == _carts) { }
                else if (moving) { hop = Mathf.Abs(Mathf.Sin(tm * 9 + phase)) * 0.1f * scale; lean = 0.07f; }
                else if (w.Fights && part >= w.Stop)
                {
                    float swing = Mathf.Sin(tm * 6.5f + phase);
                    at += new Vector3(Mathf.Cos(face), 0, -Mathf.Sin(face)) * (0.45f * swing * scale);
                    lean = 0.1f + 0.24f * Mathf.Max(0, swing);
                }
                else if (w.Works && kind == _folk) lean = 0.3f * Mathf.Max(0, Mathf.Sin(tm * 2.2f + phase));
                kind.Put(Stand(face, scale, lean), at + new Vector3(0, hop, 0), tint);
            }
            SeenIds.Add(w.Id); SeenAt.Add(at);
        }
        foreach (var body in frame.Bodies)
        {
            var kind = KindOf(body.Look, 7, out float scale, out var tint);
            scale *= Grown(kind, grow);
            kind.Put(Lying(body.Facing, scale), Main.V(body.At, 0.06f + 0.28f * scale), tint.Mul(0.8f));
        }
        _folk.Upload(); _guards.Upload(); _trolls.Upload(); _warriors.Upload(); _carts.Upload();

        _ring.Visible = FollowAt != null;
        if (FollowAt is { } ringAt)
        {
            float pulse = 1 + 0.06f * Mathf.Sin(tm * 3);
            _ring.Transform = new Transform3D(Basis.Identity.Scaled(Vector3.One * (FollowIndoors ? 6f : 1.1f * grow) * pulse), new Vector3(ringAt.X, 0.15f, ringAt.Z));
        }
    }
}
