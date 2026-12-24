using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

/// <summary>Everything that stands still: the land, the wall, bridges, market, mine, camp, trees and houses.</summary>
public partial class Scenery : Node3D
{
    Shader _solidShader = null!;
    ShaderMaterial _ground = null!, _warmMat = null!, _tealMat = null!;
    readonly List<(OmniLight3D Light, float Energy)> _lamps = new();

    static readonly Point MarshCentre = new(700, -1500), TentField = new(-330, -880);
    const float MarshRadius = 380, FarmRadius = 600, WoodsWest = -1700, WoodsNorth = 2700;

    static MultiMesh NewMm() => new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true };
    static Transform3D At(Point p, float yaw = 0, float y = 0) => new(new Basis(Vector3.Up, yaw), Main.V(p, y));
    static Point Offset(Point c, double r, double a) => new(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a));

    readonly List<ShaderMaterial> _leafy = new();
    Vector4 _clearing;

    /// <summary>
    /// Thins out the leaves round someone on foot, so that the treetops between them and the camera do not hide them:
    /// near trees show as bare trunks, and the wood closes in again further off. Null puts every leaf back.
    /// </summary>
    /// <param name="cameraAway">How far the camera stands from the walker, in metres.</param>
    public void ThinLeaves(Vector3? feet, float cameraAway)
    {
        // The camera looks down at 50 degrees, so it stands 0.64 of its distance off along the ground. Every tree that
        // near, and any whose top could still reach in between, goes bare.
        float bare = 0.64f * cameraAway + 7;
        var clearing = feet is { } at ? new Vector4(at.X, at.Z, bare, bare + 7) : new Vector4(0, 0, 0, 0);
        if (clearing == _clearing) return;
        _clearing = clearing;
        foreach (var material in _leafy) material.SetShaderParameter("clearing", clearing);
        _ground.SetShaderParameter("clearing", clearing);
    }

    public ShaderMaterial Solid(float rough = 0.85f, float glow = 0, Color? second = null)
    {
        var m = new ShaderMaterial { Shader = _solidShader };
        m.SetShaderParameter("rough", rough);
        m.SetShaderParameter("glow", glow);
        if (second is { } c) m.SetShaderParameter("second_color", c);
        return m;
    }

    MeshInstance3D Add(Mesh mesh, Material mat, bool shadow = true)
    {
        var mi = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(mi);
        return mi;
    }

    void AddMany(MultiMesh mm, Material mat, bool shadow = true) =>
        AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off });

    static void Fill(MultiMesh mm, List<(Transform3D Xf, Color Tint)> items)
    {
        mm.InstanceCount = items.Count;
        for (int i = 0; i < items.Count; i++) { mm.SetInstanceTransform(i, items[i].Xf); mm.SetInstanceColor(i, items[i].Tint); }
    }

    void Lamp(Point at, float height, float range, float energy)
    {
        var light = new OmniLight3D { Position = Main.V(at, height), OmniRange = range, LightEnergy = energy, LightColor = new Color(1f, 0.6f, 0.3f), OmniAttenuation = 1.4f };
        AddChild(light);
        _lamps.Add((light, energy));
    }

    public override void _Ready()
    {
        _solidShader = GD.Load<Shader>("res://solid.gdshader");
        BuildGround();

        MeshBuilder props = new(), warm = new(), teal = new();
        Wall(props, warm);
        Bridge(props, warm, Map.NorthBridge, 0);
        Bridge(props, warm, Map.EastBridge, Mathf.Pi / 2);
        Market(props, warm);
        Mine(props, warm);
        Camp(props, warm, teal);
        Tents(props, warm);
        StoneCircle(props, teal);
        Outbuildings(props);
        var built = props.Build();
        Add(built, Solid(0.75f));
        // The wall, the bridges' parapets, the stalls and the rest can be bumped into by someone on foot.
        var touch = new StaticBody3D { Name = "Solid" };
        touch.AddChild(new CollisionShape3D { Shape = built.CreateTrimeshShape() });
        AddChild(touch);
        Add(warm.Build(), _warmMat = Solid(0.5f, 3), false);
        Add(teal.Build(), _tealMat = Solid(0.5f, 2.5f), false);

        Lamp(Map.Market, 7, 95, 2.2f);
        Lamp(Map.Camp, 8, 280, 7);
        Lamp(TownPlan.Gate(0), 8, 60, 2);
        Lamp(TownPlan.Gate(3), 8, 60, 2);
        Lamp(new Point(Map.Mine.X + 60, Map.Mine.Y), 4, 50, 2);
        foreach (int end in new[] { -34, 34 })
        {
            Lamp(new Point(Map.NorthBridge.X, Map.NorthBridge.Y + end), 4, 34, 1.6f);
            Lamp(new Point(Map.EastBridge.X + end, Map.EastBridge.Y), 4, 34, 1.6f);
        }

        Plant();
    }

    // ---- the land ----

    void BuildGround()
    {
        _ground = new ShaderMaterial { Shader = GD.Load<Shader>("res://ground.gdshader") };
        var raidTurn = new Point(700, -800);
        var roads = new (Point A, Point B, float Width)[]
        {
            (TownPlan.NorthGate, Map.NorthBridge, 5), (Map.NorthBridge, Map.Forest, 4.5f), (Map.Forest, Map.RoadEnd, 4),
            (TownPlan.EastGate, Map.EastBridge, 5), (Map.EastBridge, Map.Mine, 4.5f), (Map.EastBridge, Map.Camp, 2.2f),
            (TownPlan.FarmGate, Map.Farms, 4), (Map.EastBridge, raidTurn, 1.8f), (raidTurn, Map.Of(Site.Farms), 1.8f),
        };
        var segments = new Vector4[16];
        var widths = new float[16];
        for (int i = 0; i < roads.Length; i++)
        {
            segments[i] = new Vector4((float)roads[i].A.X, (float)roads[i].A.Y, (float)roads[i].B.X, (float)roads[i].B.Y);
            widths[i] = roads[i].Width;
        }
        _ground.SetShaderParameter("roads", segments);
        _ground.SetShaderParameter("road_width", widths);
        _ground.SetShaderParameter("road_count", roads.Length);
        _ground.SetShaderParameter("town_map", TownMap());
        _ground.SetShaderParameter("town_map_span", TownMapSpan);
        _ground.SetShaderParameter("farms", new Vector3((float)Map.Farms.X, (float)Map.Farms.Y, FarmRadius));
        _ground.SetShaderParameter("marsh", new Vector3((float)MarshCentre.X, (float)MarshCentre.Y, MarshRadius));
        _ground.SetShaderParameter("river", new Vector2((float)Map.RiverEast, (float)Map.RiverNorth));
        _ground.SetShaderParameter("forest", new Vector4(WoodsWest, 1190, 1210, WoodsNorth));
        var land = Add(new PlaneMesh { Size = new Vector2(70000, 70000) }, _ground, false);
        land.Position = new Vector3(2000, 0, -5000);
    }

    /// <summary>How many metres across the picture of the town's streets is. The wall is inside it everywhere.</summary>
    const float TownMapSpan = 1680;

    /// <summary>
    /// The town's streets and square as a picture the ground shader reads: in red, how far each spot is from the edge
    /// of the nearest street (from five metres inside it to thirty-five outside), and in green the same for the square.
    /// </summary>
    static ImageTexture TownMap()
    {
        const int size = 2048;
        float metres = TownMapSpan / size;
        var street = new float[size * size]; var square = new float[size * size];
        Array.Fill(street, 35f); Array.Fill(square, 35f);
        void Stroke(float[] into, Point a, Point b, float half)
        {
            int x0 = (int)((Math.Min(a.X, b.X) - 36 - half + TownMapSpan / 2) / metres), x1 = (int)((Math.Max(a.X, b.X) + 36 + half + TownMapSpan / 2) / metres);
            int y0 = (int)((Math.Min(a.Y, b.Y) - 36 - half + TownMapSpan / 2) / metres), y1 = (int)((Math.Max(a.Y, b.Y) + 36 + half + TownMapSpan / 2) / metres);
            for (int y = Math.Max(0, y0); y <= Math.Min(size - 1, y1); y++)
                for (int x = Math.Max(0, x0); x <= Math.Min(size - 1, x1); x++)
                {
                    var p = new Point((x + 0.5) * metres - TownMapSpan / 2, (y + 0.5) * metres - TownMapSpan / 2);
                    float d = (float)TownPlan.FromLine(p, a, b) - half;
                    if (d < into[y * size + x]) into[y * size + x] = d;
                }
        }
        for (int i = 0; i < TownPlan.Square.Length; i++) Stroke(square, TownPlan.Square[i], TownPlan.Square[(i + 1) % TownPlan.Square.Length], 0);
        var bytes = new byte[size * size * 2];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int k = y * size + x;
                float sq = square[k];
                if (TownPlan.OnSquare(new Point((x + 0.5) * metres - TownMapSpan / 2, (y + 0.5) * metres - TownMapSpan / 2))) sq = -sq;      // inside the square counts below nothing, however far from its edge
                bytes[k * 2] = (byte)Math.Clamp((street[k] + 5) / 40 * 255, 0, 255);
                bytes[k * 2 + 1] = (byte)Math.Clamp((sq + 5) / 40 * 255, 0, 255);
            }
        return ImageTexture.CreateFromImage(Image.CreateFromData(size, size, false, Image.Format.Rg8, bytes));
    }

    public void SetSeason(int season) => _ground.SetShaderParameter("season", (float)season);

    // ---- stone and timber ----

    /// <summary>The wall goes from tower to tower as the town plan has it, nearer the market here and further there, with a gatehouse over each road.</summary>
    void Wall(MeshBuilder b, MeshBuilder warm)
    {
        var corners = TownPlan.Wall;
        for (int i = 0; i < corners.Length; i++)
        {
            Point from = corners[i], to = corners[(i + 1) % corners.Length];
            var mid = Map.Between(from, to, 0.5);
            float out_ = (float)Math.Atan2(to.Y - from.Y, to.X - from.X) - Mathf.Pi / 2, length = (float)Map.Distance(from, to);
            Tower(b, warm, from, (float)Math.Atan2(from.Y, from.X));
            b.Xf = warm.Xf = At(mid, out_);
            if (TownPlan.Gates.Any(gate => Map.Distance(gate, mid) < 2))
            {
                // The gatehouse: a room over the road, between the two towers.
                b.Box(new Vector3(0, 6.2f, 0), new Vector3(3.4f, 2.6f, length - 9f), Pal.Stone);
                b.Roof(new Vector3(0, 8.8f, 0), 4.6f, length - 8f, 2.4f, Pal.Slate, Pal.Timber);
                warm.Box(new Vector3(1.75f, 6.9f, 0), new Vector3(0.12f, 0.9f, 0.7f), Pal.Warm);
                warm.Box(new Vector3(-1.75f, 6.9f, 0), new Vector3(0.12f, 0.9f, 0.7f), Pal.Warm);
                continue;
            }
            b.Box(Vector3.Zero, new Vector3(2.6f, 7.5f, length), Pal.Stone);
            b.Box(new Vector3(0.95f, 7.5f, 0), new Vector3(0.7f, 1.1f, length), Pal.StoneDark);
        }
        b.Xf = warm.Xf = Transform3D.Identity;
    }

    static void Tower(MeshBuilder b, MeshBuilder warm, Point at, float angle)
    {
        b.Xf = warm.Xf = At(at, angle);
        b.Lathe(Vector3.Zero, 8, Pal.Stone, (4.6f, 0), (4.2f, 12.5f), (4.9f, 12.5f), (4.9f, 14f));
        b.Lathe(new Vector3(0, 14f, 0), 8, Pal.Slate, (5.4f, 0), (0, 6f));
        warm.Box(new Vector3(4.35f, 9f, 0), new Vector3(0.3f, 1.3f, 0.7f), Pal.Warm);
    }

    static void Bridge(MeshBuilder b, MeshBuilder warm, Point at, float yaw)
    {
        b.Xf = warm.Xf = At(at, yaw);
        b.Box(new Vector3(0, -0.5f, 0), new Vector3(9, 0.56f, 84), Pal.Stone);
        foreach (float side in new[] { -4.6f, 4.6f })
        {
            b.Box(new Vector3(side, 0, 0), new Vector3(0.7f, 1.2f, 84), Pal.StoneDark);
            foreach (float z in new[] { -20f, 0f, 20f })
                b.Lathe(new Vector3(side * 1.25f, 0, z), 4, Pal.StoneDark, (1.9f, 0), (1.5f, 1.1f), (0, 1.6f));
            foreach (float z in new[] { -41f, 41f })
            {
                b.Box(new Vector3(side, 1.2f, z), new Vector3(0.26f, 2.3f, 0.26f), Pal.Timber);
                warm.Box(new Vector3(side, 3.5f, z), new Vector3(0.5f, 0.6f, 0.5f), Pal.Warm);
            }
        }
        b.Xf = warm.Xf = Transform3D.Identity;
    }

    /// <summary>The market's stalls stand where the town plan has them: along the edges of the square, in rows with gaps.</summary>
    public static int Stalls => TownPlan.Stalls.Length;
    /// <summary>Where a customer stands at a stall: before its counter, on the side of the square.</summary>
    public static Point StallFront(int n) => TownPlan.Stalls[n].Front;

    static void Market(MeshBuilder b, MeshBuilder warm)
    {
        // The gibbet on its mound, in the middle of everything.
        b.Lathe(Vector3.Zero, 9, Pal.StoneDark, (4.2f, 0), (3.2f, 0.7f), (0, 0.9f));
        b.Box(new Vector3(0, 0.7f, 0), new Vector3(0.5f, 6.2f, 0.5f), Pal.Timber);
        b.Box(new Vector3(1.3f, 6.4f, 0), new Vector3(3.4f, 0.4f, 0.4f), Pal.Timber);
        b.Box(new Vector3(2.5f, 4.6f, 0), new Vector3(0.07f, 1.8f, 0.07f), Pal.Iron);
        b.Lathe(new Vector3(2.5f, 2.5f, 0), 6, Pal.Iron, (0.1f, 0), (0.6f, 0.3f), (0.6f, 1.8f), (0.1f, 2.1f));
        b.Lathe(new Vector3(13, 0, 19), 10, Pal.Stone, (1.9f, 0), (1.9f, 1.1f), (1.5f, 1.1f), (1.5f, 0.3f));      // the well

        var cream = new Color(0.72f, 0.66f, 0.52f);
        var awnings = new[] { (new Color(0.5f, 0.2f, 0.18f), cream), (new Color(0.24f, 0.36f, 0.3f), cream), (new Color(0.62f, 0.5f, 0.26f), new Color(0.4f, 0.3f, 0.22f)) };
        var goods = new[] { new Color(0.66f, 0.5f, 0.3f), new Color(0.3f, 0.45f, 0.22f), new Color(0.55f, 0.2f, 0.16f), new Color(0.5f, 0.5f, 0.55f), new Color(0.4f, 0.3f, 0.5f) };
        int n = 0;
        foreach (var stall in TownPlan.Stalls)
            {
                b.Xf = warm.Xf = At(stall.At, (float)stall.Facing);     // the counter faces the square
                var (c1, c2) = awnings[n % awnings.Length];
                foreach (float x in new[] { -1.6f, 1.6f })
                    foreach (float z in new[] { -2.3f, 2.3f })
                        b.Box(new Vector3(x, 0, z), new Vector3(0.16f, x < 0 ? 3.1f : 2.35f, 0.16f), Pal.Timber);
                b.Box(new Vector3(1.1f, 0, 0), new Vector3(1.0f, 0.95f, 4.4f), Pal.Wood);
                for (int k = 0; k < 4; k++) b.Box(new Vector3(1.1f, 0.95f, -1.6f + k * 1.07f), new Vector3(0.7f, 0.28f, 0.8f), goods[(n + k) % goods.Length]);
                for (int k = 0; k < 6; k++)
                {
                    float z0 = -2.5f + k * 5f / 6, z1 = z0 + 5f / 6;
                    b.Quad(new Vector3(-1.8f, 3.15f, z0), new Vector3(-1.8f, 3.15f, z1), new Vector3(2.1f, 2.3f, z1), new Vector3(2.1f, 2.3f, z0), k % 2 == 0 ? c1 : c2);
                }
                b.Quad(new Vector3(-1.7f, 0.2f, -2.4f), new Vector3(-1.7f, 0.2f, 2.4f), new Vector3(-1.7f, 3.1f, 2.4f), new Vector3(-1.7f, 3.1f, -2.4f), c2.Mul(0.6f));
                warm.Box(new Vector3(1.3f, 1.9f, 1.9f), new Vector3(0.28f, 0.36f, 0.28f), Pal.Warm);
                n++;
            }
        b.Xf = warm.Xf = Transform3D.Identity;
    }

    static void StreetLamps(MeshBuilder b, MeshBuilder warm)
    {
        // Along the roads to the gates, on one side or the other, at no set distance apart.
        var rng = new Random(17);
        foreach (var street in TownPlan.Streets)
            for (int i = 2 + rng.Next(3); street.Main && i < street.Line.Length - 1; i += 3 + rng.Next(4))
            {
                Point here = street.Line[i], next = street.Line[i + 1];
                double a = Math.Atan2(next.Y - here.Y, next.X - here.X), side = rng.Next(2) == 0 ? 5.6 : -5.6;
                var at = new Point(here.X - side * Math.Sin(a), here.Y + side * Math.Cos(a));
                if (TownPlan.StreetDistance(at) < 4.6) continue;        // a lane comes in here
                b.Xf = warm.Xf = At(at, (float)a + (side > 0 ? -Mathf.Pi / 2 : Mathf.Pi / 2));
                b.Box(Vector3.Zero, new Vector3(0.22f, 3.4f, 0.22f), Pal.Timber);
                b.Box(new Vector3(0.45f, 3.2f, 0), new Vector3(1.0f, 0.14f, 0.14f), Pal.Timber);
                warm.Box(new Vector3(0.85f, 2.55f, 0), new Vector3(0.34f, 0.5f, 0.34f), Pal.Warm);
            }
        b.Xf = warm.Xf = Transform3D.Identity;
    }

    static void Rock(MeshBuilder b, float r, float h, Color c) => b.Lathe(Vector3.Zero, 6, c, (r, 0), (r * 0.92f, h * 0.45f), (r * 0.55f, h * 0.85f), (0, h));

    static void Mine(MeshBuilder b, MeshBuilder warm)
    {
        var rng = new Random(5);
        var crag = new Point(Map.Mine.X + 108, Map.Mine.Y + 15);
        for (int i = 0; i < 18; i++)
        {
            double a = rng.NextDouble() * Math.Tau, d = rng.NextDouble() * 50;
            float r = 14 + (float)rng.NextDouble() * 24, h = r * (0.9f + (float)rng.NextDouble());
            b.Xf = At(new Point(crag.X + d * Math.Cos(a) * 0.7, crag.Y + d * Math.Sin(a) * 1.7), (float)rng.NextDouble() * 6);
            Rock(b, r, h, i % 2 == 0 ? Pal.Stone : Pal.StoneDark);
        }
        // The adit: a timber frame in the rock face, looking back toward the bridge.
        b.Xf = warm.Xf = At(new Point(Map.Mine.X + 62, Map.Mine.Y), 0);
        b.Box(new Vector3(0, 0, -2.3f), new Vector3(0.5f, 4.2f, 0.5f), Pal.Timber);
        b.Box(new Vector3(0, 0, 2.3f), new Vector3(0.5f, 4.2f, 0.5f), Pal.Timber);
        b.Box(new Vector3(0, 4.2f, 0), new Vector3(0.6f, 0.5f, 5.6f), Pal.Timber);
        b.Box(new Vector3(1.4f, 0, 0), new Vector3(2.4f, 4.2f, 4.2f), Pal.Void);
        warm.Box(new Vector3(-0.5f, 2.9f, 2.3f), new Vector3(0.3f, 0.45f, 0.3f), Pal.Warm);
        // Spoil heaps where the miners sort ore.
        for (int i = 0; i < 7; i++)
        {
            b.Xf = At(Offset(Map.Mine, 66 + i % 3 * 6, 2.2 + i * 0.55), i * 1.3f);
            Rock(b, 3 + i % 3, 2.2f + i % 2, Pal.StoneDark.Mul(0.8f));
        }
        b.Xf = warm.Xf = Transform3D.Identity;
    }

    static void Camp(MeshBuilder b, MeshBuilder warm, MeshBuilder teal)
    {
        var rng = new Random(9);
        // Hide tents wherever a troll family pitched one: in knots, at no set distance, each door toward its own knot's fire.
        var knots = new List<Point>();
        for (int k = 0; k < 5; k++) knots.Add(Offset(Map.Camp, 50 + 120 * rng.NextDouble(), rng.NextDouble() * Math.Tau));
        var tents = new List<Point>();
        for (int tries = 0; tents.Count < 17 && tries < 400; tries++)
        {
            var knot = knots[rng.Next(knots.Count)];
            var at = Offset(knot, 16 + 34 * rng.NextDouble(), rng.NextDouble() * Math.Tau);
            if (Map.Distance(at, Map.Camp) > 196 || Map.Distance(at, Map.Camp) < 22 || tents.Any(t => Map.Distance(t, at) < 17)) continue;
            tents.Add(at);
            float s = 0.9f + (float)rng.NextDouble() * 0.7f, a = (float)(Math.Atan2(knot.Y - at.Y, knot.X - at.X) + (rng.NextDouble() - 0.5) * 0.9);
            b.Xf = At(at, a);
            b.Lathe(Vector3.Zero, 7, rng.Next(2) == 0 ? Pal.Hide : Pal.Hide.Mul(0.8f), (6 * s, 0), (4.4f * s, 4.5f * s), (0.6f * s, 8.5f * s));
            b.Box(new Vector3(0, 7.5f * s, 0), new Vector3(0.25f, 3f, 0.25f), Pal.Bark);
            b.Box(new Vector3(5.0f * s, 0, 0), new Vector3(1.2f, 3.4f * s, 2.6f * s), Pal.Void);
        }
        // A palisade of sharpened trunks round the lot of it, following the ground and nobody's plan: it bulges, the
        // trunks are of all heights, some lean, and stretches have fallen or were never finished. Open toward the track down to the bridge.
        double way = Math.Atan2(Map.EastBridge.Y - Map.Camp.Y, Map.EastBridge.X - Map.Camp.X);
        double p1 = rng.NextDouble() * Math.Tau, p2 = rng.NextDouble() * Math.Tau, p3 = rng.NextDouble() * Math.Tau;
        for (double a = 0; a < Math.Tau;)
        {
            double r = 214 + 17 * Math.Sin(2 * a + p1) + 11 * Math.Sin(3 * a + p2) + 6 * Math.Sin(7 * a + p3) + 1.6 * (rng.NextDouble() - 0.5);
            bool gap = Math.Abs(Mathf.Wrap(a - way, -Math.PI, Math.PI)) < 0.1 || Math.Sin(5 * a + p2) > 0.93;
            if (!gap)
            {
                float h = 5.6f + 2.6f * (float)rng.NextDouble(), w = 0.55f + 0.35f * (float)rng.NextDouble();
                b.Xf = At(Offset(Map.Camp, r, a), (float)a) * new Transform3D(new Basis(Vector3.Right, (float)(rng.NextDouble() - 0.5) * 0.22f), Vector3.Zero);
                b.Lathe(Vector3.Zero, 5, Pal.Bark.Mul(0.85f + 0.3f * (float)rng.NextDouble()), (w, 0), (w * 0.8f, h * 0.78f), (0, h));
            }
            a += (1.1 + 1.1 * rng.NextDouble()) / r;
        }
        void Fire(Point at, float size)
        {
            b.Xf = warm.Xf = At(at);
            for (int k = 0; k < 5; k++) b.Box(new Vector3(Mathf.Cos(k * 1.26f) * size, 0, Mathf.Sin(k * 1.26f) * size), new Vector3(0.5f * size, 0.5f * size, 0.5f * size), Pal.Bark);
            warm.Lathe(Vector3.Zero, 6, Pal.Warm, (0.9f * size, 0), (0.55f * size, 0.9f * size), (0, 2.2f * size));
        }
        Fire(Map.Camp, 2.6f);
        foreach (var knot in knots) Fire(knot, 0.8f + 0.6f * (float)rng.NextDouble());
        for (int i = 0; i < 3; i++)
        {
            double a = rng.NextDouble() * Math.Tau;
            b.Xf = teal.Xf = At(Offset(Map.Camp, 19 + 16 * rng.NextDouble(), a), (float)a + Mathf.Pi + (float)(rng.NextDouble() - 0.5));
            b.Box(Vector3.Zero, new Vector3(1.6f, 6f + 3f * (float)rng.NextDouble(), 2.6f), Pal.StoneDark, 0.55f);
            teal.Box(new Vector3(0.66f, 3.2f, 0), new Vector3(0.12f, 1.1f, 1.0f), Pal.Teal);
        }
        b.Xf = warm.Xf = teal.Xf = Transform3D.Identity;
    }

    static void Tents(MeshBuilder b, MeshBuilder warm)
    {
        for (int i = 0; i < 34; i++)
        {
            b.Xf = At(Map.Scatter(i * 6 + 2, TentField, 5.2), i * 1.7f);
            b.Roof(Vector3.Zero, 3.2f, 4.2f, 2.3f, i % 3 == 0 ? Pal.Canvas.Mul(0.7f) : Pal.Canvas, Pal.Canvas.Mul(0.45f));
        }
        b.Xf = warm.Xf = At(TentField);
        warm.Lathe(new Vector3(2, 0, 2), 6, Pal.Warm, (0.7f, 0), (0.4f, 0.7f), (0, 1.6f));
        b.Xf = warm.Xf = Transform3D.Identity;
    }

    static void StoneCircle(MeshBuilder b, MeshBuilder teal)
    {
        // Old stones, set up by eye long ago: no two the same distance apart or the same way round, and one has gone.
        var rng = new Random(23);
        for (int i = 0; i < 7; i++)
        {
            if (i == 4) continue;
            float a = Mathf.Tau * (i + 0.7f * (float)rng.NextDouble()) / 7, h = 4 + 3.4f * (float)rng.NextDouble();
            b.Xf = teal.Xf = At(Offset(MarshCentre, 20 + 9 * rng.NextDouble(), a), a + Mathf.Pi + (float)(rng.NextDouble() - 0.5) * 0.8f);
            b.Box(Vector3.Zero, new Vector3(1.3f, h, 2.4f), Pal.StoneDark, 0.6f);
            teal.Box(new Vector3(0.55f, h * 0.45f, 0), new Vector3(0.12f, 0.9f, 0.9f), Pal.Teal);
        }
        b.Xf = teal.Xf = At(MarshCentre, 0.4f);
        b.Box(Vector3.Zero, new Vector3(2.2f, 9.5f, 3.2f), Pal.StoneDark, 0.5f);
        teal.Box(new Vector3(0.92f, 4f, 0), new Vector3(0.12f, 1.6f, 1.3f), Pal.Teal);
        teal.Box(new Vector3(-0.92f, 4f, 0), new Vector3(0.12f, 1.6f, 1.3f), Pal.Teal);
        b.Xf = teal.Xf = Transform3D.Identity;
    }

    static void Outbuildings(MeshBuilder b)
    {
        var rng = new Random(3);
        for (int i = 0; i < 9; i++)         // log piles where the woodcutters work. The barns among the fields are kit buildings: see TownPlan.Landmarks.
        {
            b.Xf = At(Map.Scatter(i * 23 + 4, Map.Forest, 22), (float)rng.NextDouble() * 6);
            b.Box(Vector3.Zero, new Vector3(2.6f, 1.7f, 7.5f), Pal.Bark.Mul(1.5f), 0.55f);
        }
        b.Xf = Transform3D.Identity;
    }

    // ---- the edge of the built-up town, which moves as houses are added ----

    int _houseCount = -1, _wornAt = int.MinValue;
    ImageTexture? _worn, _wornFine;

    /// <summary>Paints trodden earth and gardens as far out as the houses reach.</summary>
    public void UpdateHouses(Frame f)
    {
        if (f.Ground.Length == Tread.Wide * Tread.Deep && f.GroundVersion != _wornAt)
        {
            // Where feet have worn the grass away. Nobody laid these paths out: they are wherever people chose to walk.
            _wornAt = f.GroundVersion;
            var image = Image.CreateFromData(Tread.Wide, Tread.Deep, false, Image.Format.R8, f.Ground);
            if (_worn == null) _ground.SetShaderParameter("worn", _worn = ImageTexture.CreateFromImage(image)); else _worn.Update(image);
            _ground.SetShaderParameter("worn_box", new Vector4(Tread.West, Tread.North, Tread.Wide * Tread.Cell, Tread.Deep * Tread.Cell));
            if (f.TownGround.Length == Ground.TownSide * Ground.TownSide)
            {
                var fine = Image.CreateFromData(Ground.TownSide, Ground.TownSide, false, Image.Format.R8, f.TownGround);
                if (_wornFine == null) _ground.SetShaderParameter("worn_fine", _wornFine = ImageTexture.CreateFromImage(fine)); else _wornFine.Update(fine);
                _ground.SetShaderParameter("fine_box", new Vector4(Ground.TownAt, Ground.TownAt, -2 * Ground.TownAt, -2 * Ground.TownAt));
            }
        }
        if (f.HouseStages.Length == _houseCount) return;
        _houseCount = f.HouseStages.Length;
        double furthest = TownPlan.SquareRadius + 40;      // the town reaches as far as its furthest house
        foreach (var home in f.Homes) if (home.Design.Drawn) furthest = Math.Max(furthest, TownPlan.Radius(home.Place.At));
        _ground.SetShaderParameter("town_radius", (float)furthest + 16f);
    }

    /// <summary>Lanterns and fires burn brighter as the daylight goes.</summary>
    public void SetTime(float day)
    {
        _warmMat.SetShaderParameter("glow", Mathf.Lerp(3.4f, 1.8f, day));
        _tealMat.SetShaderParameter("glow", Mathf.Lerp(3f, 1.4f, day));
        foreach (var (light, energy) in _lamps) light.LightEnergy = energy * (1 - 0.85f * day);
    }

    // ---- trees, rocks and toadstools ----

    static double RiverDistance(double x, double y)
    {
        double dx = x - Map.RiverEast, dy = y - Map.RiverNorth, corner = Math.Sqrt(dx * dx + dy * dy);
        return Math.Min(x < Map.RiverEast ? Math.Abs(dy) : corner, y < Map.RiverNorth ? Math.Abs(dx) : corner);
    }

    static double RoadDistance(Point p, Point a, Point b)
    {
        double bx = b.X - a.X, by = b.Y - a.Y, t = Math.Clamp(((p.X - a.X) * bx + (p.Y - a.Y) * by) / (bx * bx + by * by), 0, 1);
        return Map.Distance(p, new Point(a.X + bx * t, a.Y + by * t));
    }

    void Plant()
    {
        var oak = new MeshBuilder();        // kept under fifty triangles: there are tens of thousands of these
        oak.Lathe(Vector3.Zero, 4, Pal.Bark, (0.6f, 0), (0.38f, 3.2f), (0, 5.8f));
        oak.Leaf = true;
        oak.Lathe(new Vector3(0, 3.2f, 0), 5, Pal.Leaf, (0, 0), (3.0f, 1.3f), (2.7f, 3.4f), (0, 5.3f));
        oak.Lathe(new Vector3(1.7f, 2.7f, 1.0f), 4, Pal.LeafDark, (0, 0), (2.0f, 1.0f), (1.7f, 2.2f), (0, 3.2f));

        var pine = new MeshBuilder();
        pine.Lathe(Vector3.Zero, 4, Pal.Bark, (0.4f, 0), (0.25f, 3.5f));
        pine.Leaf = true;
        pine.Lathe(new Vector3(0, 2.0f, 0), 5, Pal.Pine, (2.4f, 0), (0.9f, 3.2f));
        pine.Lathe(new Vector3(0, 4.4f, 0), 5, Pal.Pine.Mul(1.15f), (1.9f, 0), (0.6f, 3f));
        pine.Lathe(new Vector3(0, 6.8f, 0), 5, Pal.Pine, (1.3f, 0), (0, 3.2f));

        var dead = new MeshBuilder();
        dead.Lathe(Vector3.Zero, 5, Pal.Bark.Mul(0.8f), (0.5f, 0), (0.3f, 3.2f), (0.12f, 6.5f), (0, 7));
        dead.Xf = new Transform3D(new Basis(Vector3.Back, 0.9f), new Vector3(0, 3.2f, 0));
        dead.Box(Vector3.Zero, new Vector3(0.18f, 2.6f, 0.18f), Pal.Bark.Mul(0.8f));
        dead.Xf = new Transform3D(new Basis(Vector3.Right, -0.8f), new Vector3(0, 4.4f, 0));
        dead.Box(Vector3.Zero, new Vector3(0.14f, 2.1f, 0.14f), Pal.Bark.Mul(0.8f));

        var toadstool = new MeshBuilder();
        toadstool.Lathe(Vector3.Zero, 6, Pal.Pale.Mul(0.85f), (0.35f, 0), (0.25f, 1.6f));
        toadstool.Lathe(new Vector3(0, 1.5f, 0), 8, Pal.Pale, (0.25f, 0), (1.5f, 0.15f), (1.2f, 0.7f), (0, 1.0f));

        var rock = new MeshBuilder();
        Rock(rock, 1, 0.8f, Pal.Stone);

        var rng = new Random(11);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        Transform3D Place(Point p, float scale) => new(new Basis(Vector3.Up, R(0, 6.28f)).Scaled(Vector3.One * scale), Main.V(p));
        Color LeafTint() { float k = R(0.8f, 1.2f); return rng.Next(14) == 0 ? new Color(1.5f, 0.95f, 0.6f) : rng.Next(10) == 0 ? new Color(1.25f, 1.05f, 0.6f) : new Color(k, k, k); }
        static bool Clump(Point p) => Math.Sin(p.X * 0.004 + 1.3) + Math.Sin(p.Y * 0.005 + 0.7) + Math.Sin((p.X + p.Y) * 0.003) > 0;
        var raidTurn = new Point(700, -800);
        bool Clear(Point p, double river = 55) =>
            RiverDistance(p.X, p.Y) > river && Map.Distance(p, MarshCentre) > 34
            && RoadDistance(p, Map.NorthBridge, Map.RoadEnd) > 14 && RoadDistance(p, Map.EastBridge, Map.Mine) > 16 && RoadDistance(p, Map.EastBridge, Map.Camp) > 12
            && RoadDistance(p, TownPlan.Gate(7), Map.Farms) > 12 && RoadDistance(p, Map.EastBridge, raidTurn) > 10 && RoadDistance(p, raidTurn, Map.Of(Site.Farms)) > 10
            && Map.Distance(p, Map.WoodYard) > Map.YardRadius && Map.Distance(p, Map.QuarryYard) > Map.YardRadius;

        var oaks = new List<(Transform3D, Color)>(); var pines = new List<(Transform3D, Color)>(); var deads = new List<(Transform3D, Color)>();
        var toadstools = new List<(Transform3D, Color)>(); var rocks = new List<(Transform3D, Color)>();

        var stump = new MeshBuilder();
        stump.Lathe(Vector3.Zero, 5, Pal.Bark.Mul(1.5f), (0.55f, 0), (0.45f, 0.7f), (0, 0.75f));
        var stumps = new List<(Transform3D, Color)>();
        for (int i = 0; i < 46000; i++)     // the thick woods north of the river, felled where the woodcutters work
        {
            var p = new Point(R(WoodsWest, 1190), R(1210, WoodsNorth));
            if (!Clear(p, 50)) continue;
            double felled = Map.Distance(p, Map.Forest);
            if (felled < 330 && rng.NextDouble() > 0.12 + felled / 330 * 0.3) { if (i % 3 == 0) stumps.Add((Place(p, R(0.8f, 1.5f)), Pal.White)); continue; }
            if (rng.Next(10) < 7) oaks.Add((Place(p, R(1.2f, 2.3f)), LeafTint())); else pines.Add((Place(p, R(1.2f, 2.4f)), LeafTint()));
        }
        for (int i = 0; i < 9000; i++)      // thinner woods beyond
        {
            var p = new Point(R(-4200, 1190), R(1210, 5200));
            if (p.X > WoodsWest && p.Y < WoodsNorth || !Clear(p, 50)) continue;
            if (!Clump(p) && rng.Next(3) != 0) continue;
            if (rng.Next(10) < 6) oaks.Add((Place(p, R(1.2f, 2.3f)), LeafTint())); else pines.Add((Place(p, R(1.2f, 2.4f)), LeafTint()));
        }
        for (int i = 0; i < 4200; i++)      // copses in the lowlands south and west
        {
            var p = new Point(R(-4600, 1190), R(-4600, 1090));
            if (TownPlan.Radius(p) < 1130 || Map.Distance(p, Map.Farms) < FarmRadius + 45 || Map.Distance(p, TentField) < 90 || Map.Distance(p, MarshCentre) < MarshRadius || !Clear(p)) continue;
            if (!Clump(p) && rng.Next(5) != 0) continue;
            oaks.Add((Place(p, R(0.9f, 1.7f)), LeafTint()));
        }
        for (int i = 0; i < 5200; i++)      // the highlands east of the river: scree, crags and a few pines
        {
            var p = new Point(R(1310, 8200), R(-4200, 6200));
            if (!Clear(p) || Map.Distance(p, Map.Mine) < 62 || Map.Distance(p, new Point(Map.Mine.X + 108, Map.Mine.Y + 15)) < 60 || Map.Distance(p, Map.Camp) < 235) continue;
            if (i % 4 == 0) pines.Add((Place(p, R(1f, 2.1f)), LeafTint()));
            else { float k = R(0.75f, 1.1f); rocks.Add((Place(p, R(1f, 7f) * (Clump(p) ? 1.6f : 1)), new Color(k, k, k * 1.03f))); }
        }
        for (int i = 0; i < 80; i++)        // the old quarry: a field of rock just over the east bridge, south of the mine road
        {
            var p = Offset(Map.Quarry, R(0, (float)Map.QuarryRadius), R(0, 6.28f));
            if (!Clear(p)) continue;
            float k = R(0.8f, 1.05f);
            rocks.Add((Place(p, R(1.2f, 3.6f)), new Color(k, k, k * 1.03f)));
        }
        for (int i = 0; i < 420; i++)       // the marsh: drowned trees and giant toadstools
        {
            var p = Offset(MarshCentre, R(34, MarshRadius), R(0, 6.28f));
            if (!Clear(p)) continue;
            if (i % 3 != 0) deads.Add((Place(p, R(0.8f, 1.6f)), Pal.White)); else toadstools.Add((Place(p, R(0.7f, 2.6f)), new Color(R(0.85f, 1), R(0.8f, 1), R(0.8f, 1))));
        }
        for (int i = 0; i < 160; i++)       // toadstools along the forest edge
        {
            var p = new Point(R(-2000, 1100), R(1215, 1420));
            if (Clear(p, 48)) toadstools.Add((Place(p, R(0.6f, 2.2f)), new Color(R(0.85f, 1), R(0.8f, 1), R(0.8f, 1))));
        }

        // Planted in half-kilometre squares, so that woods out of sight cost nothing to draw. Trees and rocks that can
        // be worked are also told to the gatherer one by one, so that any of them can be felled or quarried.
        var gather = GetParent().GetNodeOrNull<Gather>("Gather");
        Mesh Grow(MeshBuilder builder, List<(Transform3D Xf, Color Tint)> items, float rough, Gather.Kind? kind = null)
        {
            var mesh = builder.Build();
            var material = Solid(rough);
            if (kind is Gather.Kind.Oak or Gather.Kind.Pine) _leafy.Add(material);
            if (kind is { } look) gather?.SetLook(look, mesh, material);
            foreach (var square in items.GroupBy(t => (Mathf.FloorToInt(t.Xf.Origin.X / 500), Mathf.FloorToInt(t.Xf.Origin.Z / 500))))
            {
                var mm = NewMm();
                mm.Mesh = mesh;
                var here = square.ToList();
                Fill(mm, here);
                AddMany(mm, material);
                if (kind is { } k && gather != null) for (int i = 0; i < here.Count; i++) gather.Add(k, here[i].Xf, here[i].Tint, mm, i);
            }
            return mesh;
        }
        Grow(oak, oaks, 0.9f, Gather.Kind.Oak); Grow(pine, pines, 0.9f, Gather.Kind.Pine); Grow(dead, deads, 0.9f); Grow(toadstool, toadstools, 0.6f); Grow(rock, rocks, 0.8f, Gather.Kind.Rock);
        gather?.SetStump(Grow(stump, stumps, 0.9f), Solid(0.9f));
        GD.Print($"Scenery: {oaks.Count} oaks, {pines.Count} pines, {rocks.Count} rocks, {deads.Count} dead trees, {toadstools.Count} toadstools, {stumps.Count} stumps");
    }
}
