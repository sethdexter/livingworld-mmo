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
    ShaderMaterial _ground = null!, _windowMat = null!, _warmMat = null!, _tealMat = null!;
    readonly MultiMesh _houses = NewMm(), _cottages = NewMm(), _frames = NewMm(), _foundations = NewMm(), _windows = NewMm(), _cottageWindows = NewMm();
    byte[] _stages = Array.Empty<byte>();
    bool[] _lived = Array.Empty<bool>();
    int _litHouses, _litCottages;
    readonly List<(OmniLight3D Light, float Energy)> _lamps = new();

    static readonly Point MarshCentre = new(700, -1500), TentField = new(-330, -880);
    const float MarshRadius = 380, FarmRadius = 600, WoodsWest = -1700, WoodsNorth = 2700;

    static MultiMesh NewMm() => new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true };
    static Transform3D At(Point p, float yaw = 0, float y = 0) => new(new Basis(Vector3.Up, yaw), Main.V(p, y));
    static Point Offset(Point c, double r, double a) => new(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a));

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
        Add(props.Build(), Solid(0.75f));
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

        BuildHouseMeshes();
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
                double a = Math.Tau * avenue / TownPlan.Avenues, r = 117 + k * 100, side = k % 2 == 0 ? 7.5 : -7.5;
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

    // ---- houses, which change as the town builds and burns ----

    Transform3D HouseXf(Plot plot, int id, float grow = 1)
    {
        uint h = Pal.Hash((uint)id + 77);
        float width = (0.85f + 0.3f * Pal.Unit(h)) * grow, height = (0.85f + 0.45f * Pal.Unit(h >> 8)) * grow, depth = (0.9f + 0.2f * Pal.Unit(h >> 16)) * grow;
        var turn = new Basis(Vector3.Up, (float)plot.Facing);
        return new Transform3D(new Basis(turn.X * depth, turn.Y * height, turn.Z * width), Main.V(plot.At));
    }

    /// <summary>Two-storey town houses with slate roofs stand near the market. Thatched cottages take over toward the wall.</summary>
    static Mesh HouseMesh(bool cottage)
    {
        var b = new MeshBuilder();
        if (cottage)
        {
            b.Box(Vector3.Zero, new Vector3(6.6f, 2.5f, 8.8f), Pal.Plaster.Mul(0.92f));
            foreach (float x in new[] { -3.3f, 3.3f })
            {
                foreach (float z in new[] { -4.3f, -1.5f, 1.5f, 4.3f }) b.Box(new Vector3(x, 0, z), new Vector3(0.14f, 2.5f, 0.26f), Pal.Timber);
                b.Box(new Vector3(x, 2.3f, 0), new Vector3(0.14f, 0.24f, 8.8f), Pal.Timber);
            }
            foreach (float z in new[] { -4.4f, 4.4f })
                foreach (float x in new[] { -3.2f, 0f, 3.2f }) b.Box(new Vector3(x, 0, z), new Vector3(0.26f, 2.5f, 0.14f), Pal.Timber);
            b.Roof(new Vector3(0, 2.5f, 0), 8.6f, 10.2f, 4.9f, Pal.Thatch, Pal.Plaster.Mul(0.85f));
            b.Box(new Vector3(0, 7.1f, 0), new Vector3(0.9f, 0.45f, 10.4f), Pal.Thatch.Mul(0.8f));        // the thick ridge
            b.Box(new Vector3(-1.2f, 3f, -3.2f), new Vector3(0.9f, 5.2f, 0.9f), Pal.Stone);
            b.Box(new Vector3(3.34f, 0, -1.6f), new Vector3(0.14f, 1.95f, 1.1f), Pal.Timber.Mul(0.8f));
            return b.Build();
        }
        b.Box(Vector3.Zero, new Vector3(6.4f, 2.6f, 8.4f), Pal.PlasterDark);
        b.Box(new Vector3(0, 2.6f, 0), new Vector3(7f, 2.4f, 9f), Pal.Plaster);
        foreach (float x in new[] { -3.5f, 3.5f })
        {
            foreach (float z in new[] { -4.4f, -1.5f, 1.5f, 4.4f }) b.Box(new Vector3(x, 2.6f, z), new Vector3(0.14f, 2.4f, 0.26f), Pal.Timber);
            b.Box(new Vector3(x, 2.6f, 0), new Vector3(0.14f, 0.26f, 9f), Pal.Timber);
            b.Box(new Vector3(x, 4.76f, 0), new Vector3(0.14f, 0.26f, 9f), Pal.Timber);
        }
        foreach (float z in new[] { -4.5f, 4.5f })
        {
            foreach (float x in new[] { -3.4f, 0f, 3.4f }) b.Box(new Vector3(x, 2.6f, z), new Vector3(0.26f, 2.4f, 0.14f), Pal.Timber);
            b.Box(new Vector3(0, 2.6f, z), new Vector3(7f, 0.26f, 0.14f), Pal.Timber);
        }
        b.Roof(new Vector3(0, 5f, 0), 8.2f, 10f, 3.9f, Pal.Slate, Pal.Plaster);
        b.Box(new Vector3(-1.4f, 5.2f, 2.6f), new Vector3(1f, 4.6f, 1f), Pal.Brick);
        b.Box(new Vector3(3.24f, 0, -1.6f), new Vector3(0.14f, 2.05f, 1.15f), Pal.Timber.Mul(0.8f));
        return b.Build();
    }

    static Mesh WindowMesh(bool cottage)
    {
        var w = new MeshBuilder();
        if (cottage)
        {
            foreach (float z in new[] { 0.4f, 2.9f }) w.Box(new Vector3(3.33f, 0.95f, z), new Vector3(0.1f, 0.9f, 0.9f), Pal.White);
            w.Box(new Vector3(-3.33f, 0.95f, 1.6f), new Vector3(0.1f, 0.9f, 0.9f), Pal.White);
            foreach (float z in new[] { -4.43f, 4.43f }) w.Box(new Vector3(0, 3.4f, z), new Vector3(0.9f, 1.0f, 0.1f), Pal.White);     // in the gable
            return w.Build();
        }
        foreach (float z in new[] { -2.9f, 0f, 2.9f }) w.Box(new Vector3(3.53f, 3.25f, z), new Vector3(0.1f, 1.05f, 0.95f), Pal.White);
        w.Box(new Vector3(3.23f, 0.95f, 1.7f), new Vector3(0.1f, 1.0f, 1.1f), Pal.White);
        foreach (float z in new[] { -2.9f, 2.9f }) w.Box(new Vector3(-3.53f, 3.25f, z), new Vector3(0.1f, 1.05f, 0.95f), Pal.White);
        foreach (float z in new[] { -4.53f, 4.53f }) w.Box(new Vector3(1.7f, 3.25f, z), new Vector3(0.95f, 1.05f, 0.1f), Pal.White);
        return w.Build();
    }

    void BuildHouseMeshes()
    {
        _houses.Mesh = HouseMesh(false); _cottages.Mesh = HouseMesh(true);
        _windows.Mesh = WindowMesh(false); _cottageWindows.Mesh = WindowMesh(true);

        var f = new MeshBuilder();
        f.Box(Vector3.Zero, new Vector3(6.8f, 0.4f, 8.8f), Pal.StoneDark);
        foreach (float x in new[] { -3.3f, 0f, 3.3f })
            foreach (float z in new[] { -4.3f, -1.4f, 1.4f, 4.3f }) f.Box(new Vector3(x, 0.4f, z), new Vector3(0.28f, 4.6f, 0.28f), Pal.Wood);
        foreach (float y in new[] { 2.6f, 4.9f })
        {
            foreach (float x in new[] { -3.3f, 3.3f }) f.Box(new Vector3(x, y, 0), new Vector3(0.26f, 0.26f, 8.9f), Pal.Wood);
            foreach (float z in new[] { -4.3f, 4.3f }) f.Box(new Vector3(0, y, z), new Vector3(6.9f, 0.26f, 0.26f), Pal.Wood);
        }
        foreach (float z in new[] { -4.3f, -2.15f, 0f, 2.15f, 4.3f }) f.Roof(new Vector3(0, 5.1f, z), 7.6f, 0.25f, 3.6f, Pal.Wood, Pal.Wood);
        _frames.Mesh = f.Build();

        var g = new MeshBuilder();
        g.Box(Vector3.Zero, new Vector3(6.8f, 0.45f, 8.8f), Pal.StoneDark);
        g.Box(new Vector3(0, 0.45f, 2.5f), new Vector3(3f, 0.8f, 1.2f), Pal.Wood, 0.7f);
        g.Box(new Vector3(1.5f, 0.45f, -2.2f), new Vector3(1.4f, 0.9f, 1.4f), Pal.Stone);
        _foundations.Mesh = g.Build();

        AddMany(_houses, Solid(0.7f));
        AddMany(_cottages, Solid(0.9f));
        AddMany(_frames, Solid(0.85f));
        AddMany(_foundations, Solid(0.85f));
        _windowMat = Solid(0.4f, 2);
        AddMany(_windows, _windowMat, false);
        AddMany(_cottageWindows, _windowMat, false);
    }

    static readonly Color[] HouseTints = { new(1, 1, 1), new(0.92f, 0.9f, 0.86f), new(1, 0.96f, 0.88f), new(0.85f, 0.87f, 0.9f), new(0.95f, 0.9f, 0.8f), new(0.8f, 0.78f, 0.74f) };
    static readonly Color[] WindowTints = { new(1f, 0.55f, 0.2f), new(1f, 0.6f, 0.26f), new(0.98f, 0.5f, 0.16f), new(1f, 0.64f, 0.3f) };

    /// <summary>The further from the market, the more likely a home is a thatched cottage.</summary>
    static bool IsCottage(Plot plot, uint hash) => Pal.Unit(hash >> 12) < Mathf.Clamp(((float)plot.StreetRadius - 140) / 420f, 0.08f, 0.85f);

    /// <summary>Redraws the houses when any has been started, finished, moved into or knocked down.</summary>
    public void UpdateHouses(Frame f)
    {
        if (f.HouseStages.AsSpan().SequenceEqual(_stages) && f.HouseLived.AsSpan().SequenceEqual(_lived)) return;
        _stages = f.HouseStages; _lived = f.HouseLived;
        var houses = new List<(Transform3D, Color)>(); var cottages = new List<(Transform3D, Color)>();
        var frames = new List<(Transform3D, Color)>(); var foundations = new List<(Transform3D, Color)>();
        var lit = new List<(uint Key, Transform3D Xf, Color Tint)>(); var cottageLit = new List<(uint Key, Transform3D Xf, Color Tint)>();
        for (int i = 0; i < TownPlan.InnPlots; i++)       // inns stand on the first street and are always lit
        {
            var xf = HouseXf(TownPlan.Plots[i], -i - 1, 1.3f);
            houses.Add((xf, new Color(0.82f, 0.74f, 0.62f)));
            lit.Add((0, xf, WindowTints[i % WindowTints.Length]));
        }
        for (int i = 0; i < _stages.Length; i++)
        {
            int stage = _stages[i];
            if (stage == 0) continue;
            var plot = TownPlan.Plots[(i + TownPlan.InnPlots) % TownPlan.Plots.Length];
            var xf = HouseXf(plot, i);
            uint h = Pal.Hash((uint)i);
            if (stage == 1) foundations.Add((xf, Pal.White));
            else if (stage < House.Finished) frames.Add((xf, Pal.White));
            else
            {
                bool cottage = IsCottage(plot, h);
                (cottage ? cottages : houses).Add((xf, HouseTints[h % HouseTints.Length]));
                if (_lived[i]) (cottage ? cottageLit : lit).Add((h | 1, xf, WindowTints[(h >> 8) % WindowTints.Length]));
            }
        }
        Fill(_houses, houses); Fill(_cottages, cottages); Fill(_frames, frames); Fill(_foundations, foundations);
        // A steady order, so the same windows go dark first each night.
        void Light(MultiMesh mm, List<(uint Key, Transform3D Xf, Color Tint)> items)
        {
            items.Sort((a, b) => a.Key.CompareTo(b.Key));
            mm.InstanceCount = items.Count;
            for (int i = 0; i < items.Count; i++) { mm.SetInstanceTransform(i, items[i].Xf); mm.SetInstanceColor(i, items[i].Tint); }
        }
        Light(_windows, lit); Light(_cottageWindows, cottageLit);
        _litHouses = lit.Count; _litCottages = cottageLit.Count;
        int last = Math.Min(TownPlan.Plots.Length - 1, _stages.Length + TownPlan.InnPlots);
        _ground.SetShaderParameter("town_radius", (float)TownPlan.Plots[last].StreetRadius + 22f);
    }

    /// <summary>Windows and lanterns: a few by day, most in the evening, hardly any in the small hours.</summary>
    public void SetTime(float hour, float day)
    {
        float evening = Pal.Smooth(16, 18.5f, hour) * (1 - Pal.Smooth(21.5f, 23.5f, hour)), morning = Pal.Smooth(4.5f, 6, hour) * (1 - Pal.Smooth(7.5f, 9, hour));
        float share = Mathf.Max(0.1f, Mathf.Max(evening * 0.92f, Mathf.Max(morning * 0.6f, day * 0.3f)));
        _windows.VisibleInstanceCount = Math.Min(_litHouses, TownPlan.InnPlots + (int)(Math.Max(0, _litHouses - TownPlan.InnPlots) * share));
        _cottageWindows.VisibleInstanceCount = (int)(_litCottages * share);
        _windowMat.SetShaderParameter("glow", Mathf.Lerp(2.4f, 1.3f, day));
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
        oak.Lathe(new Vector3(0, 3.2f, 0), 5, Pal.Leaf, (0, 0), (3.0f, 1.3f), (2.7f, 3.4f), (0, 5.3f));
        oak.Lathe(new Vector3(1.7f, 2.7f, 1.0f), 4, Pal.LeafDark, (0, 0), (2.0f, 1.0f), (1.7f, 2.2f), (0, 3.2f));

        var pine = new MeshBuilder();
        pine.Lathe(Vector3.Zero, 4, Pal.Bark, (0.4f, 0), (0.25f, 3.5f));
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
            && RoadDistance(p, TownPlan.Gate(7), Map.Farms) > 12 && RoadDistance(p, Map.EastBridge, raidTurn) > 10 && RoadDistance(p, raidTurn, Map.Of(Site.Farms)) > 10;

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

        // Planted in half-kilometre squares, so that woods out of sight cost nothing to draw.
        void Grow(MeshBuilder builder, List<(Transform3D Xf, Color Tint)> items, float rough)
        {
            var mesh = builder.Build();
            var material = Solid(rough);
            foreach (var square in items.GroupBy(t => (Mathf.FloorToInt(t.Xf.Origin.X / 500), Mathf.FloorToInt(t.Xf.Origin.Z / 500))))
            {
                var mm = NewMm();
                mm.Mesh = mesh;
                Fill(mm, square.ToList());
                AddMany(mm, material);
            }
        }
        Grow(oak, oaks, 0.9f); Grow(pine, pines, 0.9f); Grow(dead, deads, 0.9f); Grow(toadstool, toadstools, 0.6f); Grow(rock, rocks, 0.8f); Grow(stump, stumps, 0.9f);
        GD.Print($"Scenery: {oaks.Count} oaks, {pines.Count} pines, {rocks.Count} rocks, {deads.Count} dead trees, {toadstools.Count} toadstools, {stumps.Count} stumps");
    }
}
