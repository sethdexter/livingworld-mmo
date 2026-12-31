using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
namespace LivingWorld.View;

public enum KitStage { Floor, Frame, Walls, Roof }

/// <summary>One piece of a building: which piece, where it stands, how far it is turned, and when it goes up.</summary>
public readonly record struct Placed(int Piece, Vector3 At, float Turn, KitStage Stage, int Storey);

/// <summary>
/// A ladder as a climber meets it: where the feet are at its foot, where they come up through the hatch in the
/// floor above, and where the climber steps off beside the hatch, with a second place to try if something stands on the first.
/// </summary>
public readonly record struct Ladder(Vector3 Foot, Vector3 Top, Vector3 Off, Vector3 OrOff);

/// <summary>
/// A place where someone uses a piece, from the art thread's list: what for ("sit", "sleep", "work", "foot", "top"
/// and so on), the movement that fits, where the feet go in the piece's own measure, and which way the body faces
/// there, in degrees about the upright with 0 looking along the piece's own +z.
/// </summary>
public readonly record struct UseSpot(string Use, string Clip, Vector3 At, float Face);

/// <summary>The ladders close enough to the player to be climbed, each kept with the walls it came with, so that both go together.</summary>
public sealed class Ladders
{
    readonly Dictionary<Node, List<Ladder>> _by = new();
    public void Keep(Node with, List<Ladder> ladders) { if (ladders.Count > 0) _by[with] = ladders; }
    public void Drop(Node with) => _by.Remove(with);
    public IEnumerable<Ladder> All
    {
        get { foreach (var some in _by.Values) foreach (var ladder in some) yield return ladder; }
    }

    /// <summary>The ladder whose foot, or whose top if <paramref name="top"/> is set, is nearest a spot on the same floor, if one is within reach.</summary>
    public Ladder? Near(Vector3 spot, bool top, float within)
    {
        Ladder? best = null;
        float nearest = within * within;
        foreach (var ladder in All)
        {
            var end = (top ? ladder.Top : ladder.Foot) - spot;
            float far = end.X * end.X + end.Z * end.Z;
            if (Mathf.Abs(end.Y) < 0.5f && far < nearest) { nearest = far; best = ladder; }
        }
        return best;
    }
}

public sealed class KitPiece
{
    public string Name = "";
    public ArrayMesh Mesh = null!;
    public int Triangles;
    /// <summary>True for a thing that stands on its own rather than a piece of a building.</summary>
    public bool Prop;
    /// <summary>False for a door leaf, which swings out of the way of anyone walking through.</summary>
    public bool Solid = true;
    /// <summary>True for stairs, which are stood on and climbed but never block the way.</summary>
    public bool Steps;
    /// <summary>True for the leaf of a door, which is hung on its own so that it can swing.</summary>
    public bool Leaf => Name is "door_plank" or "door_barn";
    /// <summary>True for signs and the posts and boards of the street: they stand true however crooked the house.</summary>
    public bool Upright => Stands(Name);
    public static bool Stands(string name) => name.StartsWith("sign_") || name is "hanging_sign" or "signpost" or "lantern_post" or "notice_board" or "wanted_board" or "coach_stop";
    /// <summary>True for a ladder, which is climbed hand over hand and does not block the way either.</summary>
    public bool Ladder;
    /// <summary>True for a mill's sails or a water wheel, which go round on their own axle.</summary>
    public bool Spins;
    /// <summary>Where people use the piece, if the art thread has said.</summary>
    public UseSpot[] Spots = Array.Empty<UseSpot>();

    /// <summary>Where the piece is used in one way, or a place to fall back on if the art has not said.</summary>
    public Vector3 Spot(string use, Vector3 orElse)
    {
        foreach (var spot in Spots) if (spot.Use == use) return spot.At;
        return orElse;
    }
    /// <summary>The piece's triangles as loose corners, three to a triangle, for anything that has to bump into it.</summary>
    public Vector3[] Corners = Array.Empty<Vector3>();
    /// <summary>The box the straight piece fits in.</summary>
    public Aabb Box;
    internal Kit.Shape Shape = null!;
}

/// <summary>A whole building as a list of pieces in the order they are built.</summary>
public sealed class KitPlan
{
    public string Name = "";
    public int HalfX, HalfZ, Storeys, Triangles;
    /// <summary>For a house the townsfolk drew up: how many cells wide its front is.</summary>
    public int Wide;
    /// <summary>The height of the eaves of the main roof, and of the highest thing on the building.</summary>
    public float RoofY, Top;
    /// <summary>
    /// The middles of the cells that have a floor on some storey: the building's outline on the ground. A house with
    /// a wing or a lean-to is not a rectangle, so this, not <see cref="HalfX"/> and <see cref="HalfZ"/>, says where indoors is.
    /// </summary>
    public Vector2[] Cells = Array.Empty<Vector2>();
    /// <summary>
    /// For each of those cells, nothing if its floor is whole, or the way out over the wall that cuts its corner off:
    /// the half of the cell on that side is outdoors.
    /// </summary>
    public Vector2[] Cut = Array.Empty<Vector2>();
    /// <summary>How far back the outline reaches, as the plan measures it: its least z.</summary>
    public float Back;
    /// <summary>How far from the plan's own middle anyone can be and still be over one of its floors.</summary>
    public float Reach;
    /// <summary>
    /// How far the plan is moved on its plot so that it stands like its neighbours: in the middle of the plot's width
    /// whatever sticks out to one side, and with a wing that comes forward kept back from the street.
    /// </summary>
    public Vector3 Shift;

