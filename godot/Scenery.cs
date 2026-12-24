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
        StreetLamps(props, warm);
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
            (TownPlan.Gate(3), Map.NorthBridge, 5), (Map.NorthBridge, Map.Forest, 4.5f), (Map.Forest, Map.RoadEnd, 4),
            (TownPlan.Gate(0), Map.EastBridge, 5), (Map.EastBridge, Map.Mine, 4.5f), (Map.EastBridge, Map.Camp, 2.2f),
            (TownPlan.Gate(7), Map.Farms, 4), (Map.EastBridge, raidTurn, 1.8f), (raidTurn, Map.Of(Site.Farms), 1.8f),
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
        _ground.SetShaderParameter("wall_radius", (float)TownPlan.WallRadius);
        _ground.SetShaderParameter("streets", new Vector2((float)TownPlan.FirstStreet, (float)TownPlan.StreetGap));
        _ground.SetShaderParameter("farms", new Vector3((float)Map.Farms.X, (float)Map.Farms.Y, FarmRadius));
        _ground.SetShaderParameter("marsh", new Vector3((float)MarshCentre.X, (float)MarshCentre.Y, MarshRadius));
        _ground.SetShaderParameter("river", new Vector2((float)Map.RiverEast, (float)Map.RiverNorth));
        _ground.SetShaderParameter("forest", new Vector4(WoodsWest, 1190, 1210, WoodsNorth));
        var land = Add(new PlaneMesh { Size = new Vector2(70000, 70000) }, _ground, false);
        land.Position = new Vector3(2000, 0, -5000);
    }

    public void SetSeason(int season) => _ground.SetShaderParameter("season", (float)season);

    // ---- stone and timber ----

    void Wall(MeshBuilder b, MeshBuilder warm)
    {
        float radius = (float)TownPlan.WallRadius, open = 11f / radius;
        int gates = TownPlan.Avenues;
        for (int g = 0; g < gates; g++)
        {
            float a0 = Mathf.Tau * g / gates + open, a1 = Mathf.Tau * (g + 1) / gates - open;
            Tower(b, warm, radius, a0);
            Tower(b, warm, radius, a1);
            const int parts = 12;
            for (int i = 0; i < parts; i++)
            {
                float s = Mathf.Lerp(a0, a1, (float)i / parts), e = Mathf.Lerp(a0, a1, (float)(i + 1) / parts), mid = (s + e) / 2;
                float length = 2 * radius * Mathf.Sin((e - s) / 2) + 0.5f;
                b.Xf = At(TownPlan.Polar(radius, mid), mid);
                b.Box(Vector3.Zero, new Vector3(2.6f, 7.5f, length), Pal.Stone);
                b.Box(new Vector3(0.95f, 7.5f, 0), new Vector3(0.7f, 1.1f, length), Pal.StoneDark);
            }
            float gate = Mathf.Tau * g / gates;
            b.Xf = warm.Xf = At(TownPlan.Polar(radius, gate), gate);
            b.Box(new Vector3(0, 6.2f, 0), new Vector3(3.4f, 2.6f, 13f), Pal.Stone);
            b.Roof(new Vector3(0, 8.8f, 0), 4.6f, 14f, 2.4f, Pal.Slate, Pal.Timber);
            warm.Box(new Vector3(1.75f, 6.9f, 0), new Vector3(0.12f, 0.9f, 0.7f), Pal.Warm);
            warm.Box(new Vector3(-1.75f, 6.9f, 0), new Vector3(0.12f, 0.9f, 0.7f), Pal.Warm);
        }
        b.Xf = warm.Xf = Transform3D.Identity;
    }

    static void Tower(MeshBuilder b, MeshBuilder warm, float radius, float angle)
    {
        b.Xf = warm.Xf = At(TownPlan.Polar(radius, angle), angle);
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

    /// <summary>The market has two stalls to each avenue, numbered round the square from the east.</summary>
    public const int Stalls = TownPlan.Avenues * 2;
    static float StallAngle(int n) => Mathf.DegToRad(n / 2 * 30 + (n % 2 == 0 ? 10 : 20));
    /// <summary>Where a customer stands at a stall: before its counter, on the side of the square.</summary>
    public static Point StallFront(int n) => TownPlan.Polar(54.6, StallAngle(n));

    static void Market(MeshBuilder b, MeshBuilder warm)
    {
        // The gibbet on its mound, in the middle of everything.
        b.Lathe(Vector3.Zero, 9, Pal.StoneDark, (4.2f, 0), (3.2f, 0.7f), (0, 0.9f));
        b.Box(new Vector3(0, 0.7f, 0), new Vector3(0.5f, 6.2f, 0.5f), Pal.Timber);
        b.Box(new Vector3(1.3f, 6.4f, 0), new Vector3(3.4f, 0.4f, 0.4f), Pal.Timber);
        b.Box(new Vector3(2.5f, 4.6f, 0), new Vector3(0.07f, 1.8f, 0.07f), Pal.Iron);
        b.Lathe(new Vector3(2.5f, 2.5f, 0), 6, Pal.Iron, (0.1f, 0), (0.6f, 0.3f), (0.6f, 1.8f), (0.1f, 2.1f));
        b.Lathe(new Vector3(-20, 0, 16), 10, Pal.Stone, (1.9f, 0), (1.9f, 1.1f), (1.5f, 1.1f), (1.5f, 0.3f));

        var cream = new Color(0.72f, 0.66f, 0.52f);
        var awnings = new[] { (new Color(0.5f, 0.2f, 0.18f), cream), (new Color(0.24f, 0.36f, 0.3f), cream), (new Color(0.62f, 0.5f, 0.26f), new Color(0.4f, 0.3f, 0.22f)) };
        var goods = new[] { new Color(0.66f, 0.5f, 0.3f), new Color(0.3f, 0.45f, 0.22f), new Color(0.55f, 0.2f, 0.16f), new Color(0.5f, 0.5f, 0.55f), new Color(0.4f, 0.3f, 0.5f) };
        int n = 0;
        for (int sector = 0; sector < TownPlan.Avenues; sector++)
            foreach (float off in new[] { 10f, 20f })
            {
                float a = Mathf.DegToRad(sector * 30 + off);
                b.Xf = warm.Xf = At(TownPlan.Polar(57, a), a + Mathf.Pi);     // the counter faces the square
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
        for (int avenue = 0; avenue < TownPlan.Avenues; avenue++)
            for (int k = 0; k < 7; k++)
            {
                double a = Math.Tau * avenue / TownPlan.Avenues, r = TownPlan.FirstStreet + TownPlan.StreetGap * (2 * k + 0.5), side = k % 2 == 0 ? 7.5 : -7.5;
                var at = new Point(r * Math.Cos(a) - side * Math.Sin(a), r * Math.Sin(a) + side * Math.Cos(a));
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
        for (int i = 0; i < 16; i++)
        {
            float a = Mathf.Tau * i / 16 + 0.1f, s = 1 + (float)rng.NextDouble() * 0.5f;
            b.Xf = At(Offset(Map.Camp, 172 + i % 3 * 9, a), a + Mathf.Pi);      // doors face the fire
            b.Lathe(Vector3.Zero, 7, i % 2 == 0 ? Pal.Hide : Pal.Hide.Mul(0.8f), (6 * s, 0), (4.4f * s, 4.5f * s), (0.6f * s, 8.5f * s));
            b.Box(new Vector3(0, 7.5f * s, 0), new Vector3(0.25f, 3f, 0.25f), Pal.Bark);
            b.Box(new Vector3(5.0f * s, 0, 0), new Vector3(1.2f, 3.4f * s, 2.6f * s), Pal.Void);
        }
        // A palisade of sharpened trunks, open toward the track down to the bridge.
        double way = Math.Atan2(Map.EastBridge.Y - Map.Camp.Y, Map.EastBridge.X - Map.Camp.X);
        for (int i = 0; i < 150; i++)
        {
            double a = Math.Tau * i / 150;
            if (Math.Abs(Mathf.Wrap(a - way, -Math.PI, Math.PI)) < 0.1) continue;
            b.Xf = At(Offset(Map.Camp, 222, a), (float)a);
            b.Lathe(Vector3.Zero, 5, Pal.Bark, (0.75f, 0), (0.6f, 5.5f), (0, 7.2f));
        }
        void Fire(Point at, float size)
        {
            b.Xf = warm.Xf = At(at);
            for (int k = 0; k < 5; k++) b.Box(new Vector3(Mathf.Cos(k * 1.26f) * size, 0, Mathf.Sin(k * 1.26f) * size), new Vector3(0.5f * size, 0.5f * size, 0.5f * size), Pal.Bark);
            warm.Lathe(Vector3.Zero, 6, Pal.Warm, (0.9f * size, 0), (0.55f * size, 0.9f * size), (0, 2.2f * size));
        }
        Fire(Map.Camp, 2.6f);
        for (int i = 0; i < 4; i++) Fire(Offset(Map.Camp, 95, i * Math.PI / 2 + 0.6), 1.1f);
        for (int i = 0; i < 3; i++)
        {
            b.Xf = teal.Xf = At(Offset(Map.Camp, 30, i * Math.Tau / 3 + 0.3), i * Mathf.Tau / 3 + 0.3f + Mathf.Pi);
            b.Box(Vector3.Zero, new Vector3(1.6f, 7.5f, 2.6f), Pal.StoneDark, 0.55f);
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
        for (int i = 0; i < 7; i++)
        {
            float a = Mathf.Tau * i / 7, h = 5 + i * 37 % 5 * 0.6f;
            b.Xf = teal.Xf = At(Offset(MarshCentre, 24, a), a + Mathf.Pi);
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
        for (int i = 0; i < 14; i++)        // barns among the fields
        {
            b.Xf = At(Map.Scatter(i * 37 + 11, Map.Farms, 24), (float)rng.NextDouble() * 6);
            b.Box(Vector3.Zero, new Vector3(8, 3.4f, 13), Pal.Wood.Mul(0.8f));
            b.Roof(new Vector3(0, 3.4f, 0), 9.4f, 14f, 4.2f, Pal.Thatch, Pal.Wood.Mul(0.7f));
        }
        for (int i = 0; i < 9; i++)         // log piles where the woodcutters work
        {
            b.Xf = At(Map.Scatter(i * 23 + 4, Map.Forest, 22), (float)rng.NextDouble() * 6);
            b.Box(Vector3.Zero, new Vector3(2.6f, 1.7f, 7.5f), Pal.Bark.Mul(1.5f), 0.55f);
        }
        b.Xf = Transform3D.Identity;
    }

    // ---- the edge of the built-up town, which moves as houses are added ----

    int _houseCount = -1;

    /// <summary>Paints trodden earth and gardens as far out as the houses reach.</summary>
    public void UpdateHouses(Frame f)
    {
        if (f.HouseStages.Length == _houseCount) return;
        _houseCount = f.HouseStages.Length;
        int last = Math.Min(TownPlan.Plots.Length - 1, _houseCount + TownPlan.InnPlots);
        _ground.SetShaderParameter("town_radius", (float)TownPlan.Plots[last].StreetRadius + 16f);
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