    /// <summary>True if a spot, in the plan's own measure, is over one of its floors, give or take some slack.</summary>
    public bool Covers(float x, float z, float slack)
    {
        for (int i = 0; i < Cells.Length; i++)
        {
            float dx = x - Cells[i].X, dz = z - Cells[i].Y;
            if (Mathf.Abs(dx) > Kit.Cell / 2 + slack || Mathf.Abs(dz) > Kit.Cell / 2 + slack) continue;
            if (dx * Cut[i].X + dz * Cut[i].Y > 0.2f + slack) continue;        // beyond the wall across this cell's corner
            return true;
        }
        return false;
    }
    public Placed[] Pieces = Array.Empty<Placed>();
    /// <summary>Those of the pieces that go round: a mill's sails, a water wheel.</summary>
    public Placed[] Spinners = Array.Empty<Placed>();
    /// <summary>The table, benches, bed and stores that stand in the house once it is finished.</summary>
    public Placed[] Furnish = Array.Empty<Placed>();
    /// <summary>The pieces and after them the furniture: everything that stands once the building is finished.</summary>
    public Placed[] All = Array.Empty<Placed>();
    /// <summary>How high the walls stand once the first so many pieces are up. For showing a half-built house from far away.</summary>
    public float[] HeightBuilt = Array.Empty<float>();
    /// <summary>How many triangles the first so many pieces have between them.</summary>
    public int[] TrianglesBuilt = Array.Empty<int>();
    /// <summary>Every piece in one mesh, and a stand-in of a few dozen triangles for far away.</summary>
    public ArrayMesh Whole = null!, Far = null!;
    /// <summary>The building's size as the kit shader reads it.</summary>
    public float Size => HalfX + 32 * Storeys;
}

/// <summary>One mesh of the kit drawn many times, each time with its own building and its own place in it.</summary>
public sealed class KitBatch
{
    const int Stride = 20;      // 12 floats of transform, 4 for the building and 4 for the piece's place in it
    readonly MultiMesh _mm;
    float[] _buffer = new float[64 * Stride];
    int _count, _room;
    bool _shown;

    /// <param name="within">
    /// How far a piece may be drawn from the middle of its building, in metres. Pieces are moved to their places on the
    /// graphics card, so the batch's own idea of where it is covers only the middles: this is added all round, so a
    /// wall is not dropped from view while the middle of its building is off the screen.
    /// </param>
    public KitBatch(Node parent, Mesh mesh, float within = 16)
    {
        _mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh };
        parent.AddChild(new MultiMeshInstance3D { Multimesh = _mm, ExtraCullMargin = within + Rise.Most });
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

/// <summary>
/// The modular building kit: walls, floors, posts, beams, doors, stairs and roof slopes on a grid of 2 m cells and
/// 3 m storeys, and plans that say which pieces make a cottage, a house or an inn. Pieces and plans come from the
/// art files in res://kit, so a new piece or plan there needs no change here.
/// </summary>
public sealed class Kit
{
    public const float Cell = 2, Storey = 3;
    /// <summary>No piece stands further than this from the middle of its building.</summary>
    public const float Reach = 12;
    /// <summary>A plan with a wing toward the street is set back on its plot by the wing's depth, but never by more than this.</summary>
    public const float MostSetBack = 4;
    /// <summary>Marks a building as finished for the kit shader: nothing is cut off above this height.</summary>
    public const float AllBuilt = 1000;

    /// <summary>Every piece of a building, and after them every thing that stands on its own.</summary>
    public readonly List<KitPiece> Pieces = new();
    public readonly Dictionary<string, KitPlan> Plans = new();
    readonly Dictionary<string, int> _pieceIds = new();
    /// <summary>Things that stand on their own, such as a market stall or a barrel.</summary>
    public readonly Dictionary<string, KitPiece> Props = new();
    readonly Dictionary<string, ShaderMaterial> _near = new(), _far = new();
    readonly List<string> _glass = new();

    /// <summary>Loose triangles sorted by what they are made of.</summary>
    internal sealed class Shape
    {
        public sealed class Part { public readonly List<Vector3> V = new(), N = new(); public readonly List<Vector2> Uv = new(); public readonly List<int> I = new();
            /// <summary>Four numbers to a corner where something stands upright in a leaning house: the point it hangs or stands by, and then 2. All noughts for what bends with the house.</summary>
            public readonly List<float> Stands = new(); }
        public readonly SortedDictionary<string, Part> Parts = new(StringComparer.Ordinal);
        public int Triangles;

        /// <summary>Reads a model the art thread made. Notes which of its materials show from both sides and which glow.</summary>
        public static Shape Read(string file, HashSet<string> bothSides, HashSet<string> glowing)
        {
            var scene = GD.Load<PackedScene>("res://kit/" + file) ?? throw new InvalidOperationException($"The kit file {file} is missing.");
            var root = scene.Instantiate();
            var shape = new Shape();
            try
            {
                var found = new List<(MeshInstance3D Node, Transform3D Xf)>();
                Meshes(root, Transform3D.Identity, found);
                if (found.Count == 0) throw new InvalidOperationException($"The kit file {file} has no mesh in it.");
                foreach (var (node, xf) in found)
                {
                    var mesh = node.Mesh;
                    var turn = xf.Basis.Inverse().Transposed();     // normals keep square to their faces even if a node is stretched
                    bool mirrored = xf.Basis.Determinant() < 0;
                    for (int s = 0; s < mesh.GetSurfaceCount(); s++)
                    {
                        var arrays = mesh.SurfaceGetArrays(s);
                        var look = mesh.SurfaceGetMaterial(s);
                        string made = look?.ResourceName ?? "";
                        if (look is BaseMaterial3D basic)
                        {
                            if (basic.CullMode == BaseMaterial3D.CullModeEnum.Disabled) bothSides.Add(made);
                            if (basic.EmissionEnabled) glowing.Add(made);
                        }
                        if (!shape.Parts.TryGetValue(made, out var part)) shape.Parts[made] = part = new Part();
                        int first = part.V.Count;
                        foreach (var v in arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array()) part.V.Add(xf * v);
                        foreach (var n in arrays[(int)Mesh.ArrayType.Normal].AsVector3Array()) part.N.Add((turn * n).Normalized());
                        part.Uv.AddRange(arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array());
                        if (part.N.Count != part.V.Count || part.Uv.Count != part.V.Count) throw new InvalidOperationException($"The kit file {file} lacks normals or texture coordinates.");
                        var index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                        for (int i = 0; i + 2 < index.Length; i += 3)
                        {
                            part.I.Add(first + index[i]);
                            part.I.Add(first + index[mirrored ? i + 2 : i + 1]);
                            part.I.Add(first + index[mirrored ? i + 1 : i + 2]);
                        }
                    }
                }
            }
            finally { root.Free(); }
            foreach (var part in shape.Parts.Values) shape.Triangles += part.I.Count / 3;
            return shape;
        }

        /// <summary>Every mesh under a node, each with where its node stands in the model.</summary>
        internal static void Meshes(Node node, Transform3D xf, List<(MeshInstance3D Node, Transform3D Xf)> found)
        {
            if (node is Node3D placed) xf *= placed.Transform;
            if (node is MeshInstance3D mesh && mesh.Mesh != null) found.Add((mesh, xf));
            foreach (var child in node.GetChildren()) Meshes(child, xf, found);
        }

        /// <summary>Every triangle as three loose corners.</summary>
        public Vector3[] Corners()
        {
            var corners = new List<Vector3>(Triangles * 3);
            foreach (var part in Parts.Values) foreach (int i in part.I) corners.Add(part.V[i]);
            return corners.ToArray();
        }

        /// <summary>Has the whole of it stand true, however crooked the building it is on.</summary>
        public void Upright() { foreach (var part in Parts.Values) { part.Stands.Clear(); foreach (var _ in part.V) part.Stands.AddRange(new float[] { 0, 0, 0, 2 }); } }

        public void Add(Shape other, Transform3D xf)
        {
            foreach (var (made, from) in other.Parts)
            {
                if (!Parts.TryGetValue(made, out var to)) Parts[made] = to = new Part();
                int first = to.V.Count;
                if (from.Stands.Count > 0)
                {
                    while (to.Stands.Count < first * 4) to.Stands.Add(0);
                    for (int i = 0; i < from.Stands.Count; i += 4) { var by = xf * new Vector3(from.Stands[i], from.Stands[i + 1], from.Stands[i + 2]); bool up = from.Stands[i + 3] > 1; to.Stands.AddRange(up ? new[] { by.X, by.Y, by.Z, 2 } : new float[4]); }
                }
                foreach (var v in from.V) to.V.Add(xf * v);
                foreach (var n in from.N) to.N.Add(xf.Basis * n);
                to.Uv.AddRange(from.Uv);
                foreach (int i in from.I) to.I.Add(first + i);
            }
            Triangles += other.Triangles;
        }

        /// <param name="loose">True for a single piece, which the shader moves to its place in a building after culling has looked at it.</param>
        public ArrayMesh Build(Dictionary<string, ShaderMaterial> materials, string file, bool loose = false)
        {
            var mesh = new ArrayMesh();
            foreach (var (made, part) in Parts)
            {
                if (!materials.TryGetValue(made, out var material)) throw new InvalidOperationException($"{file} uses the material '{made}', which kit.json does not list.");
                var arrays = new Godot.Collections.Array();
                arrays.Resize((int)Mesh.ArrayType.Max);
                arrays[(int)Mesh.ArrayType.Vertex] = part.V.ToArray();
                arrays[(int)Mesh.ArrayType.Normal] = part.N.ToArray();
                arrays[(int)Mesh.ArrayType.TexUV] = part.Uv.ToArray();
                arrays[(int)Mesh.ArrayType.Index] = part.I.ToArray();
                Mesh.ArrayFormat kind = 0;
                if (part.Stands.Count > 0)
                {
                    while (part.Stands.Count < part.V.Count * 4) part.Stands.Add(0);
                    arrays[(int)Mesh.ArrayType.Custom0] = part.Stands.ToArray(); kind = (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
                }
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: kind);
                mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
            }
            // The shader bends buildings after this box is worked out, so leave room for the lean.
            mesh.CustomAabb = loose ? new Aabb(new Vector3(-Reach, -1, -Reach), new Vector3(2 * Reach, Reach + 6, 2 * Reach)) : mesh.GetAabb().Grow(2.5f);
            return mesh;
        }
    }

    /// <summary>Walls and floors stop a body and can be stood on. Stairs can only be stood on: a body passes through them and its feet find the treads.</summary>
    public const uint WallLayer = 1, StepLayer = 2;

    /// <summary>Added to the turn of a piece that goes round, which is how the kit shader knows it from the rest.</summary>
    public const float Spinning = 16;

    /// <summary>Makes loose triangles into something that can be touched: walls that stop a body, and steps it can climb.</summary>
    public static Node3D Touchable(List<Vector3> walls, List<Vector3> steps)
    {
        var both = new Node3D();
        if (walls.Count > 0)
        {
            var body = new StaticBody3D { CollisionLayer = WallLayer, CollisionMask = 0 };
            body.AddChild(new CollisionShape3D { Shape = new ConcavePolygonShape3D { Data = walls.ToArray() } });
            both.AddChild(body);
        }
        if (steps.Count > 0)
        {
            var body = new StaticBody3D { CollisionLayer = StepLayer, CollisionMask = 0 };
            body.AddChild(new CollisionShape3D { Shape = new ConcavePolygonShape3D { Data = steps.ToArray() } });
            both.AddChild(body);
        }
        return both;
    }

    /// <summary>Where a point of a straight building ends up once the building is bent.</summary>
    public static Vector3 Bent(in Wonk wonk, Vector3 p)
    {
        var b = wonk.Bend(new System.Numerics.Vector3(p.X, p.Y, p.Z));
        return new Vector3(b.X, b.Y, b.Z);
    }

    /// <summary>Adds a piece's triangles, as they stand in the world once its building is bent, to a list of loose corners.</summary>
    /// <param name="at">Where the piece stands in its building, and <paramref name="turn"/> how far it is turned, in radians.</param>
    /// <param name="xf">Where the building stands in the world.</param>
    public static void Corners(List<Vector3> into, KitPiece piece, Vector3 at, float turn, in Wonk wonk, in Transform3D xf)
    {
        var stand = new Transform3D(new Basis(Vector3.Up, turn), at);
        if (piece.Upright) { var by = Bent(wonk, at) - at; foreach (var corner in piece.Corners) into.Add(xf * (stand * corner + by)); return; }
        foreach (var corner in piece.Corners) into.Add(xf * Bent(wonk, stand * corner));
    }

    /// <summary>
    /// Where a ladder is climbed, once its building is bent. The art thread's list says where the feet start, where
    /// they come up through the hatch and where the climber steps back off; the numbers here are for a ladder the
    /// list leaves out, measured from the first one: the foot stands at (-0.5, 0.35) in the ladder's own cell, it
    /// leans to -Z, and its hole takes up most of that quarter of the floor above. The second place to step off is
    /// sideways from the hatch, for when a crate has been left on the first.
    /// </summary>
    public static Ladder Climb(KitPiece ladder, Vector3 at, float turn, in Wonk wonk, in Transform3D xf)
    {
        var stand = new Transform3D(new Basis(Vector3.Up, turn), at);
        Vector3 foot = ladder.Spot("foot", new Vector3(-0.5f, 0, 0.7f)), top = ladder.Spot("top", new Vector3(-0.5f, Storey, -0.3f));
        Vector3 off = ladder.Spot("step_off", new Vector3(-0.5f, Storey, 0.5f)), orOff = new Vector3(top.X + 0.75f, top.Y, top.Z - 0.2f);
        return new Ladder(xf * Bent(wonk, stand * foot), xf * Bent(wonk, stand * top), xf * Bent(wonk, stand * off), xf * Bent(wonk, stand * orOff));
    }

    /// <summary>True if the kit has a piece or a prop of this name.</summary>
    public bool Has(string name) => _pieceIds.ContainsKey(name);

    /// <summary>
    /// The look of a piece the builder is still holding: its shape in one colour, see-through. Stands and bends
    /// like any other piece, so it shows exactly where the piece will go.
    /// </summary>
    public ShaderMaterial Ghost { get; private set; } = null!;
    Mesh? _lock;
    /// <summary>The lock that hangs on a door, on both sides of it: laid out as the leaf is, from the hinge, so it is put wherever the leaf is put.</summary>
    public Mesh Lock
    {
        get
        {
            if (_lock != null) return _lock; var made = new SurfaceTool(); foreach (int side in new[] { 1, -1 }) made.AppendFrom(Things.Lying("lock"), 0, new Transform3D(new Basis(Vector3.Up, side < 0 ? Mathf.Pi : 0).Scaled(Vector3.One * 1.3f), new Vector3(0.84f, 0.92f, side * 0.075f)));
            var look = new ShaderMaterial { Shader = Ghost.Shader }; look.SetShaderParameter("tex", Things.Paint().GetShaderParameter("atlas")); look.SetShaderParameter("rough", 0.6f); var mesh = made.Commit(); mesh.SurfaceSetMaterial(0, look); return _lock = mesh;
        }
    }

    public int PieceId(string name) => _pieceIds.TryGetValue(name, out int id) ? id : throw new InvalidOperationException($"The kit has no piece called {name}.");

    /// <summary>Sets how many homes show a light and how bright the glass is.</summary>
    public void SetWindows(float share, float glow)
    {
        foreach (var set in new[] { _near, _far })
            foreach (string name in _glass)
            {
                set[name].SetShaderParameter("lit_share", share);
                set[name].SetShaderParameter("glow", glow);
            }
    }

    /// <summary>
    /// Where the player's chest is and how wide a hole to open in whatever stands between it and the camera.
    /// A width of nothing leaves every building whole.
    /// </summary>
    public void SetSight(Vector4 sight)
    {
        if (sight == _sight) return;
        _sight = sight;
        foreach (var set in new[] { _near, _far })
            foreach (var material in set.Values) material.SetShaderParameter("sight", sight);
    }
    Vector4 _sight;

    static Kit? _one;
    /// <summary>
    /// The kit, read once for as long as the game runs: every land is built of the same pieces. Reading it again on the way from one land to
    /// another took its time, and could meet the engine putting away the last one.
    /// </summary>
    public static Kit Shared { get { var kit = _one ??= Load(); kit.SetSight(Vector4.Zero); return kit; } }

    static Kit Load()
    {
        var kit = new Kit();
        using var doc = JsonDocument.Parse(FileAccess.GetFileAsString("res://kit/kit.json"));
        var top = doc.RootElement;

        // Read every model first: the models say which materials are thin cloth or glass, and the materials are made to suit.
        HashSet<string> bothSides = new(), glowing = new();
        var pieceShapes = new List<(string Name, string File, Shape Shape, bool Prop)>();
        foreach (var p in top.GetProperty("pieces").EnumerateObject())
            pieceShapes.Add((p.Name, p.Value.GetProperty("file").GetString()!, Shape.Read(p.Value.GetProperty("file").GetString()!, bothSides, glowing), false));
        if (top.TryGetProperty("props", out var props))
            foreach (var p in props.EnumerateObject())
                pieceShapes.Add((p.Name, p.Value.GetProperty("file").GetString()!, Shape.Read(p.Value.GetProperty("file").GetString()!, bothSides, glowing), true));
        var farShapes = new Dictionary<string, (string File, Shape Shape)>();
        foreach (var p in top.GetProperty("plans").EnumerateObject())
        {
            string far = p.Value.GetProperty("lod_file").GetString()!;
            farShapes[p.Name] = (far, Shape.Read(far, bothSides, glowing));
        }

        var bends = GD.Load<Shader>("res://kit.gdshader");
        var seenBothSides = new Shader { Code = bends.Code.Replace("render_mode cull_back;", "render_mode cull_disabled;") };
        if (seenBothSides.Code == bends.Code) throw new InvalidOperationException("kit.gdshader no longer says which faces it leaves out.");
        foreach (var m in top.GetProperty("materials").EnumerateObject())
        {
            var texture = GD.Load<Texture2D>("res://kit/" + m.Value.GetProperty("texture").GetString()) ?? throw new InvalidOperationException($"The kit texture for {m.Name} is missing.");
            bool glass = glowing.Contains(m.Name);
            if (glass) kit._glass.Add(m.Name);
            // Close up, solid things are drawn from both sides too: where a house is cut open the insides of its walls show as dark fill.
            foreach (var set in new[] { kit._near, kit._far })
            {
                var material = new ShaderMaterial { Shader = seenBothSides };
                material.SetShaderParameter("cap", set == kit._near && !bothSides.Contains(m.Name) ? 1f : 0f);
                material.SetShaderParameter("tex", texture);
                material.SetShaderParameter("rough", m.Name is "slate" ? 0.72f : 0.92f);
                material.SetShaderParameter("glass", glass ? 1f : 0f);
                material.SetShaderParameter("wash", m.Name switch { "thatch" => new Color(0.8f, 0.78f, 0.72f), "timber" => new Color(0.9f, 0.89f, 0.86f), _ => new Color(1, 1, 1) });
                set[m.Name] = material;
            }
            kit._tile[m.Name] = m.Value.TryGetProperty("metres_per_tile", out var tile) ? tile.GetSingle() : 3;
        }

        kit.Ghost = new ShaderMaterial { Shader = seenBothSides };
        kit.Ghost.SetShaderParameter("tex", kit._near.Values.First().GetShaderParameter("tex"));
        kit.Ghost.SetShaderParameter("ghost", new Color(1, 1, 1, 0.25f));

        foreach (var (name, file, shape, prop) in pieceShapes)
        {
            if (KitPiece.Stands(name)) shape.Upright();
            var piece = new KitPiece { Name = name, Shape = shape, Mesh = shape.Build(kit._near, file, true), Triangles = shape.Triangles, Prop = prop, Solid = !name.StartsWith("door_") && !name.EndsWith("_gate") && !name.StartsWith("ladder_"), Steps = name.StartsWith("stairs_"), Ladder = name.StartsWith("ladder_"), Spins = name is "windmill_sails" or "waterwheel", Corners = shape.Corners() };
            if (piece.Corners.Length > 0)
            {
                piece.Box = new Aabb(piece.Corners[0], Vector3.Zero);
                foreach (var corner in piece.Corners) piece.Box = piece.Box.Expand(corner);
            }
            if (top.TryGetProperty("use_spots", out var uses) && uses.TryGetProperty(name, out var spots))
                piece.Spots = spots.EnumerateArray().Select(spot =>
                {
                    var pos = spot.GetProperty("pos");
                    return new UseSpot(spot.GetProperty("use").GetString()!, spot.TryGetProperty("clip", out var clip) ? clip.GetString() ?? "" : "",
                        new Vector3(pos[0].GetSingle(), pos[1].GetSingle(), pos[2].GetSingle()), spot.TryGetProperty("face", out var face) ? face.GetSingle() : 0);
                }).ToArray();
            if (prop) kit.Props[name] = piece;
            kit._pieceIds[name] = kit.Pieces.Count;
            kit.Pieces.Add(piece);
        }

        foreach (var p in top.GetProperty("plans").EnumerateObject())
        {
            var plan = new KitPlan
            {
                Name = p.Name, HalfX = p.Value.GetProperty("half_x").GetInt32(), HalfZ = p.Value.GetProperty("half_z").GetInt32(),
                Storeys = p.Value.GetProperty("storeys").GetArrayLength(), RoofY = p.Value.GetProperty("roof_y").GetSingle(),
            };
            if (Mathf.Abs(plan.RoofY - plan.Storeys * Storey) > 0.01f) throw new InvalidOperationException($"The plan {p.Name} has its eaves at {plan.RoofY} m, not at the top of its {plan.Storeys} storeys, which the kit shader cannot draw.");
            // The kit shader is told a building's width and storeys in one number, which has room for this much.
            if (plan.HalfX is < 1 or > 31 || plan.Storeys is < 1 or > 8) throw new InvalidOperationException($"The plan {p.Name} is {plan.HalfX} m to each side and {plan.Storeys} storeys high, which the kit shader cannot draw.");
            var pieces = new List<Placed>();
            var whole = new Shape();
            foreach (var q in p.Value.GetProperty("placements").EnumerateArray())
                pieces.Add(new Placed(kit.PieceId(q.GetProperty("piece").GetString()!),
                    new Vector3(q.GetProperty("x").GetSingle(), q.GetProperty("y").GetSingle(), q.GetProperty("z").GetSingle()),
                    Mathf.DegToRad(q.GetProperty("rot_y").GetSingle()),
                    Enum.Parse<KitStage>(q.GetProperty("stage").GetString()!, true), q.GetProperty("storey").GetInt32()));
            kit.Measure(plan, pieces);
            kit.ClearStairwells(pieces);
            // Whatever goes round, or swings on a hinge, is left out of the one mesh a finished building is drawn with, and drawn on its own.
            foreach (var placed in pieces)
                if (!kit.Pieces[placed.Piece].Spins && !kit.Pieces[placed.Piece].Leaf) whole.Add(kit.Pieces[placed.Piece].Shape, new Transform3D(new Basis(Vector3.Up, placed.Turn), placed.At));
            plan.Spinners = pieces.Where(placed => kit.Pieces[placed.Piece].Spins).ToArray();
            var furnish = new List<Placed>();
            if (p.Value.TryGetProperty("furnish", out var things))
                foreach (var q in things.EnumerateArray())
                {
                    var placed = new Placed(kit.PieceId(q.GetProperty("prop").GetString()!),
                        new Vector3(q.GetProperty("x").GetSingle(), q.GetProperty("y").GetSingle(), q.GetProperty("z").GetSingle()),
                        Mathf.DegToRad(q.GetProperty("rot_y").GetSingle()), KitStage.Roof, q.GetProperty("storey").GetInt32());
                    if (kit.InDoorway(placed, pieces)) continue;      // nothing is left standing where people come in
                    furnish.Add(placed);
                    whole.Add(kit.Pieces[placed.Piece].Shape, new Transform3D(new Basis(Vector3.Up, placed.Turn), placed.At));
                }
            plan.Furnish = furnish.ToArray();
            plan.All = pieces.Concat(furnish).ToArray();
            if (pieces.Count < 2) throw new InvalidOperationException($"The plan {p.Name} has fewer than two pieces, so it cannot be shown half built.");
            plan.Pieces = pieces.ToArray();
            plan.HeightBuilt = Heights(plan);
            plan.TrianglesBuilt = new int[pieces.Count + 1];
            for (int i = 0; i < pieces.Count; i++) plan.TrianglesBuilt[i + 1] = plan.TrianglesBuilt[i] + kit.Pieces[pieces[i].Piece].Triangles;
            foreach (var thing in furnish) plan.TrianglesBuilt[^1] += kit.Pieces[thing.Piece].Triangles;
            plan.Triangles = whole.Triangles;
            plan.Whole = whole.Build(kit._near, p.Name);
            plan.Far = farShapes[p.Name].Shape.Build(kit._far, farShapes[p.Name].File);
            kit.Plans[p.Name] = plan;
        }
        return kit;
    }

    // ---- houses the townsfolk draw up themselves ----

    readonly Dictionary<string, float> _tile = new();
    readonly Dictionary<Design, KitPlan> _drawn = new();
    readonly Dictionary<(int Left, int Wide, int Storeys, Walling Ground, bool Slate), ArrayMesh> _standIns = new();

    /// <summary>
    /// Pieces as the simulation lays them, made into pieces the kit can draw. A wall with a doorway gets its door,
    /// hung on the left of the opening and standing a little open. A piece the kit does not have is left out.
    /// </summary>
    public Placed[] Lay(IReadOnlyList<Laid> laid, int from = 0, int until = int.MaxValue)
    {
        var placed = new List<Placed>(laid.Count + 2);
        int leaf = _pieceIds.TryGetValue("door_plank", out int id) ? id : -1;
        for (int i = from; i < Math.Min(until, laid.Count); i++)
        {
            var p = laid[i];
            if (!_pieceIds.TryGetValue(p.Piece, out int piece)) continue;
            float turn = Mathf.DegToRad(p.Turn);
            var at = new Vector3(p.X, p.Y, p.Z);
            var stage = Lots.PartOf(p.Piece)?.Role switch
            {
                Role.Floor => KitStage.Floor, Role.Post or Role.Beam or Role.Brace => KitStage.Frame,
                Role.Roof or Role.Ridge or Role.Gable or Role.Chimney => KitStage.Roof, _ => KitStage.Walls,
            };
            int storey = Mathf.FloorToInt((p.Y + 0.1f) / Storey);
            placed.Add(new Placed(piece, at, turn, stage, storey));
            if (leaf >= 0 && p.Piece.StartsWith("wall_") && (p.Piece.EndsWith("_door") || p.Piece.EndsWith("_door_porch")))
                placed.Add(new Placed(leaf, at + new Basis(Vector3.Up, turn) * new Vector3(-0.5f, 0, 0), turn - Mathf.DegToRad(35), stage, storey));
        }
        return placed.ToArray();
    }

    /// <summary>How high a building shows from far away when only these pieces of it are up.</summary>
    public float HeightOf(Placed[] up)
    {
        float top = 0.4f;
        foreach (var p in up) top = Mathf.Max(top, p.At.Y + (p.Stage == KitStage.Roof ? 6 : p.Stage == KitStage.Walls ? Storey : 0.4f));
        return top;
    }

    public int TrianglesOf(Placed[] up) { int n = 0; foreach (var p in up) n += Pieces[p.Piece].Triangles; return n; }

    /// <summary>
    /// A house somebody in the town drew up for themselves, as a plan: every piece of the same drawing the simulation
    /// builds from, furniture and all, measured from the middle of its plot. Kept, so the same drawing is worked out once.
    /// </summary>
    public KitPlan PlanFor(in Design d)
    {
        if (_drawn.TryGetValue(d, out var have)) return have;
        var laid = Architect.Draw(d, out int shell);
        var plan = new KitPlan { Name = "home_" + d.Storeys, HalfX = 4, HalfZ = 4, Storeys = d.Storeys, RoofY = d.Storeys * Storey, Wide = d.Wide };
        var pieces = Lay(laid, 0, shell).ToList();
        Measure(plan, pieces);
        plan.Shift = Vector3.Zero;
        plan.Pieces = pieces.ToArray();
        plan.Furnish = Lay(laid, shell);
        plan.All = plan.Pieces.Concat(plan.Furnish).ToArray();
        plan.Triangles = TrianglesOf(plan.All);
        var key = (d.Left, d.Wide, d.Storeys, d.Ground, d.Slate);
        if (!_standIns.TryGetValue(key, out var far)) _standIns[key] = far = StandIn(d);
        plan.Far = far;
        return _drawn[d] = plan;
    }

    /// <summary>A house from far away: four walls, two slopes of roof and a window to each cell, of the stuff the real one is made of.</summary>
    ArrayMesh StandIn(in Design d)
    {
        var shape = new Shape();
        float x0 = d.Left * Cell, x1 = x0 + d.Wide * Cell, z0 = 0, z1 = 2 * Cell, top = d.Storeys * Storey, mid = (z0 + z1) / 2, ridge = top + 2.6f;
        void Quad(string made, Vector3 a, Vector3 b, Vector3 c, Vector3 e, bool three = false)
        {
            if (!shape.Parts.TryGetValue(made, out var part)) shape.Parts[made] = part = new Shape.Part();
            float tile = _tile.TryGetValue(made, out float t) ? t : 3;
            var n = (c - a).Cross(b - a).Normalized();       // clockwise from outside is the front
            var along = Mathf.Abs(n.Y) < 0.9f ? n.Cross(Vector3.Up).Normalized() : Vector3.Right;
            var up = along.Cross(n);
            int first = part.V.Count;
            foreach (var v in three ? new[] { a, b, c } : new[] { a, b, c, e }) { part.V.Add(v); part.N.Add(n); part.Uv.Add(new Vector2(v.Dot(along), -v.Dot(up)) / tile); }
            part.I.AddRange(three ? new[] { first, first + 1, first + 2 } : new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            shape.Triangles += three ? 1 : 2;
        }
        for (int s = 0; s < d.Storeys; s++)
        {
            string wall = s > 0 || d.Ground == Walling.Timber ? "timber" : d.Ground == Walling.Brick ? "brick" : "stone";
            float y0 = s * Storey, y1 = y0 + Storey;
            Quad(wall, new(x0, y0, z1), new(x0, y1, z1), new(x1, y1, z1), new(x1, y0, z1));       // front
            Quad(wall, new(x1, y0, z0), new(x1, y1, z0), new(x0, y1, z0), new(x0, y0, z0));       // back
            Quad(wall, new(x0, y0, z0), new(x0, y1, z0), new(x0, y1, z1), new(x0, y0, z1));       // left
            Quad(wall, new(x1, y0, z1), new(x1, y1, z1), new(x1, y1, z0), new(x1, y0, z0));       // right
            for (int c = 0; c < d.Wide; c++)
            {
                float x = x0 + c * Cell + 1, w = 0.4f, lo = y0 + 1.2f, hi = y0 + 2.1f;
                if (s > 0 || c != 0) Quad("window", new(x - w, lo, z1 + 0.04f), new(x - w, hi, z1 + 0.04f), new(x + w, hi, z1 + 0.04f), new(x + w, lo, z1 + 0.04f));
                if (s > 0) Quad("window", new(x + w, lo, z0 - 0.04f), new(x + w, hi, z0 - 0.04f), new(x - w, hi, z0 - 0.04f), new(x - w, lo, z0 - 0.04f));
            }
        }
        string roof = d.Slate ? "slate" : "thatch";
        const float Over = 0.35f;
        float eave = top - Over * 1.3f;
        Quad(roof, new(x0 - Over, eave, z1 + Over), new(x0 - Over, ridge, mid), new(x1 + Over, ridge, mid), new(x1 + Over, eave, z1 + Over));
        Quad(roof, new(x1 + Over, eave, z0 - Over), new(x1 + Over, ridge, mid), new(x0 - Over, ridge, mid), new(x0 - Over, eave, z0 - Over));
        Quad("timber", new(x0, top, z0), new(x0, ridge - 0.1f, mid), new(x0, top, z1), default, true);
        Quad("timber", new(x1, top, z1), new(x1, ridge - 0.1f, mid), new(x1, top, z0), default, true);
        foreach (string made in shape.Parts.Keys) if (!_far.ContainsKey(made)) throw new InvalidOperationException($"The kit has no material called {made} for houses seen from far away.");
        return shape.Build(_far, "a house from far away");
    }

    /// <summary>
    /// True if a spot is just inside one of a plan's doors, on that door's storey: the first step of the way in. Furniture there would shut the door as surely as a wall.
    /// </summary>
    bool InDoorway(Placed thing, List<Placed> pieces)
    {
        foreach (var placed in pieces)
        {
            string name = Pieces[placed.Piece].Name;
            var spot = thing.At;
            if (!Lots.Doorway(name) || Mathf.Abs(placed.At.Y - spot.Y) > 0.5f) continue;
            if (Lots.InWay(Pieces[thing.Piece].Name, Mathf.RoundToInt(Mathf.RadToDeg(thing.Turn)), spot.X - placed.At.X, spot.Z - placed.At.Z, name, Mathf.RoundToInt(Mathf.RadToDeg(placed.Turn)))) return true;
            if (!name.StartsWith("wall_")) continue;
            var from = new Basis(Vector3.Up, placed.Turn).Inverse() * (spot - placed.At);      // as the door sees it: its +z is outdoors
            if (from.Z < 0.3f && from.Z > -1.9f && Mathf.Abs(from.X) < (name.Contains("_wide") ? 1.6f : 1f)) return true;
        }
        return false;
    }

    /// <summary>
    /// Works out a plan's outline on the ground, its height, and where it should stand on a plot. The plan's own
    /// half_x and half_z describe only its main block: a wing, a turret or a lean-to lies outside them.
    /// </summary>
    void Measure(KitPlan plan, List<Placed> pieces)
    {
        var cells = new Dictionary<Vector2, Vector2>();      // each cell with a floor, and the way out over its cut corner if no storey floors it whole
        float reach = 0, left = float.MaxValue, right = float.MinValue, front = float.MinValue, back = float.MaxValue, top = plan.RoofY;
        foreach (var placed in pieces)
        {
            var piece = Pieces[placed.Piece];
            var box = new Transform3D(new Basis(Vector3.Up, placed.Turn), placed.At) * piece.Box;
            top = Mathf.Max(top, box.End.Y);
            // Walls, outside stairs and balconies say how wide it is. Eaves overhang alike on both sides, and a door leaf swings.
            if (placed.Stage != KitStage.Roof && piece.Solid) { left = Mathf.Min(left, box.Position.X); right = Mathf.Max(right, box.End.X); }
            if (!piece.Name.StartsWith("floor_")) continue;
            var cell = new Vector2(placed.At.X, placed.At.Z);
            var cut = Vector2.Zero;
            if (piece.Name.EndsWith("_corner"))
            {
                var way = new Basis(Vector3.Up, placed.Turn) * new Vector3(1, 0, 1);      // unturned, the piece floors the half away from +x and +z
                cut = new Vector2(Mathf.Round(way.X), Mathf.Round(way.Z));
            }
            cells[cell] = cells.TryGetValue(cell, out var had) && had == Vector2.Zero ? had : cut;
            reach = Mathf.Max(reach, new Vector2(Mathf.Abs(cell.X) + Cell / 2, Mathf.Abs(cell.Y) + Cell / 2).Length());
            front = Mathf.Max(front, placed.At.Z + Cell / 2); back = Mathf.Min(back, placed.At.Z - Cell / 2);
        }
        if (cells.Count == 0) throw new InvalidOperationException($"The plan {plan.Name} has no floor, so there is no telling where it stands.");
        plan.Cells = cells.Keys.ToArray();
        plan.Cut = cells.Values.ToArray();
        plan.Back = back;
        plan.Reach = reach + 1.5f;      // upper floors lean out a little
        plan.Top = top;
        float across = -(left + right) / 2;
        plan.Shift = new Vector3(Mathf.Abs(across) < 0.05f ? 0 : across, 0, Mathf.Max(plan.HalfZ - front, -MostSetBack));
    }

    /// <summary>
    /// A flight of stairs runs four metres to climb one storey, so anyone on its lower half has the next floor
    /// a little over a metre above their feet. Leaves out every floor piece over a flight, so heads clear.
    /// Stairs on the outside of a wall have nothing over them.
    /// </summary>
    void ClearStairwells(List<Placed> pieces)
    {
        var flights = pieces.FindAll(q => Pieces[q.Piece].Name.StartsWith("stairs_plank"));
        pieces.RemoveAll(q =>
        {
            if (!Pieces[q.Piece].Name.StartsWith("floor_")) return false;
            foreach (var flight in flights)
            {
                if (Mathf.Abs(q.At.Y - flight.At.Y - Storey) > 0.1f) continue;
                var across = new Basis(Vector3.Up, flight.Turn).Inverse() * (q.At - flight.At);      // the floor piece's middle, as the flight sees it
                if (Mathf.Abs(across.X) < 0.6f && Mathf.Abs(across.Z) < 2) return true;
            }
            return false;
        });
    }

    /// <summary>
    /// From far away a half-built house is its stand-in cut off at a height. Floors and frames add nothing you can see
    /// from there, walls raise it storey by storey, and the roof closes it.
    /// </summary>
    static float[] Heights(KitPlan plan)
    {
        var heights = new float[plan.Pieces.Length + 1];
        const float Rim = 0.4f;
        for (int i = 0; i < plan.Pieces.Length; i++)
        {
            var piece = plan.Pieces[i];
            int first = i, last = i;
            while (first > 0 && Same(plan.Pieces[first - 1], piece)) first--;
            while (last + 1 < plan.Pieces.Length && Same(plan.Pieces[last + 1], piece)) last++;
            float done = (i - first + 1f) / (last - first + 1f);
            heights[i + 1] = piece.Stage switch
            {
                KitStage.Roof => plan.RoofY + Rim + (plan.Top + 3 - plan.RoofY) * done,
                KitStage.Walls => piece.Storey * Storey + Rim + (Storey - Rim) * done,
                _ => piece.Storey * Storey + Rim,
            };
        }
        heights[^1] = AllBuilt;
        return heights;

        static bool Same(Placed a, Placed b) => a.Stage == b.Stage && a.Storey == b.Storey;
    }
}
